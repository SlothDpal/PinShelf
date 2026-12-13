sealed partial class MainForm
{
    void ShowHistory(string root)
    {
        if(active!=null)return;
        try {
            using var window=new Form{Text=Ui.T("История загрузок"),ClientSize=new Size(930,480),Font=Font,StartPosition=FormStartPosition.CenterParent};
            var list=new ListView{Dock=DockStyle.Fill,FullRowSelect=true,View=View.Details,MultiSelect=false,HideSelection=false,ShowItemToolTips=true};
            list.Columns.Add(Ui.T("Начало"),155);
            list.Columns.Add(Ui.T("Статус"),218);
            list.Columns.Add(Ui.T("Сохранено"),95);
            list.Columns.Add(Ui.T("Ссылка"),430);
            var label=new Label{Dock=DockStyle.Top,Height=46,Padding=new Padding(8),AutoEllipsis=true};
            var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=54,Padding=new Padding(6)};
            Button ButtonFor(string name)=>new Button{Text=name,Width=170,Height=34};
            var run=ButtonFor(Ui.T("Возобновить"));
            var fresh=ButtonFor(Ui.T("Ссылка в форму"));
            var choose=ButtonFor(Ui.T("Другая папка…"));
            var remove=ButtonFor(Ui.T("Забыть прогресс"));
            bar.Controls.AddRange(new[]{run,fresh,choose,remove});
            using var tips=new ToolTip();
            SetTips(tips,
                (run,"Продолжить выбранную загрузку с учётом прогресса.","Resume the selected download using saved progress."),
                (fresh,"Перенести ссылку и папку в главное окно без запуска.","Fill in the URL and folder without starting a download."),
                (choose,"Посмотреть историю другой папки.","View another folder’s history."),
                (remove,"Удалить прогресс задания, сохранив изображения.","Forget this job’s progress and keep the images."));
            window.Controls.AddRange(new Control[]{list,label,bar});
            ListViewItem? Selected()=>list.SelectedItems.Count==0?null:list.SelectedItems[0];
            bool Ready()=>Directory.Exists(root) && (File.Exists(Path.Combine(root,"pinshelf.db")) || Directory.EnumerateFiles(root,"PinShelf-*.json").Any());
            void Populate(){
                list.Items.Clear();
                run.Enabled=fresh.Enabled=remove.Enabled=false;
                label.Text=root;
                if(!Ready()){ label.Text=Ui.T("Нет истории. Выберите папку с загрузкой.");return; }
                using var guard=Checksums.Lock(root);
                using var db=new Catalog(root);
                db.Import(root);
                foreach(var row in db.Query("SELECT id,started,status,url FROM jobs ORDER BY started DESC")){
                    var cp=db.Load(row[0]);
                    list.Items.Add(new ListViewItem(new[]{row[1],Ui.Outcome(row[2]),cp.Count.ToString(),row[3]}){Tag=row[0],ToolTipText=row[3]});
                }
                foreach(var row in db.Query("SELECT url FROM events WHERE kind='Запуск' AND job LIKE 'legacy-%' ORDER BY seq DESC"))
                    list.Items.Add(new ListViewItem(new[]{Ui.T("Архив"),Ui.T("Запуск из журнала"),"—",row[0]}){ToolTipText=row[0]});
            }
            list.SelectedIndexChanged+=(_,_)=>{
                fresh.Enabled=Selected()!=null;
                run.Enabled=remove.Enabled=Selected()?.Tag is string;
            };
            choose.Click+=(_,_)=>{
                using var dlg=new FolderBrowserDialog{InitialDirectory=FolderPreference.StartAt(root)};
                if(dlg.ShowDialog(window)==DialogResult.OK){root=dlg.SelectedPath;try{Populate();}catch(Exception e){MessageBox.Show(window,e.Message);}}
            };
            remove.Click+=(_,_)=>{
                if(Selected()?.Tag is not string id || MessageBox.Show(window,Ui.T("Удалить прогресс задания? Изображения и журнал источников сохранятся."),"PinShelf",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                try {
                    using(var guard=Checksums.Lock(root))
                    using(var db=new Catalog(root)) db.Remove(id);
                    Populate();
                }catch(Exception e){MessageBox.Show(window,e.Message);}
            };
            string? task=null;
            run.Click+=(_,_)=>{task=Selected()?.Tag as string;window.DialogResult=DialogResult.OK;};
            fresh.Click+=(_,_)=>window.DialogResult=DialogResult.OK;
            Populate();
            if(window.ShowDialog(this)!=DialogResult.OK || Selected() is not {} item)return;
            folder.Text=root;
            if(!SwitchFolder()) return;
            url.Text=item.SubItems[3].Text;
            if(task!=null) StartDownload(task);
        } catch(Exception e){MessageBox.Show(this,e.Message,Ui.T("История"));}
    }
}


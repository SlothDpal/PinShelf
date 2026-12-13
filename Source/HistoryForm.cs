sealed partial class MainForm
{
    void SetupHistory()
    {
        var list=new ListView{FullRowSelect=true,View=View.Details,MultiSelect=false,HideSelection=false,ShowItemToolTips=true};
        string[] columns=["Начало","Статус","Сохранено","Ссылка"];
        foreach(int width in new[]{156,200,105,420}) list.Columns.Add("",width);
        list.Resize+=(_,_)=>list.Columns[3].Width=Math.Max(230,list.ClientSize.Width-list.Columns.Cast<ColumnHeader>().Take(3).Sum(c=>c.Width)-24);
        var label=new TextBox{ReadOnly=true};
        var run=new Button();
        var fresh=new Button();
        var reload=new Button();
        var remove=new Button();
        jobsPage.Controls.Add(Rows((label,38),(list,0),
            (Line((run,160),(fresh,158),(reload,134),(new Panel(),0),(remove,186)),46)));
        string root="";
        ListViewItem? Selected()=>list.SelectedItems.Count==0?null:list.SelectedItems[0];
        void Selection(){
            fresh.Enabled=Selected()!=null;
            run.Enabled=remove.Enabled=Selected()?.Tag is string;
        }
        list.SelectedIndexChanged+=(_,_)=>Selection();
        refreshJobs=()=>{
            list.Items.Clear();
            Selection();
            root=last??folder.Text.Trim();
            label.Text=root;
            try {
                if(!Path.IsPathFullyQualified(root) || !Directory.Exists(root) ||
                    (!File.Exists(Path.Combine(root,"pinshelf.db")) && !Directory.EnumerateFiles(root,"PinShelf-*.json").Any())){
                    label.Text=Ui.T("Нет истории. Выберите папку с загрузкой.");
                    return;
                }
                using var guard=Checksums.Lock(root);
                using var db=new Catalog(root);
                db.Import(root);
                list.BeginUpdate();
                try {
                    foreach(var row in db.Query("SELECT id,started,status,url FROM jobs ORDER BY started DESC")){
                        var cp=db.Load(row[0]);
                        list.Items.Add(new ListViewItem(new[]{row[1],Ui.Outcome(row[2]),cp.Count.ToString(),row[3]}){Tag=row[0],ToolTipText=row[3]});
                    }
                    foreach(var row in db.Query("SELECT url FROM events WHERE kind='Запуск' AND job LIKE 'legacy-%' ORDER BY seq DESC"))
                        list.Items.Add(new ListViewItem(new[]{Ui.T("Архив"),Ui.T("Запуск из журнала"),"—",row[0]}){ToolTipText=row[0]});
                } finally {list.EndUpdate();}
            } catch(Exception e){label.Text=e.Message;}
        };
        reload.Click+=(_,_)=>refreshJobs();
        remove.Click+=(_,_)=>{
            if(Selected()?.Tag is not string id || MessageBox.Show(this,Ui.T("Удалить прогресс задания? Изображения и журнал источников сохранятся."),"PinShelf",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try {
                using(var guard=Checksums.Lock(root))
                using(var db=new Catalog(root)) db.Remove(id);
                refreshJobs();
            } catch(Exception e){MessageBox.Show(this,e.Message,Ui.T("История"));}
        };
        void UseJob(bool resume){
            if(Selected() is not {} item)return;
            string address=item.SubItems[3].Text;
            string? task=item.Tag as string;
            if(resume && task==null)return;
            tabs.SelectedTab=downloads;
            folder.Text=root;
            if(!SwitchFolder())return;
            url.Text=address;
            if(resume) StartDownload(task);
        }
        run.Click+=(_,_)=>UseJob(true);
        fresh.Click+=(_,_)=>UseJob(false);
        translations.Add(()=>{
            for(int i=0;i<columns.Length;i++) list.Columns[i].Text=Ui.T(columns[i]);
            run.Text=Ui.T("Возобновить");
            fresh.Text=Ui.T("Ссылка в форму");
            reload.Text=Ui.T("Обновить");
            remove.Text=Ui.T("Забыть прогресс");
            SetTips(tips,
                (label,"Папка, из которой прочитана история.","Folder containing the displayed history."),
                (run,"Продолжить выбранную загрузку с учётом прогресса.","Resume the selected download using saved progress."),
                (fresh,"Перенести ссылку и папку на вкладку загрузки.","Fill in the URL and folder without starting a download."),
                (reload,"Перечитать историю папки.","Reload folder history."),
                (remove,"Удалить прогресс задания, сохранив изображения.","Forget this job’s progress and keep the images."));
            if(tabs.SelectedTab==jobsPage) refreshJobs();
        });
    }
}


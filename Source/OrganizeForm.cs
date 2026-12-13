sealed partial class MainForm
{
    readonly Button order=new(){Text="Упорядочить файлы…"};
    async void Rescan(bool export=false)
    {
        if(active!=null) return;
        string root=folder.Text.Trim();
        if(!Path.IsPathFullyQualified(root) || !Directory.Exists(root)){MessageBox.Show(this,"Выберите папку с изображениями.");return;}
        string? target=null;
        if(export)
        {
            using var dialog=new SaveFileDialog{InitialDirectory=root,FileName="checksums.txt",Filter="Таблица SHA-256|*.txt",DefaultExt="txt",OverwritePrompt=true};
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            target=dialog.FileName;
        }
        active=new CancellationTokenSource();
        var token=active.Token;
        resetCleanup();
        go.Enabled=resume.Enabled=scanButton.Enabled=false;
        cancel.Enabled=true;
        last=root;
        status.Text=export?"Готовлю экспорт SHA-256…":"Пересчитываю SHA-256 в выбранной папке без подпапок…";
        Journal(export?"Экспорт":"Рескан",root);
        IProgress<string> progress=new Progress<string>(s=>status.Text=s);
        try {
            int count=0;
            await Task.Run(async ()=>{
                Ordering.EnsureReady(root);
                using var guard=Checksums.Lock(root);
                using var db=new Catalog(root); db.Import(root);
                var index=new Checksums(root,db);
                await index.Load(token,!export,progress.Report);
                count=index.Count;
                if(target!=null)db.Export(target);
            });
            status.Text=stats.Text=export?$"Экспортировано {count} записей":$"Индекс SQLite обновлён • Файлов {count}";
            Journal("Готово",status.Text,target);
        } catch(OperationCanceledException){status.Text=export?"Экспорт отменён.":"Рескан отменён. Таблица не изменена.";Journal("Отмена",status.Text);}
          catch(Exception ex){status.Text=ex.Message;Journal("Ошибка",ex.Message);}
        finally {
            active.Dispose(); active=null;
            go.Enabled=resume.Enabled=scanButton.Enabled=true;
            cancel.Enabled=false;
            if(closing) Close();
        }
    }
    async void Organize()
    {
        if(active!=null) return;
        var root=folder.Text.Trim();
        if(!Path.IsPathFullyQualified(root) || !Directory.Exists(root)){MessageBox.Show(this,"Выберите папку с изображениями.");return;}
        active=new CancellationTokenSource();
        var ct=active.Token;
        resetCleanup();
        go.Enabled=resume.Enabled=scanButton.Enabled=false;
        try
        {
            var rows=await Task.Run(()=>Ordering.Plan(root),ct);
            ct.ThrowIfCancellationRequested();
            if(rows.Length==0){status.Text="В выбранной папке нет изображений. Подпапки не проверялись.";return;}
            using var preview=new Form{Text="Перенумерация • "+root,ClientSize=new Size(780,510),StartPosition=FormStartPosition.CenterParent,Font=Font};
            var list=new ListView{View=View.Details,Dock=DockStyle.Fill,FullRowSelect=true,VirtualMode=true,VirtualListSize=rows.Length};
            list.Columns.Add("Сейчас",450);
            list.Columns.Add("После",260);
            list.RetrieveVirtualItem+=(_,e)=>{var r=rows[e.ItemIndex];e.Item=new ListViewItem(new[]{r.Old,r.New});};
            var header=new Label{Dock=DockStyle.Top,Height=88,Padding=new Padding(10),Text=$"{root}\nИзображений {rows.Length} • Сменят имя {rows.Count(x=>x.Old!=x.New)}. Только эта папка, включая 0000_main.\nИмена в pinshelf.db и суммы SHA-256 обновятся. Пути в других программах могут устареть."};
            var buttons=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=55,Padding=new Padding(6)};
            var cancelPreview=new Button{Text="Отмена",DialogResult=DialogResult.Cancel,Width=130,Height=35};
            buttons.Controls.AddRange(new Control[]{cancelPreview,new Button{Text="Применить и пересчитать",DialogResult=DialogResult.OK,Height=35,Width=260}});
            preview.CancelButton=cancelPreview;
            preview.Controls.AddRange(new Control[]{list,header,buttons});
            if(preview.ShowDialog(this)!=DialogResult.OK) return;
            last=root;
            cancel.Enabled=true;
            Journal("Порядок",root);
            IProgress<string> progress=new Progress<string>(s=>status.Text=s);
            var result=await Task.Run(()=>Ordering.Apply(root,rows,ct,progress.Report));
            status.Text=stats.Text=result;
            Journal("Готово",result);
        }
        catch(OperationCanceledException){Journal("Отмена","Порядок файлов сохранён");status.Text="Перенумерация отменена";}
        catch(Exception e){Journal("Ошибка",e.Message);status.Text=e.Message;MessageBox.Show(this,e.Message,"PinShelf");}
        finally
        {
            active.Dispose();active=null;
            go.Enabled=resume.Enabled=scanButton.Enabled=true;
            cancel.Enabled=false;
            if(closing) Close();
        }
    }
}






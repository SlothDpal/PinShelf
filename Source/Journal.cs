sealed partial class MainForm
{
    readonly ListView history=new(){
        View=View.Details,FullRowSelect=true,BorderStyle=BorderStyle.None,
        HeaderStyle=ColumnHeaderStyle.Nonclickable,HideSelection=false,ShowItemToolTips=true,
        Font=new Font("Segoe UI",9.5f),Dock=DockStyle.Fill
    };
    readonly Label stats=new(){
        Dock=DockStyle.Top,Height=46,BackColor=Color.FromArgb(29,43,65),
        ForeColor=Color.White,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(12,0,0,0),
        Text=Ui.T("Журнал загрузки"),Font=new Font("Segoe UI",10,FontStyle.Bold)
    };
    readonly Button scanButton=new(){Text="Найти копии"};
    bool scanning;
    async void FindCopies()
    {
        if(active!=null) return;
        string root=folder.Text.Trim();
        if(!Directory.Exists(root)){MessageBox.Show(this,Ui.T("Выберите существующую папку."));return;}
        active=new CancellationTokenSource();
        var token=active.Token;
        resetCleanup();
        var groups=new List<(string[] Files,string Digest)>();
        scanning=true;
        last=root;
        scanButton.Enabled=go.Enabled=resume.Enabled=false;
        cancel.Enabled=true;
        status.Text=Ui.T("Проверяю папку и подпапки. Двойной щелчок по совпадению покажет файл в Проводнике.");
        stats.Text=Ui.T("Ищу изображения…");
        Journal("Проверка",root);
        IProgress<(string Kind,string Detail,string? Path)> events=new Progress<(string Kind,string Detail,string? Path)>(e=>Journal(e.Kind,e.Detail,e.Path));
        IProgress<string> progress=new Progress<string>(s=>stats.Text=s);
        try {
            var result=await Task.Run(()=>Duplicates.Scan(root,(k,d,p)=>events.Report((k,d,p)),progress.Report,token,(files,hash)=>groups.Add((files,hash))));
            stats.Text=result;
            status.Text=result+Ui.T("\nДвойной щелчок по совпадению откроет его в Проводнике.");
            Journal("Готово",result);
            if(root==folder.Text.Trim() && groups.Count>0 && !token.IsCancellationRequested){
                copies=groups;
                cleanup.Enabled=true;
                status.Text=result+Ui.T("\nНажмите «Очистить копии…», чтобы выбрать файлы.");
            }
        } catch(OperationCanceledException){Journal("Остановлено",Ui.T("Проверка прервана"));status.Text=stats.Text=Ui.T("Проверка остановлена");}
          catch(Exception ex){Journal("Ошибка",ex.Message);status.Text=stats.Text=ex.Message;}
        finally {
            scanning=false;
            active.Dispose(); active=null;
            scanButton.Enabled=go.Enabled=resume.Enabled=true;
            cancel.Enabled=false;
            if(closing) Close();
        }
    }
    string previous="";
    void SetupJournal()
    {
        var panel=new Panel{Bounds=new Rectangle(660,14,470,582),BackColor=Color.White,
            Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom};
        history.DoubleClick+=(_,_)=>{
            if(history.SelectedItems.Count==1 && history.SelectedItems[0].Tag is string path && File.Exists(path))
                System.Diagnostics.Process.Start("explorer.exe","/select,\""+path+"\"");
        };
        history.Columns.Add("Время",82);
        history.Columns.Add("Событие",112);
        history.Columns.Add("Подробности",248);
        history.Resize+=(_,_)=>history.Columns[2].Width=Math.Max(120,history.ClientSize.Width-history.Columns[0].Width-history.Columns[1].Width-22);
        panel.Controls.Add(history);
        panel.Controls.Add(stats);
        Controls.Add(panel);
        Journal("Готово",Ui.T("Здесь появятся события загрузки"));
    }

    void Journal(string kind,string detail,string? path=null)
    {
        if(kind=="Ожидание" && previous==kind) return;
        previous=kind;
        var color=kind switch{
            "Сохранено" or "Готово"=>Color.FromArgb(0,116,82),
            "Ошибка" or "Ограничение"=>Color.Firebrick,
            "Пауза" or "Ожидание"=>Color.FromArgb(165,86,0),
            "Совпадение" or "Копия" or "Пропуск"=>Color.FromArgb(112,60,162),
            _=>Color.FromArgb(28,85,157)
        };
        var row=new ListViewItem(DateTime.Now.ToString("HH:mm:ss")){
            UseItemStyleForSubItems=false,ForeColor=Color.SlateGray,Tag=path,ToolTipText=path??detail
        };
        row.SubItems.Add(Ui.T(kind),color,Color.White,history.Font);
        row.SubItems.Add(detail,Color.FromArgb(28,43,65),Color.White,history.Font);
        history.Items.Add(row);
        if(!scanning && history.Items.Count>500) history.Items.RemoveAt(0);
        row.EnsureVisible();
    }
}



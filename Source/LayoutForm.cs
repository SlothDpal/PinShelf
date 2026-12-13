sealed partial class MainForm
{
    readonly TabControl tabs=new(){Dock=DockStyle.Fill,Padding=new Point(20,6)};
    readonly TabPage downloads=new("Загрузка"), filesPage=new("Файлы"), jobsPage=new("История"), database=new("База данных");
    readonly Panel logPanel=new(){Dock=DockStyle.Fill};
    readonly ToolTip tips=new();
    readonly List<Action> translations=new();
    Action refreshJobs=()=>{},refreshDatabase=()=>{};

    static Label Caption(string text)=>new(){Text=text,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};

    // A zero width takes the remaining space.
    static TableLayoutPanel Line(params (Control control,int width)[] cells)
    {
        var line=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=cells.Length,RowCount=1};
        line.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        foreach(var (control,width) in cells)
        {
            line.ColumnStyles.Add(width==0 ? new ColumnStyle(SizeType.Percent,100) : new ColumnStyle(SizeType.Absolute,width));
            control.Dock=DockStyle.Fill;
            control.Margin=new Padding(3,4,5,4);
            line.Controls.Add(control);
        }
        return line;
    }

    static TableLayoutPanel Rows(params (Control control,int height)[] rows)
    {
        var panel=new TableLayoutPanel{Dock=DockStyle.Fill,Margin=Padding.Empty,ColumnCount=1,RowCount=rows.Length};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        foreach(var (control,height) in rows)
        {
            panel.RowStyles.Add(height==0 ? new RowStyle(SizeType.Percent,100) : new RowStyle(SizeType.Absolute,height));
            control.Dock=DockStyle.Fill;
            control.Margin=Padding.Empty;
            panel.Controls.Add(control,0,panel.RowStyles.Count-1);
        }
        return panel;
    }

    void SetupLayout(ComboBox language,Button browse,Button open,Button paste,Button rescan,
        Button export,Button clear,ToolStripMenuItem help,ToolStripMenuItem filesHelp)
    {
        var menu=new MenuStrip{AutoSize=false};
        var support=new ToolStripMenuItem();
        var about=new ToolStripMenuItem();
        about.Click+=(_,_)=>ShowAbout();
        support.DropDownItems.AddRange(new ToolStripItem[]{help,filesHelp,new ToolStripSeparator(),about});
        var browsers=new ToolStripMenuItem();
        browsers.DropDownItems.Add(getFirefox);
        getFirefox.Click+=(_,_)=>DownloadFirefox();
        menu.Items.Add(browsers);
        menu.Items.Add(support);
        MainMenuStrip=menu;
        translations.Add(()=>{
            browsers.Text=Ui.English?"Browser":"Браузер";
            getFirefox.Text=Ui.English?"Download Firefox without installation…":"Скачать Firefox без установки…";
            support.Text=Ui.English?"Help":"Справка";
            help.Text=Ui.T("Как скачать?");
            filesHelp.Text=Ui.T("Папки и файлы");
            about.Text=Ui.English?"About":"О программе";
        });
        tabs.TabPages.AddRange(new[]{downloads,filesPage,jobsPage,database});
        foreach(TabPage page in tabs.TabPages){
            page.Padding=new Padding(10);
            page.UseVisualStyleBackColor=true;
        }
        var pathLine=Line((Caption("Папка"),84),(folder,0),(browse,114),(open,150));
        var heading=Line((menu,0),(Caption("Язык"),94),(language,84));
        var paths=new Panel();
        paths.Controls.Add(pathLine);
        var downloadLog=new Panel();
        var fileLog=new Panel();
        var stopFiles=new Button{Text="Остановить",Enabled=false};
        cancel.EnabledChanged+=(_,_)=>stopFiles.Enabled=cancel.Enabled;
        stopFiles.Click+=(_,_)=>active?.Cancel();
        var log=Rows((Line((stats,0),(clear,176)),64),(history,0));
        logPanel.Controls.Add(log);
        downloadLog.Controls.Add(logPanel);
        downloads.Controls.Add(Rows(
            (Caption("Ссылка на поиск Pinterest, пин или картинку"),26),
            (Line((url,0),(paste,118)),40),
            (Line((timestamp,0)),36),
            (Line((Caption("Браузер"),170),(browser,0),(account,196)),38),
            (Line((Caption("Если файл уже есть"),170),(conflict,0)),38),
            (Line((Caption("Лимит картинок"),170),(limit,112),(Caption("0 — без ограничения"),0),(Caption("Задержка, с"),122),(delay,92)),40),
            (Line((go,152),(pause,150),(cancel,152),(new Panel(),0)),46),
            (downloadLog,0)));
        filesPage.Controls.Add(Rows(
            (Caption("Поиск копий в папке и подпапках"),30),
            (Line((scanButton,170),(cleanup,190),(new Panel(),0),(stopFiles,154)),44),
            (Caption("Файлы в выбранной папке"),30),
            (Line((order,224),(rescan,128),(export,200),(new Panel(),0)),44),
            (fileLog,0)));
        status.TextAlign=ContentAlignment.MiddleLeft;
        status.AutoEllipsis=true;
        var body=Rows((heading,36),(paths,42),(tabs,0),(status,54));
        body.Padding=new Padding(10,0,10,4);
        Controls.Add(body);

        void Register(Control parent)
        {
            foreach(Control c in parent.Controls){
                if(c is ButtonBase or Label or TabPage && c!=stats && c!=status && c.Text.Length>0){
                    string original=c.Text;
                    translations.Add(()=>c.Text=Ui.T(original));
                }
                if(c is Panel or TabControl) Register(c);
            }
        }
        Register(body);
        SetupHistory();
        var databasePath=SetupDatabase();
        databasePath.Visible=false;
        paths.Controls.Add(databasePath);
        translations.Add(()=>SetTips(tips,(stopFiles,"Прервать текущую операцию с файлами.","Stop the current file operation.")));
        scanButton.EnabledChanged+=(_,_)=>{
            folder.Enabled=browse.Enabled=url.Enabled=paste.Enabled=scanButton.Enabled;
        };
        tabs.Selecting+=(_,e)=>{
            if(active!=null && e.TabPage!=database && e.TabPage!=(running==null?filesPage:downloads))
                e.Cancel=true;
        };
        tabs.SelectedIndexChanged+=(_,_)=>{
            AcceptButton=tabs.SelectedTab==downloads?go:null;
            pathLine.Visible=tabs.SelectedTab!=database;
            databasePath.Visible=tabs.SelectedTab==database;
            if(tabs.SelectedTab==downloads) downloadLog.Controls.Add(logPanel);
            if(tabs.SelectedTab==filesPage) fileLog.Controls.Add(logPanel);
            if(tabs.SelectedTab==jobsPage) refreshJobs();
            if(tabs.SelectedTab==database) refreshDatabase();
        };
        RestoreWindow();
    }

    void RestoreWindow()
    {
        MinimumSize=new Size(820,650);
        var path=Path.Combine(Path.GetDirectoryName(Preferences.Pointer)!,"window.txt");
        var area=Screen.FromControl(this).WorkingArea;
        try {
            var values=File.ReadAllText(path).Split(',');
            if(values.Length==3 && int.TryParse(values[0],out int w) && int.TryParse(values[1],out int h)){
                Size=new Size(Math.Min(area.Width,Math.Max(MinimumSize.Width,w)),Math.Min(area.Height,Math.Max(MinimumSize.Height,h)));
                if(values[2]=="1") WindowState=FormWindowState.Maximized;
            }
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        FormClosed+=(_,_)=>{
            var size=WindowState==FormWindowState.Normal?Size:RestoreBounds.Size;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path,$"{size.Width},{size.Height},{(WindowState==FormWindowState.Maximized?1:0)}");
            } catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
        };
    }
}

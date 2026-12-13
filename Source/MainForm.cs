using System.Diagnostics;

sealed partial class MainForm : Form
{
    void ShowAbout()
    {
        const string project="https://github.com/SlothDpal/PinShelf";
        var page=new TaskDialogPage {
            Caption=Ui.English?"About PinShelf":"О программе PinShelf",
            Heading="PinShelf "+Application.ProductVersion.Split('+')[0],
            EnableLinks=true,
            AllowCancel=true,
            Text=(Ui.English
                ? "Download images from Pinterest and find duplicate files.\n\nBuilt with OpenAI Codex."
                : "Скачивание изображений из Pinterest и поиск дубликатов файлов.\n\nРазработано с помощью OpenAI Codex.")
                +$"\n\n<a href=\"{project}\">SlothDpal/PinShelf · GitHub</a>"
        };
        page.LinkClicked+=(_,_)=>{
            try { Process.Start(new ProcessStartInfo(project){UseShellExecute=true}); }
            catch(Exception ex){ MessageBox.Show(ex.Message,"PinShelf"); }
        };
        page.Buttons.Add(TaskDialogButton.OK);
        TaskDialog.ShowDialog(this,page);
    }

    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Ui.Load();
        using var form=new MainForm();
        if(args.Length>=2 && args[0]=="--test")
        {
            SynchronizationContext.SetSynchronizationContext(null); using var timeout=new CancellationTokenSource(65000);
            var job=new Downloader{OnPause=s=>File.AppendAllText("test.log",s)};
            try {
                string result=job.Run(Downloader.Parse(args[1]),Environment.CurrentDirectory,2,
                    s=>File.AppendAllText("test.log",s+Environment.NewLine),timeout.Token,true,choice:args.Length>2?Enum.Parse<Browser>(args[2]):Browser.Firefox).GetAwaiter().GetResult();
                File.AppendAllText("test.log",result+" "+job.Summary);
            } catch(Exception e) { File.AppendAllText("test.log",e.ToString()); Environment.ExitCode=1; }
            return;
        }
        Application.Run(form);
    }

    static void SetTips(ToolTip tips,params (Control target,string ru,string en)[] entries)
    {
        foreach(var entry in entries)
            tips.SetToolTip(entry.target,Ui.English ? entry.en : entry.ru);
    }

    readonly TextBox url=new(), folder=new();
    readonly Button account=new(){Text="Сменить аккаунт"};

    async void SwitchAccount(object? sender,EventArgs args)
    {
        if(active!=null || browser.SelectedIndex<0)return;
        var choice=(Browser)browser.SelectedIndex;
        var instructions=Ui.English
            ? "In the Pinterest menu, sign out and sign in with another account. Close the browser window when finished."
            : "В меню Pinterest выйдите из аккаунта и войдите под другой записью. Затем закройте окно браузера.";
        if(MessageBox.Show(this,instructions,"PinShelf — "+choice,MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        try {
            go.Enabled=scanButton.Enabled=browser.Enabled=false;
            status.Text=instructions;
            var start=BrowserLaunch.Create(choice,false,out _);
            start.ArgumentList.Add("https://www.pinterest.com/");
            using var process=System.Diagnostics.Process.Start(start) ?? throw new IOException(Ui.English?"Browser failed to start":"Не удалось открыть браузер");
            await process.WaitForExitAsync();
            if(!IsDisposed)status.Text=Ui.English?"Ready":"Готово";
        } catch(Exception error) {
            if(!IsDisposed)status.Text=error.Message;
        } finally {
            if(!IsDisposed)go.Enabled=scanButton.Enabled=browser.Enabled=true;
        }
    }

    readonly ComboBox browser=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly bool[] installed=Enum.GetValues<Browser>().Select(b=>BrowserLaunch.Find(b)!=null).ToArray();
    string NoBrowser=>Ui.English?"No browser found. Use Browser → Download Firefox without installation."
        :"Браузер не найден. Выберите «Браузер → Скачать Firefox без установки».";

    readonly ToolStripMenuItem getFirefox=new();
    async void DownloadFirefox()
    {
        if(active!=null || !go.Enabled) return;
        var prompt=Ui.English?"Download Firefox x64 from Mozilla and unpack it without installation?":
            "Скачать Firefox x64 с сайта Mozilla и распаковать без установки?";
        if(MessageBox.Show(this,prompt+Environment.NewLine+LocalFirefox.Folder,"PinShelf",MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        active=new CancellationTokenSource();
        go.Enabled=browser.Enabled=scanButton.Enabled=false;
        cancel.Enabled=true;
        tabs.SelectedTab=downloads;
        try {
            status.Text=Ui.English?"Downloading Firefox…":"Скачиваю Firefox…";
            await LocalFirefox.Download(Ui.English,new Progress<string>(s=>status.Text=s),active.Token);
            int index=(int)Browser.FirefoxLocal;
            installed[index]=true;
            browser.SelectedIndex=index;
            browser.Invalidate();
            status.Text=Ui.English?"Firefox is ready":"Firefox готов к работе";
        } catch(OperationCanceledException) when(active.IsCancellationRequested) {
            status.Text=Ui.T("Остановлено");
        } catch(Exception ex) {
            status.Text=ex.Message;
            if(!closing)MessageBox.Show(this,ex.Message,"PinShelf");
        } finally {
            active.Dispose();
            active=null;
            cancel.Enabled=false;
            go.Enabled=browser.Enabled=scanButton.Enabled=true;
            if(closing)Close();
        }
    }

    void SetupBrowsers()
    {
        browser.DrawMode=DrawMode.OwnerDrawFixed;
        browser.Items.AddRange(new object[]{"Mozilla Firefox","Google Chrome","Microsoft Edge","Opera","Firefox (PinShelf)"});
        browser.DrawItem+=(_,e)=>{
            e.DrawBackground();
            bool available=e.Index>=0 && installed[e.Index];
            string label=e.Index<0 ? (Ui.English?"No browser found":"Браузер не найден")
                : browser.Items[e.Index]+(available?"":Ui.English?" (Not installed)":" (Не установлен)");
            TextRenderer.DrawText(e.Graphics,label,e.Font,e.Bounds,available?e.ForeColor:SystemColors.GrayText,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        };
        int lastValid=BrowserLaunch.Preferred(installed,0);
        browser.SelectedIndex=lastValid;
        browser.SelectedIndexChanged+=(_,_)=>{
            int i=browser.SelectedIndex;
            if(i>=0 && installed[i]) lastValid=i;
            else if(i!=lastValid) browser.SelectedIndex=lastValid;
        };
        browser.KeyDown+=(_,e)=>{
            if(e.Modifiers!=Keys.None || e.KeyCode is not (Keys.Up or Keys.Down or Keys.Home or Keys.End))return;
            int step=e.KeyCode is Keys.Up or Keys.End ? -1 : 1;
            int start=e.KeyCode switch { Keys.Home=>0, Keys.End=>installed.Length-1, _=>lastValid+step };
            for(int i=start;i>=0 && i<installed.Length;i+=step)
                if(installed[i]) {browser.SelectedIndex=i;break;}
            e.SuppressKeyPress=true;
        };
        account.Enabled=lastValid>=0;
        getFirefox.Enabled=!installed[(int)Browser.FirefoxLocal];
        go.EnabledChanged+=(_,_)=>{
            account.Enabled=go.Enabled && lastValid>=0;
            getFirefox.Enabled=go.Enabled && !installed[(int)Browser.FirefoxLocal];
        };
    }
    readonly ComboBox conflict=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly CheckBox timestamp=new(){Text="Создавать в папке подпапку со штампом времени", Checked=false};
    readonly NumericUpDown limit=new(){Maximum=1000000,ThousandsSeparator=true};
    readonly Label status=new(){Text="Для входа в Pinterest откроется отдельное окно браузера."};
    readonly Button go=new(){Text="Скачать", UseVisualStyleBackColor=true};
    readonly Button cancel=new(){Text="Остановить",Enabled=false};
    readonly TextBox delay=new(){Text="0,5"};
    readonly Button pause=new(){Text="Пауза",Enabled=false};
    Downloader? running;
    CancellationTokenSource? active;
    string? last;
    bool closing;

    readonly System.Windows.Forms.Timer saveTimer=new(){Interval=450};
    string loadedFolder="";
    Preferences saved=new();
    bool applying,dirty,loadFailed;

    Preferences CurrentPreferences()=>new(url.Text.Trim(),timestamp.Checked,
        Downloader.TryDelay(delay.Text,out _)?delay.Text.Trim():saved.Delay,
        browser.SelectedIndex<0?saved.Browser:browser.SelectedIndex,conflict.SelectedIndex,(int)limit.Value);

    void SavePreferences(bool force=false)
    {
        saveTimer.Stop();
        if(loadFailed || loadedFolder=="" || (!dirty && !force)) return;
        try {
            if(!Directory.Exists(loadedFolder)) return;
            var next=CurrentPreferences();
            next.Save(loadedFolder);
            saved=next;
            dirty=false;
        } catch(Exception e){status.Text=Ui.T("Не удалось сохранить настройки. ")+e.Message;}
    }

    bool SwitchFolder(bool reload=false)
    {
        var root=folder.Text.Trim();
        if(!Path.IsPathFullyQualified(root)) return false;
        try {
            root=Path.GetFullPath(root);
            if(!reload && loadedFolder!="" && Preferences.SameFolder(root,loadedFolder) && !loadFailed) return true;
            SavePreferences();
            loadedFolder=root;
            dirty=false;
            applying=true;
            loadFailed=true;
            Exception? error=null;
            try {saved=Preferences.Load(root,Preferences.Legacy);}
            catch(Exception e){saved=new();error=e;}
            url.Text=saved.Url;
            timestamp.Checked=saved.Timestamp;
            delay.Text=saved.Delay;
            browser.SelectedIndex=BrowserLaunch.Preferred(installed,saved.Browser);
            conflict.SelectedIndex=saved.Conflict;
            limit.Value=saved.Limit;
            if(error!=null){
                status.Text=Ui.T("Не удалось прочитать настройки. ")+error.Message;
                return false;
            }
            loadFailed=false;
            FolderPreference.Write(Preferences.Pointer,root);
            if(Visible && !IsDisposed) BeginInvoke(new Action(()=>ReviewLegacy(root)));
        } catch(Exception e){status.Text=Ui.T("Настройки папки. ")+e.Message;return !loadFailed;}
        finally {applying=false;}
        return true;
    }

    MainForm()
    {
        Text="PinShelf";
        Font=new Font("Segoe UI",10);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(960,740);
        StartPosition=FormStartPosition.CenterScreen;
        SetupJournal();
        var help=new ToolStripMenuItem();
        var filesHelp=new ToolStripMenuItem();
        filesHelp.Click+=(_,_)=>MessageBox.Show(this,
            Ui.T("""
            У каждой папки свои настройки. Со штампом времени каждая
            новая загрузка получает подпапку со своей историей.
            Для переноса закройте PinShelf и скопируйте всю папку с pinshelf.db.

            Если PinShelf предложит удалить старые служебные файлы,
            нажмите «Оставить всё», чтобы сохранить их.

            «Найти копии» ищет точные совпадения и в подпапках.
            В «Очистить копии…» лишние файлы уже отмечены.
            Проверьте отметки и нажмите «В Корзину». Если Windows
            предложит удалить файлы безвозвратно, нажмите «Нет».

            «Упорядочить файлы…» покажет новые имена до переименования.
            «Рескан» проверяет файлы без подпапок.
            «Экспорт SHA-256…» сохраняет текущий список контрольных сумм.
            """),Ui.T("PinShelf — папки и файлы"));
        help.Click+=(_,_)=>MessageBox.Show(this,
            Ui.T("""
            1. Нажмите «Выбрать…» и укажите папку для картинок.
            2. Выберите установленный браузер.
            3. Скопируйте ссылку на главную, поиск или пин (можно pin.it).
               Для одной картинки скопируйте ссылку с i.pinimg.com.
               Нажмите «Вставить».
            4. Укажите лимит и нажмите «Скачать».
               Если Pinterest попросит войти, войдите в открывшемся окне.
            5. Нажмите «Открыть папку», чтобы посмотреть результат.

            Лимит 10 — до 10 новых картинок. 0 — без ограничения.
            У пина лимит касается только рекомендаций.

            После проверки в браузере нажмите «Продолжить», если стоит пауза.
            После остановки выберите «История» → задание → «Возобновить».
            Если задания нет, нажмите «Выбрать…» и укажите папку с картинками.
            """),Ui.T("PinShelf — как скачать картинки"));
        account.Click+=SwitchAccount;
        SetupBrowsers();
        var paste=new Button{Text="Вставить"};
        paste.Click+=(_,_)=>{if(Clipboard.ContainsText()) url.Text=Clipboard.GetText().Trim();};
        var browse=new Button{Text="Выбрать…"};
        browse.Click+=(_,_)=>{
            string initial=FolderPreference.StartAt(folder.Text);
            using var dlg=new FolderBrowserDialog{InitialDirectory=initial,SelectedPath=initial};
            if(dlg.ShowDialog(this)==DialogResult.OK) {folder.Text=dlg.SelectedPath; SwitchFolder(reload:true); if(tabs.SelectedTab==jobsPage) refreshJobs();}
        };
        cleanup.Click+=(_,_)=>ReviewCopies();
        folder.TextChanged+=(_,_)=>{last=null;resetCleanup();};
        scanButton.Click+=(_,_)=>FindCopies();
        conflict.Items.AddRange(new object[]{"Сравнить и добавить номер, если файлы разные","Не перезаписывать (пропустить)","Перезаписывать"});
        conflict.SelectedIndex=0;
        pause.Click+=(_,_)=>{
            if(running==null) return;
            running.Paused=!running.Paused;
            pause.Text=running.Paused?Ui.T("Продолжить"):Ui.T("Пауза");
            Journal(running.Paused?"Пауза":"Продолжение",running.Summary);
            status.Text=running.Paused?Ui.T("Пауза после текущего запроса. ")+running.Summary:Ui.T("Продолжаю…");
        };
        var open=new Button{Text="Открыть папку"};
        open.Click+=(_,_)=>{
            if(FolderPreference.OpenTarget(folder.Text,last) is string target)
            {
                try { Process.Start(new ProcessStartInfo(target){UseShellExecute=true}); }
                catch(Exception ex){status.Text=ex.Message;}
            }
            else status.Text=Ui.T("Папка не найдена. Проверьте выбранный путь.");
        };
        var rescan=new Button{Text="Рескан"};
        var export=new Button{Text="Экспорт SHA-256…"};
        export.Click+=(_,_)=>Rescan(true);
        scanButton.EnabledChanged+=(_,_)=>export.Enabled=scanButton.Enabled;
        rescan.Click+=(_,_)=>Rescan();
        scanButton.EnabledChanged+=(_,_)=>rescan.Enabled=scanButton.Enabled;
        order.Click+=(_,_)=>Organize();
        scanButton.EnabledChanged+=(_,_)=>order.Enabled=scanButton.Enabled;
        var clear=new Button{Text="Очистить журнал"};
        clear.Click+=(_,_)=>{history.Items.Clear();previous="";};
        var language=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Язык / Language"};
        language.Items.AddRange(new object[]{"RU","EN"});
        language.SelectedIndex=Ui.English?1:0;
        scanButton.EnabledChanged+=(_,_)=>language.Enabled=scanButton.Enabled;

        SetupLayout(language,browse,open,paste,rescan,export,clear,help,filesHelp);
        var modes=conflict.Items.Cast<string>().ToArray();
        var headers=history.Columns.Cast<ColumnHeader>().Select(c=>c.Text).ToArray();
        var welcome=history.Items[0];
        Disposed+=(_,_)=>tips.Dispose();
        void ApplyLanguage()
        {
            SetTips(tips,
                (account,"Открыть Pinterest в профиле PinShelf для смены аккаунта.","Open Pinterest in the PinShelf profile to switch accounts."),
                (browser,"Выберите браузер для работы с Pinterest.","Choose a browser for Pinterest."),
                (language,"Сменить язык интерфейса.","Change the interface language."),
                (url,"Вставьте ссылку на главную, пин, поиск или изображение.","Enter a home feed, pin, search or image URL."),
                (paste,"Вставить ссылку из буфера обмена.","Paste a URL from the clipboard."),
                (folder,"Укажите полный путь к папке загрузки.","Enter the full path to the download folder."),
                (browse,"Выбрать папку и загрузить её настройки.","Choose a folder and load its settings."),
                (timestamp,"Создавать отдельную подпапку с датой и временем запуска.","Create a dated subfolder for each download."),
                (scanButton,"Найти точные копии в папке и подпапках.","Find identical files in this folder and its subfolders."),
                (cleanup,"Выбрать копии для перемещения в Корзину.","Choose duplicates to move to the Recycle Bin."),
                (conflict,"Выберите, что делать при совпадении имён файлов.","Choose what to do when file names match."),
                (limit,"Лимит новых картинок без основного пина. 0 — без ограничений.","Limit new images excluding the main pin. Use 0 for no limit."),
                (delay,"Пауза между запросами изображений в секундах.","Wait this many seconds between image requests."),
                (go,"Начать новую загрузку по указанной ссылке.","Start a new download from this URL."),
                (pause,"Приостановить загрузку после запроса или продолжить её.","Pause after the current request or resume downloading."),
                (cancel,"Остановить операцию. Скачанные файлы сохранятся.","Stop the operation and keep downloaded files."),
                (open,"Открыть папку загрузки в Проводнике.","Open the download folder in File Explorer."),
                (order,"Посмотреть новые номера файлов перед переименованием.","Preview file numbering before renaming."),
                (rescan,"Заново вычислить SHA-256 файлов в папке.","Recalculate SHA-256 hashes for files in this folder."),
                (export,"Сохранить таблицу контрольных сумм в текстовый файл.","Save the checksum table as a text file."),
                (clear,"Убрать записи с экрана. История сохранится.","Clear the display and keep saved history."));
            foreach(var translate in translations) translate();
            for(int i=0;i<headers.Length;i++) history.Columns[i].Text=Ui.T(headers[i]);
            applying=true;
            try {
                for(int i=0;i<modes.Length;i++) conflict.Items[i]=Ui.T(modes[i]);
            } finally {applying=false;}
            if(history.Items.Count==1 && history.Items[0]==welcome)
            {
                welcome.SubItems[1].Text=Ui.T("Готово");
                welcome.ToolTipText=welcome.SubItems[2].Text=Ui.T("Здесь появятся события загрузки");
            }
            stats.Text=Ui.T("Журнал загрузки");
            browser.Invalidate();
            status.Text=browser.SelectedIndex<0?NoBrowser:Ui.T("Для входа в Pinterest откроется отдельное окно браузера.");
            url.PlaceholderText=Ui.English?"https://www.pinterest.com/search/pins/?q=…":"https://ru.pinterest.com/search/pins/?q=…";
        }
        ApplyLanguage();
        language.SelectionChangeCommitted+=(_,_)=>{
            try {
                Ui.Select(language.SelectedIndex==1);
                ApplyLanguage();
            } catch(Exception error) {
                language.SelectedIndex=Ui.English?1:0;
                status.Text=Ui.T("Не удалось сохранить настройки. ")+error.Message;
            }
        };
        folder.Text=Preferences.StartupFolder();
        SwitchFolder();
        void Changed(object? sender,EventArgs args){
            if(applying) return;
            dirty=true;
            saveTimer.Stop();
            saveTimer.Start();
        }
        saveTimer.Tick+=(_,_)=>SavePreferences();
        url.TextChanged+=Changed;
        delay.TextChanged+=Changed;
        timestamp.CheckedChanged+=Changed;
        browser.SelectedIndexChanged+=Changed;
        conflict.SelectedIndexChanged+=Changed;
        limit.ValueChanged+=Changed;
        folder.Leave+=(_,_)=>{
            SwitchFolder();
            if(tabs.SelectedTab==jobsPage) refreshJobs();
        };
        FormClosed+=(_,_)=>{SwitchFolder();SavePreferences();saveTimer.Dispose();};
        go.Click+=(_,_)=>StartDownload();
        AcceptButton=go;
        cancel.Click+=(_,_)=>active?.Cancel();
        FormClosing+=(_,e)=>{if(active!=null){e.Cancel=true;closing=true;active.Cancel();}};
        Shown+=(_,_)=>{url.Focus();ReviewLegacy(loadedFolder);};
    }

    async void StartDownload(string? checkpoint=null)
    {
        if(active!=null) return;
        if(!SwitchFolder()){
            if(!Path.IsPathFullyQualified(folder.Text.Trim())) status.Text=Ui.T("Укажите полный путь к папке.");
            return;
        }
        if(!Downloader.TryDelay(delay.Text,out var seconds))
        {
            MessageBox.Show(this,Ui.T("Введите задержку от 0 до 3600 секунд, например 0,5."),"PinShelf");
            delay.Focus();
            delay.SelectAll();
            return;
        }
        var job=new Downloader{Resume=checkpoint,Delay=seconds};
        var elapsed=new System.Diagnostics.Stopwatch();
        using var refresh=new System.Windows.Forms.Timer{Interval=500};
        void UpdateStats() => stats.Text=job.Summary+Environment.NewLine+job.TransferSummary(elapsed.Elapsed);
        refresh.Tick+=(_,_)=>UpdateStats();
        running=job;
        job.Event=(kind,detail)=>BeginInvoke(new Action(()=>{if(running==job) Journal(kind,detail);}));
        job.OnPause=reason=>BeginInvoke(new Action(()=>{
            if(running!=job || !job.Paused) return;
            pause.Text=Ui.T("Продолжить");
            status.Text=reason;
            Journal("Пауза",reason);
        }));
        try {
            var address=Downloader.Parse(url.Text);
            if(browser.SelectedIndex<0 && address.Host!="i.pinimg.com") throw new InvalidOperationException(NoBrowser);
            if(!Path.IsPathFullyQualified(folder.Text)) throw new ArgumentException(Ui.T("Укажите полный путь к папке."));
            Directory.CreateDirectory(loadedFolder);
            SavePreferences(force:true);
            string dir=checkpoint==null ? Storage.Destination(loadedFolder,timestamp.Checked) : loadedFolder;
            last=dir;
            int max=(int)limit.Value;
            active=new CancellationTokenSource();
            var token=active.Token;
            var choice=(Browser)Math.Max(0,browser.SelectedIndex);
            var mode=(Conflict)conflict.SelectedIndex;
            resetCleanup();
            scanButton.Enabled=delay.Enabled=limit.Enabled=browser.Enabled=conflict.Enabled=timestamp.Enabled=go.Enabled=false;
            pause.Enabled=cancel.Enabled=true;
            status.Text=Ui.T("Начинаю загрузку…");
            Journal(checkpoint==null?"Старт":"Продолжение",address.AbsoluteUri);
            elapsed.Start();
            refresh.Start();
            UpdateStats();
            IProgress<string> progress=new Progress<string>(s=>{
                if(running!=job) return;
                UpdateStats();
                if(job.Paused) return;
                status.Text=s;
                if(s.StartsWith("HTTP 429")) Journal("Ожидание",s);
                else if(s.StartsWith(Ui.T("Запускаю")) || s.StartsWith(Ui.T("Проверяю"))) Journal("Подготовка",s);
            });
            string result;
            try {
                result=await Task.Run(()=>job.Run(address,dir,max,progress.Report,token,mode:mode,choice:choice));
            } finally {
                elapsed.Stop();
                refresh.Stop();
            }
            status.Text=result+"   •   "+job.Summary;
            Journal("Завершено",result);
        } catch(OperationCanceledException) when(active?.IsCancellationRequested==true) {Journal("Остановлено",job.Summary);status.Text=Ui.T("Остановлено   •   ")+job.Summary;}
          catch(Exception ex) {Journal("Ошибка",ex.Message);status.Text=ex.Message; if(!closing) MessageBox.Show(this,ex.Message,"PinShelf");}
        finally {
            active?.Dispose();
            active=null;
            scanButton.Enabled=delay.Enabled=limit.Enabled=browser.Enabled=conflict.Enabled=timestamp.Enabled=go.Enabled=true;
            pause.Enabled=cancel.Enabled=false;
            pause.Text=Ui.T("Пауза");
            UpdateStats();
            running=null;
            if(closing) Close();
        }
    }
}



















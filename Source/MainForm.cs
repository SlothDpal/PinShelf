using System.Diagnostics;

sealed partial class MainForm : Form
{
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
    readonly ComboBox browser=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly ComboBox conflict=new(){DropDownStyle=ComboBoxStyle.DropDownList};
    readonly CheckBox timestamp=new(){Text="Создавать в папке подпапку со штампом времени", Checked=false};
    readonly NumericUpDown limit=new(){Maximum=1000000,ThousandsSeparator=true};
    readonly Label status=new(){Text="Для входа в Pinterest откроется отдельное окно браузера."};
    readonly Button go=new(){Text="Скачать", BackColor=Color.FromArgb(179,18,53), ForeColor=Color.White, FlatStyle=FlatStyle.Flat};
    readonly Button cancel=new(){Text="Остановить",Enabled=false};
    readonly TextBox delay=new(){Text="0,5"};
    readonly Button pause=new(){Text="Пауза",Enabled=false};
    readonly Button resume=new(){Text="История загрузок…"};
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
        browser.SelectedIndex,conflict.SelectedIndex,(int)limit.Value);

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
            browser.SelectedIndex=saved.Browser;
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
        ClientSize=new Size(1145,610);
        StartPosition=FormStartPosition.CenterScreen;
        SetupJournal();
        AutoScroll=true;
        FormBorderStyle=FormBorderStyle.Sizable;
        MaximizeBox=true;
        BackColor=Color.White;
        void Place(Control c,int x,int y,int w,int h=30)
        {
            c.SetBounds(x,y,w,h);
            Controls.Add(c);
        }
        Place(new Label{Text="PinShelf", Font=new Font("Segoe UI",20,FontStyle.Bold)},24,14,137,44);
        var help=new LinkLabel{Text="Как скачать?"};
        Place(help,169,14,145,23);
        var filesHelp=new LinkLabel{Text="Папки и файлы"};
        Place(filesHelp,169,38,145,24);
        filesHelp.LinkClicked+=(_,_)=>MessageBox.Show(this,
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
        help.LinkClicked+=(_,_)=>MessageBox.Show(this,
            Ui.T("""
            1. Нажмите «Выбрать…» и укажите папку для картинок.
            2. Выберите установленный браузер.
            3. Скопируйте ссылку на поиск Pinterest или пин (можно pin.it).
               Для одной картинки скопируйте ссылку с i.pinimg.com.
               Нажмите «Вставить».
            4. Укажите лимит и нажмите «Скачать».
               Если Pinterest попросит войти, войдите в открывшемся окне.
            5. Нажмите «Открыть папку», чтобы посмотреть результат.

            Лимит 10 — до 10 новых картинок. 0 — без ограничения.
            У пина лимит касается только рекомендаций.

            После проверки в браузере нажмите «Продолжить», если стоит пауза.
            После остановки выберите «История загрузок…» → задание → «Возобновить».
            Если задания нет, нажмите «Другая папка…» и укажите папку с картинками.
            """),Ui.T("PinShelf — как скачать картинки"));
        Place(new Label{Text="Браузер"},327,26,81);
        browser.Items.AddRange(new object[]{"Mozilla Firefox","Google Chrome","Microsoft Edge"});
        browser.SelectedIndex=0;
        Place(browser,410,22,144);
        Place(new Label{Text="Ссылка на поиск Pinterest, пин или картинку"},26,70,570);
        Place(url,28,98,480);
        var paste=new Button{Text="Вставить"};
        Place(paste,516,95,116,32);
        paste.Click+=(_,_)=>{if(Clipboard.ContainsText()) url.Text=Clipboard.GetText().Trim();};
        Place(new Label{Text="Куда сохранить"},26,142,450);
        Place(folder,28,169,480);
        var browse=new Button{Text="Выбрать…"};
        Place(browse,516,166,116,32);
        browse.Click+=(_,_)=>{
            string initial=FolderPreference.StartAt(folder.Text);
            using var dlg=new FolderBrowserDialog{InitialDirectory=initial,SelectedPath=initial};
            if(dlg.ShowDialog(this)==DialogResult.OK) {folder.Text=dlg.SelectedPath; SwitchFolder(reload:true);}
        };
        Place(timestamp,28,205,435,34);
        Place(scanButton,470,205,162,34);
        Place(cleanup,470,306,162,34);
        cleanup.Click+=(_,_)=>ReviewCopies();
        folder.TextChanged+=(_,_)=>{last=null;resetCleanup();};
        scanButton.Click+=(_,_)=>FindCopies();
        Place(new Label{Text="Если файл уже есть"},26,257,165);
        conflict.Items.AddRange(new object[]{"Сравнить и добавить номер, если файлы разные","Не перезаписывать (пропустить)","Перезаписывать"});
        conflict.SelectedIndex=0;
        Place(conflict,192,253,440);
        Place(new Label{Text="Лимит картинок"},26,309,134);
        Place(limit,164,306,108);
        Place(new Label{Text="0 — без ограничения"},286,309,180);
        Place(go,28,410,130,40);
        Place(cancel,315,410,140,40);
        Place(pause,166,410,140,40);
        Place(new Label{Text="Задержка, с"},26,362,130);
        Place(delay,164,359,108);
        Place(new Label{Text="Напр. 0,5"},284,362,105);
        Place(resume,390,354,242,36);
        resume.Click+=(_,_)=>ShowHistory(last??folder.Text.Trim());
        pause.Click+=(_,_)=>{
            if(running==null) return;
            running.Paused=!running.Paused;
            pause.Text=running.Paused?Ui.T("Продолжить"):Ui.T("Пауза");
            Journal(running.Paused?"Пауза":"Продолжение",running.Summary);
            status.Text=running.Paused?Ui.T("Пауза после текущего запроса. ")+running.Summary:Ui.T("Продолжаю…");
        };
        var open=new Button{Text="Открыть папку"};
        Place(open,470,410,162,40);
        open.Click+=(_,_)=>{
            if(FolderPreference.OpenTarget(folder.Text,last) is string target)
            {
                try { Process.Start(new ProcessStartInfo(target){UseShellExecute=true}); }
                catch(Exception ex){status.Text=ex.Message;}
            }
            else status.Text=Ui.T("Папка не найдена. Проверьте выбранный путь.");
        };
        Place(order,28,464,184,36);
        var rescan=new Button{Text="Рескан"};
        Place(rescan,218,464,90,36);
        var export=new Button{Text="Экспорт SHA-256…"};
        Place(export,314,464,156,36);
        export.Click+=(_,_)=>Rescan(true);
        scanButton.EnabledChanged+=(_,_)=>export.Enabled=scanButton.Enabled;
        rescan.Click+=(_,_)=>Rescan();
        scanButton.EnabledChanged+=(_,_)=>rescan.Enabled=scanButton.Enabled;
        order.Click+=(_,_)=>Organize();
        scanButton.EnabledChanged+=(_,_)=>order.Enabled=scanButton.Enabled;
        var clear=new Button{Text="Очистить журнал"};
        Place(clear,476,464,156,36);
        clear.Click+=(_,_)=>{history.Items.Clear();previous="";};
        Place(status,26,514,605,90);
        var language=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Язык / Language"};
        language.Items.AddRange(new object[]{"RU","EN"});
        language.SelectedIndex=Ui.English?1:0;
        Place(language,562,22,70);
        scanButton.EnabledChanged+=(_,_)=>language.Enabled=scanButton.Enabled;

        var captions=Controls.Cast<Control>().Where(c=>c is ButtonBase or Label && c!=status)
            .Select(c=>(Control:c,Caption:c.Text)).ToArray();
        var modes=conflict.Items.Cast<string>().ToArray();
        var headers=history.Columns.Cast<ColumnHeader>().Select(c=>c.Text).ToArray();
        var welcome=history.Items[0];
        var tips=new ToolTip();
        Disposed+=(_,_)=>tips.Dispose();
        void ApplyLanguage()
        {
            SetTips(tips,
                (help,"Показать шаги загрузки.","Show the download steps."),
                (filesHelp,"Узнать, где хранятся файлы и история.","Learn where files and history are stored."),
                (browser,"Выберите браузер для работы с Pinterest.","Choose a browser for Pinterest."),
                (language,"Сменить язык интерфейса.","Change the interface language."),
                (url,"Вставьте ссылку на пин, поиск или изображение.","Enter a pin, search or image URL."),
                (paste,"Вставить ссылку из буфера обмена.","Paste a URL from the clipboard."),
                (folder,"Укажите полный путь к папке загрузки.","Enter the full path to the download folder."),
                (browse,"Выбрать папку и загрузить её настройки.","Choose a folder and load its settings."),
                (timestamp,"Создавать отдельную подпапку с датой и временем запуска.","Create a dated subfolder for each download."),
                (scanButton,"Найти точные копии в папке и подпапках.","Find identical files in this folder and its subfolders."),
                (cleanup,"Выбрать копии для перемещения в Корзину.","Choose duplicates to move to the Recycle Bin."),
                (conflict,"Выберите, что делать при совпадении имён файлов.","Choose what to do when file names match."),
                (limit,"Лимит новых картинок без основного пина. 0 — без ограничений.","Limit new images excluding the main pin. Use 0 for no limit."),
                (delay,"Пауза между запросами изображений в секундах.","Wait this many seconds between image requests."),
                (resume,"Открыть историю папки и выбрать задание для продолжения.","Open folder history to resume a download."),
                (go,"Начать новую загрузку по указанной ссылке.","Start a new download from this URL."),
                (pause,"Приостановить загрузку после запроса или продолжить её.","Pause after the current request or resume downloading."),
                (cancel,"Остановить операцию. Скачанные файлы сохранятся.","Stop the operation and keep downloaded files."),
                (open,"Открыть папку загрузки в Проводнике.","Open the download folder in File Explorer."),
                (order,"Посмотреть новые номера файлов перед переименованием.","Preview file numbering before renaming."),
                (rescan,"Заново вычислить SHA-256 файлов в папке.","Recalculate SHA-256 hashes for files in this folder."),
                (export,"Сохранить таблицу контрольных сумм в текстовый файл.","Save the checksum table as a text file."),
                (clear,"Убрать записи с экрана. История сохранится.","Clear the display and keep saved history."));
            foreach(var item in captions) item.Control.Text=Ui.T(item.Caption);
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
            status.Text=Ui.T("Для входа в Pinterest откроется отдельное окно браузера.");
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
        folder.Leave+=(_,_)=>SwitchFolder();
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
            if(!Path.IsPathFullyQualified(folder.Text)) throw new ArgumentException(Ui.T("Укажите полный путь к папке."));
            Directory.CreateDirectory(loadedFolder);
            SavePreferences(force:true);
            string dir=checkpoint==null ? Storage.Destination(loadedFolder,timestamp.Checked) : loadedFolder;
            last=dir;
            int max=(int)limit.Value;
            active=new CancellationTokenSource();
            var token=active.Token;
            var choice=(Browser)browser.SelectedIndex;
            var mode=(Conflict)conflict.SelectedIndex;
            resetCleanup();
            scanButton.Enabled=delay.Enabled=resume.Enabled=limit.Enabled=browser.Enabled=conflict.Enabled=timestamp.Enabled=go.Enabled=false;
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
            scanButton.Enabled=delay.Enabled=resume.Enabled=limit.Enabled=browser.Enabled=conflict.Enabled=timestamp.Enabled=go.Enabled=true;
            pause.Enabled=cancel.Enabled=false;
            pause.Text=Ui.T("Пауза");
            UpdateStats();
            running=null;
            if(closing) Close();
        }
    }
}



















using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web;

sealed partial class Downloader
{
    static readonly HttpClient http = new() {
        Timeout=TimeSpan.FromSeconds(15), MaxResponseContentBufferSize=50*1024*1024,
        DefaultRequestHeaders = { {"User-Agent","Mozilla/5.0"} }
    };
    static bool Pinterest(Uri u) => Regex.IsMatch(u.Host,@"^([a-z0-9-]+\.)*pinterest\.(com|ru|fr|de|it|es|ca|co\.uk|com\.au|jp|ch|at|pt|nl|se|com\.mx|com\.br|co\.kr|cl|dk|nz|ph|ie|co\.in)$");
    internal static bool Home(Uri u) => Pinterest(u) && u.AbsolutePath=="/";
    static string Pin(Uri u) => Regex.Match(u.AbsolutePath,@"^/pin/(?:[^/]*--)?(\d+)/?$").Groups[1].Value;
    static string? Query(Uri u) => u.AbsolutePath.TrimEnd('/')=="/search/pins" ? HttpUtility.ParseQueryString(u.Query)["q"] : null;

    public static Uri Parse(string input)
    {
        string s=input.Trim().Replace(@"\&","&");
        var link=Regex.Match(s,@"https?://[^\s)]+",RegexOptions.IgnoreCase);
        s=link.Success ? link.Value : "https://"+s;
        if(Uri.TryCreate(s,UriKind.Absolute,out var u) && u.IsDefaultPort && u.UserInfo=="")
        {
            // Unknown regional hosts are aliases only. Never open them directly.
            if(!Pinterest(u) && Regex.IsMatch(u.Host,@"^([a-z0-9-]+\.)*pinterest\.((co|com)\.)?[a-z]{2}$"))
                u=new UriBuilder(u){Host="www.pinterest.com"}.Uri;
            if(u.Host=="i.pinimg.com" || (u.Host=="pin.it" && Regex.IsMatch(u.AbsolutePath,@"^/[\w-]+/?$")) ||
             Home(u) || (Pinterest(u) && (Pin(u)!="" || !string.IsNullOrWhiteSpace(Query(u)))))
                return new UriBuilder(u){Scheme="https",Port=-1}.Uri;
        }
        throw new ArgumentException(Ui.T("Вставьте ссылку на главную Pinterest, пин, поиск, pin.it или i.pinimg.com."));
    }

    static string? Format(byte[] b)
    {
        if(b.Length<16) return null;
        ReadOnlySpan<byte> s=b;
        if(b[0]==255 && b[1]==216 && b[2]==255) return "jpg";
        if(b[0]==137 && s[1..].StartsWith("PNG\r\n\x1a\n"u8)) return "png";
        if(s.StartsWith("GIF8"u8)) return "gif";
        if(s.StartsWith("RIFF"u8) && s[8..].StartsWith("WEBP"u8)) return "webp";
        if(s[4..].StartsWith("ftypavif"u8)) return "avif";
        return null;
    }

    internal static string Key(Uri u) => string.Concat(u.Segments.Skip(2));
    async Task<(byte[] bytes,string ext,Uri url)?> Fetch(Uri u,CancellationToken ct)
    {
        var key=Key(u);
        foreach(var src in new[]{new Uri("https://i.pinimg.com/originals/"+key),new Uri("https://i.pinimg.com/736x/"+key),u}.Distinct())
        {
            for(int attempt=0;;attempt++)
            {
            await Gate(ct);
            var wait=nextRequest-DateTimeOffset.UtcNow;
            if(wait>TimeSpan.Zero) await Task.Delay(wait,ct);
            await Gate(ct,true);
            try {
                using var r=await http.GetAsync(src,ct);
                nextRequest=DateTimeOffset.UtcNow.AddSeconds(Delay);
                if((int)r.StatusCode==429)
                {
                    Event?.Invoke("Ограничение","HTTP 429 • "+src.Host);
                    state.Until=Deadline(r.Headers.RetryAfter,attempt);
                    db.Save(path,state);
                    continue;
                }
                if(!r.IsSuccessStatusCode) break;
                var bytes=await r.Content.ReadAsByteArrayAsync(ct);
                Interlocked.Add(ref received,bytes.LongLength);
                if(Format(bytes) is string ext) return (bytes,ext,src);
            } catch(HttpRequestException) { }
              catch(TaskCanceledException) when(!ct.IsCancellationRequested) { }
            break;
            }
        }
        return null;
    }

    long received;
    public long Received => Interlocked.Read(ref received);

    public string TransferSummary(TimeSpan elapsed)
    {
        static string Size(double bytes)
        {
            string[] units=Ui.English ? ["B","KB","MB","GB","TB"] : ["Б","КБ","МБ","ГБ","ТБ"];
            int i=0;
            while(bytes>=1000 && i<units.Length-1){bytes/=1000;i++;}
            return $"{bytes:0.##} {units[i]}";
        }
        long total=Received;
        var speed=Size(elapsed.TotalSeconds>0 ? total/elapsed.TotalSeconds : 0);
        var time=$"{(long)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        return Ui.English ? $"Received {Size(total)}   •   Avg {speed}/s   •   {time}"
                          : $"Получено {Size(total)}   •   Средняя {speed}/с   •   {time}";
    }

    public Action<string,string>? Event {get;set;}
    public int Saved {get;private set;}
    int failed, skipped;
    readonly HashSet<string> seen=new();
    public string Summary => (Ui.English ? $"Saved {Saved}   •   Skipped {skipped}   •   Errors {failed}" : $"Сохранено {Saved}   •   Пропущено {skipped}   •   Ошибок {failed}");

    public async Task<string> Run(Uri url,string dir,int limit,Action<string> report,CancellationToken ct,bool test=false,Conflict mode=Conflict.Compare,Browser choice=Browser.Firefox)
    {
        Directory.CreateDirectory(dir);
        using var guard=Checksums.Lock(dir);
        using var catalog=new Catalog(dir);
        db=catalog;
        Ordering.EnsureReady(dir);
        db.Import(dir);

        notify=report;
        path=Resume??Guid.NewGuid().ToString("N");
        state=Resume==null?new Checkpoint{Url=url.AbsoluteUri}:db.Load(path);
        if(state.Url!=url.AbsoluteUri) throw new IOException(Ui.T("Ссылка не совпадает с заданием."));
        db.Event(path,"Запуск","",url.AbsoluteUri);
        string outcome="Прервано";
        try {
            var result=await Execute();
            outcome=result;
            return Ui.Outcome(result);
        } catch(OperationCanceledException){outcome="Остановлено";throw;}
        finally {db.Save(path,state,outcome);}
        async Task<string> Execute()
        {
        int count=state.Count, next=state.Next;
        bool mainSaved=state.Main;
        void Record(Uri image)
        {
            state.Done.Add(Key(image));
            state.Count=count; state.Next=next; state.Main=mainSaved;
            db.Save(path,state);
        }
        db.Save(path,state);
        if(limit>0 && count>=limit) return "Лимит уже достигнут";
        await Gate(ct);
        report(Ui.T("Проверяю индекс SQLite…"));
        var index=new Checksums(dir,db);
        await index.Load(ct,progress:report);

        Event?.Invoke("SHA-256",(Ui.English ? $"Files {index.Count} • From SQLite {index.Reused}" : $"Файлов {index.Count} • Из SQLite {index.Reused}"));
        if(Resume!=null && state.Renumbered)
        {
            next=Math.Max(next,index.Count+1);
            if(mode==Conflict.Overwrite) mode=Conflict.Compare;
        }
        async Task Save(Uri image,bool main)
        {
            if(state.Done.Contains(Key(image))) { skipped++; return; }
            var known=mode==Conflict.Overwrite?"":db.Known(Key(image));
            if(known!="" && await index.Match(known,ct) is string found)
            {
                skipped++;mainSaved|=main;
                db.Event(path,"Уже загружено",found,image.AbsoluteUri);
                Event?.Invoke("Копия",found+Ui.T(" • без загрузки"));
                Record(image);report(Summary);return;
            }
            var result=await Fetch(image,ct);
            if(result is not {} file) { failed++; Event?.Invoke("Ошибка",image.AbsoluteUri); db.Event(path,"Ошибка","",image.AbsoluteUri); return; }
            var digest=Convert.ToHexString(SHA256.HashData(file.bytes));
            var match=mode==Conflict.Overwrite?null:await index.Match(digest,ct);
            if(match!=null || (mode==Conflict.Overwrite && state.Hashes.Contains(digest)))
            {
                skipped++;
                mainSaved|=main;
                Event?.Invoke("Копия",match??Ui.T("Уже обработано"));
                db.Event(path,"Копия пропущена",match??"",file.url.AbsoluteUri);
                if(match!=null)db.Remember(Key(image),digest);
                Record(image);
                report(Summary);
                return;
            }
            string stem=main?"0000_main":(next++).ToString("D4");
            var (name,written)=Storage.Save(dir,stem,file.ext,file.bytes,mode);
            if(!written)
            {
                skipped++;
                mainSaved|=main;
                Event?.Invoke("Пропуск",name);
                db.Event(path,"Пропущено",name,file.url.AbsoluteUri);
                Record(image);
                report(Summary);
                return;
            }

            state.Hashes.Add(digest);
            if(!main) count++;
            var info=new FileInfo(Path.Combine(dir,name));
            mainSaved|=main;
            db.Transaction(()=>{
                db.Event(path,"Сохранено",name,file.url.AbsoluteUri);
                db.FileRow(name,digest,info.Length,info.LastWriteTimeUtc.Ticks);
                db.Remember(Key(image),digest);
                Record(image);
            });
            Saved++;
            Event?.Invoke("Сохранено",name);
            report(Summary);
        }
        if(url.Host=="i.pinimg.com") { await Save(url,true); return Saved>0?"Готово":skipped>0?"Файл уже есть":"Картинка недоступна"; }
        report((Ui.English ? $"Starting {choice}…" : $"Запускаю {choice}…"));
        using IBrowser browser=choice is Browser.Firefox or Browser.FirefoxLocal ? new Firefox(choice) : new Chromium(choice);
        browser.Start(url.AbsoluteUri,test,ct);
        current=browser;
        bool home=Home(url);
        string? query=Query(url);
        string pin=Pin(url);
        int idle=0;
        string reason="Новые картинки не появляются";
        while(true)
        {
            await Task.Delay(1600,ct);
            await Gate(ct,true);
            var data=browser.Scan();
            var page=new Uri(data[3].GetString()!);
            if(!home && Pinterest(page) && pin=="" && query==null) { pin=Pin(page); query=Query(page); }
            if(home ? !Home(page) : !Pinterest(page) || (query!=null ? Query(page)!=query : pin=="" || Pin(page)!=pin))
            {
                report(Ui.T("Ожидаю страницу Pinterest. Если нужно, войдите в браузере."));
                if(++idle>=60) {reason="Страница недоступна";break;}
                continue;
            }
            int before=seen.Count;
            if(pin!="" && Uri.TryCreate(data[0].GetString(),UriKind.Absolute,out var main)
                && main.Host=="i.pinimg.com" && seen.Add(Key(main))) await Save(main,true);
            foreach(var item in data[1].EnumerateArray())
            {
                await Gate(ct);
                if(!Uri.TryCreate(item.GetString(),UriKind.Absolute,out var image) || image.Host!="i.pinimg.com" ||
                    image.Scheme!="https" || !seen.Add(Key(image))) continue;
                await Save(image,false);
                if(limit>0 && count>=limit) break;
            }
            if(limit>0 && count>=limit) { reason="Достигнут лимит";break; }
            idle=before==seen.Count?idle+1:0;
            if(next>1 && idle>=7) break;
            if(idle>=60) {reason="Нет доступных карточек";break;}
            report(idle>=3 && next==1 ? Ui.T("Если Pinterest просит вход, войдите в окне браузера.") : Summary+Ui.T("   •   Прокручиваю…"));
        }
        return reason+(pin!="" && !mainSaved?" • исходник не сохранён":"");
    }
    }
}



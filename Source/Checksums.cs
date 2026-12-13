using System.Security.Cryptography;

sealed partial class Catalog
{
    public void ForgetFile(string name)=>Query($"DELETE FROM files WHERE name={Q(name)}");
    public IEnumerable<string> NamesFor(string hash)=>Query($"SELECT name FROM files WHERE hash={Q(hash)}").Select(x=>x[0]);

    public void Export(string target)
    {
        if(!string.Equals(Path.GetExtension(target),".txt",StringComparison.OrdinalIgnoreCase))
            throw new IOException(Ui.T("Для экспорта выберите файл .txt"));
        if(File.Exists(target) && File.ReadLines(target).FirstOrDefault()!=Checksums.Header)
            throw new IOException(Ui.T("Выберите другое имя. Этот файл не является таблицей PinShelf."));
        string tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var output=new StreamWriter(tmp)){
                output.WriteLine(Checksums.Header);
                foreach(var row in Query("SELECT hash,bytes,ticks,name FROM files ORDER BY name"))
                    output.WriteLine(string.Join('\t',row));
            }
            File.Move(tmp,target,true);
        } finally {File.Delete(tmp);}
    }
}

sealed class Checksums(string root,Catalog db)
{
    public static FileStream Lock(string root) =>
        new FileStream(Path.Combine(root,".pinshelf-index.lock"),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,4096,FileOptions.DeleteOnClose);
    public const string Header="# PinShelf SHA256\tbytes\tUTC-ticks\tname";
    public int Reused {get;private set;}
    public int Count {get;private set;}
    public static bool ImageExtension(string extension)=>extension.ToLowerInvariant() is
        ".jpg" or ".jpeg" or ".jfif" or ".png" or ".gif" or ".webp" or ".avif" or ".bmp" or ".heic" or ".tif" or ".tiff";
    public static IEnumerable<FileInfo> Images(string dir) =>
        new DirectoryInfo(dir).EnumerateFiles().Where(f=>
            !f.Attributes.HasFlag(FileAttributes.ReparsePoint) && ImageExtension(f.Extension));

    public static async Task<string> Hash(FileInfo f,CancellationToken ct)
    {
        using var file=f.OpenRead();
        return Convert.ToHexString(await SHA256.HashDataAsync(file,ct));
    }

    // Hash before opening a write transaction. Cancellation never exposes a partial inventory.
    public async Task Load(CancellationToken ct,bool rebuild=false,Action<string>? progress=null,
        string? batch=null,Ordering.Row[]? changes=null,Dictionary<string,string>? verified=null)
    {
        Count=Reused=0;
        var previous=db.Query("SELECT name,hash,bytes,ticks FROM files").ToDictionary(r=>r[0],StringComparer.Ordinal);
        var updates=new List<(string name,string hash,long bytes,long ticks)>();
        foreach(var f in Images(root))
        {
            ct.ThrowIfCancellationRequested();
            long size=f.Length,ticks=f.LastWriteTimeUtc.Ticks;
            var fresh=verified?.GetValueOrDefault(f.Name);
            if(previous.Remove(f.Name,out var old) && !rebuild && (fresh==null || fresh==old[1]) && old[2]==size.ToString() && old[3]==ticks.ToString()
                && old[1].Length==64 && old[1].All(Uri.IsHexDigit)) Reused++;
            else {
                string hash=fresh??await Hash(f,ct);
                f.Refresh();
                if(!f.Exists || f.Length!=size || f.LastWriteTimeUtc.Ticks!=ticks)
                    throw new IOException(Ui.T("Файл изменился во время проверки: ")+f.Name);
                updates.Add((f.Name,hash,size,ticks));
            }
            Count++;
            if(Count%250==0) progress?.Invoke((Ui.English ? $"Checked {Count} • From SQLite {Reused}" : $"Проверено {Count} • Из SQLite {Reused}"));
        }
        ct.ThrowIfCancellationRequested();
        void Apply()
        {
            foreach(var name in previous.Keys){ct.ThrowIfCancellationRequested();db.ForgetFile(name);}
            foreach(var row in updates){
                ct.ThrowIfCancellationRequested();
                db.FileRow(row.name,row.hash,row.bytes,row.ticks);
            }
            ct.ThrowIfCancellationRequested();
        }
        if(batch!=null && changes!=null) db.Rename(batch,changes,Apply);
        else if(previous.Count!=0 || updates.Count!=0) db.Transaction(Apply);
    }

    public async Task<string?> Match(string hash,CancellationToken ct)
    {
        foreach(string name in db.NamesFor(hash))
        {
            if(name!=Path.GetFileName(name) || !ImageExtension(Path.GetExtension(name)))continue;
            var f=new FileInfo(Path.Combine(root,name));
            if(!f.Exists || f.Attributes.HasFlag(FileAttributes.ReparsePoint)){db.ForgetFile(name);continue;}
            string actual=await Hash(f,ct);
            if(actual==hash) return name;
            db.FileRow(name,actual,f.Length,f.LastWriteTimeUtc.Ticks);
        }
        return null;
    }
}


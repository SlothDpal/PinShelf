using System.Security.Cryptography;

static class Duplicates
{
    public static async Task<string> Scan(string root,Action<string,string,string?> emit,
        Action<string> progress,CancellationToken ct,Action<string[],string>? found=null)
    {
        using var guard=Checksums.Lock(root);
        Ordering.EnsureReady(root);
        using var db=new Catalog(root);
        db.Import(root);
        var verified=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var sizes=new Dictionary<long,List<string>>();
        int total=0,errors=0,groups=0,duplicates=0,checkedFiles=0;
        long bytes=0;
        var dirs=new Stack<string>();
        dirs.Push(root);
        void Error(string path)
        {
            errors++;
            if(errors<=20) emit("Ошибка",Ui.T("Недоступно • ")+Path.GetRelativePath(root,path),path);
        }
        while(dirs.TryPop(out string? dir))
        {
            ct.ThrowIfCancellationRequested();
            try {
                foreach(var f in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    ct.ThrowIfCancellationRequested();
                    if(f.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    if(f is DirectoryInfo) { dirs.Push(f.FullName); continue; }
                    if(!Checksums.ImageExtension(f.Extension)) continue;
                    long size=((FileInfo)f).Length;
                    if(size==0) continue;
                    if(!sizes.TryGetValue(size,out var files)) sizes[size]=files=new();
                    files.Add(f.FullName);
                    if(++total%250==0) progress((Ui.English ? $"Images found • {total}" : $"Найдено изображений • {total}"));
                }
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Error(dir);}
        }
        int candidates=sizes.Values.Where(g=>g.Count>1).Sum(g=>g.Count);
        emit("Найдено",(Ui.English ? $"{total} files • {candidates} with matching sizes" : $"{total} файлов • {candidates} с совпадением размера"),null);
        long lastUpdate=0;
        foreach(var pair in sizes)
        {
            if(pair.Value.Count<2) continue;
            var map=new Dictionary<string,List<string>>();
            foreach(string path in pair.Value)
            {
                ct.ThrowIfCancellationRequested();
                try {
                    var info=new FileInfo(path);
                    var hash=await Checksums.Hash(info,ct);
                    if(string.Equals(info.DirectoryName,Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)),StringComparison.OrdinalIgnoreCase))
                        verified[info.Name]=hash;
                    if(!map.TryGetValue(hash,out var matches)) map[hash]=matches=new();
                    matches.Add(path);
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException){Error(path);}
                checkedFiles++;
                if(Environment.TickCount64-lastUpdate>150){
                    progress((Ui.English ? $"Comparing {checkedFiles} of {candidates}   •   Duplicates {duplicates}" : $"Сравнение {checkedFiles} из {candidates}   •   Копий {duplicates}"));
                    lastUpdate=Environment.TickCount64;
                }
            }
            foreach(var (digest,matches) in map.Where(g=>g.Value.Count>1))
            {
                ct.ThrowIfCancellationRequested();
                found?.Invoke(matches.OrderBy(File.GetLastWriteTimeUtc).ThenBy(x=>x).ToArray(),digest);
                duplicates+=matches.Count-1;
                bytes+=pair.Key*(matches.Count-1);
                emit((Ui.English ? $"Group {++groups}" : $"Группа {++groups}"),(Ui.English ? $"{matches.Count} files • {pair.Key:N0} bytes each" : $"{matches.Count} файла • по {pair.Key:N0} Б"),null);
                foreach(var file in matches.OrderBy(x=>x))
                    emit("Совпадение",Path.GetRelativePath(root,file),file);
            }
        }
        if(errors==0)
            await new Checksums(root,db).Load(ct,progress:progress,verified:verified);
        return (Ui.English ? $"Files {total}  •  Groups {groups}  •  Duplicates {duplicates}  •  {bytes/1048576d:N2} MB  •  Errors {errors}" : $"Файлов {total}  •  Групп {groups}  •  Копий {duplicates}  •  {bytes/1048576d:N2} МБ  •  Ошибок {errors}");
    }
}



using System.Text.Json;
using System.Text.RegularExpressions;

sealed partial class Catalog
{
    public void Import(string root)
    {
        var pending=Directory.EnumerateFiles(root).Where(p=>LegacyName(Path.GetFileName(p)) && !File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint)
            && Scalar($"SELECT count(*) FROM imports WHERE name={Q(Path.GetFileName(p))}")=="0").ToArray();
        if(pending.Length==0)return;
        Transaction(()=>{
            foreach(var file in pending)
            {
                string name=Path.GetFileName(file),body=File.ReadAllText(file);
                Query($"INSERT INTO imports VALUES({Q(name)},{Q(body)})");
                if(name.EndsWith(".json")){
                    var cp=JsonSerializer.Deserialize<Checkpoint>(body)??throw new InvalidDataException(name);
                    if(cp.Url=="" || cp.Done==null || cp.Hashes==null) throw new InvalidDataException(name);
                    if(File.Exists(Path.Combine(root,".pinshelf-renamed"))) cp.Renumbered=true;
                    var time=DateTime.ParseExact(name.Substring(9,19),"yyyyMMdd-HHmmss-fff",System.Globalization.CultureInfo.InvariantCulture);
                    Save(name,cp,"Импорт",time.ToString("yyyy-MM-dd HH:mm:ss"));
                } else if(name.EndsWith(".tsv")){
                    foreach(string line in File.ReadLines(file).Skip(1)){
                        var a=line.Split('\t');
                        if(a.Length!=3)throw new InvalidDataException(name);
                        Map(name,a[0],a[1],a[2]);
                    }
                } else {
                    string session="";
                    int number=0;
                    foreach(string line in File.ReadLines(file)){
                        if(string.IsNullOrWhiteSpace(line)) continue;
                        var a=line.Split('\t');
                        if(a.Length==1 && Uri.TryCreate(line,UriKind.Absolute,out _)){
                            session="legacy-"+(++number);
                            Event(session,"Запуск","",line);
                        } else if(a.Length==3)Event(session,a[0],a[1],a[2]);
                        else if(a.Length==2 && (a[0]=="Ошибка" || a[0]=="Перенумерация"))Event(session,a[0],"",a[1]);
                        else if(a.Length==2)Event(session,"Сохранено",a[0],a[1]);
                        else Event(session,"Архив","",line);
                    }
                }
            }
        });
    }
}

sealed partial class Catalog
{
    static bool LegacyName(string name)=>Regex.IsMatch(name,
        @"\A(links\.txt|PinShelf-\d{8}-\d{6}-\d{3}\.json|PinShelf-[a-fA-F0-9]{32}\.renamed\.tsv)\z");

    public static bool HasLegacy(string root)=>Directory.EnumerateFiles(root).Any(path=>
        LegacyName(Path.GetFileName(path)) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)
        && (Path.GetFileName(path)!="links.txt" || PinShelfLog(File.ReadAllText(path))));

    static bool PinShelfLog(string body)=>body.Split('\n').Any(line=>
        Uri.TryCreate(line.Trim(),UriKind.Absolute,out var uri) && uri.Scheme is "http" or "https" &&
        (uri.Host is "pinterest.com" or "pin.it" || uri.Host.EndsWith(".pinterest.com") || uri.Host.EndsWith(".pinimg.com")));

    public bool Redundant(string root,string name)
    {
        if(name!="checksums.txt" && !LegacyName(name)) return false;
        string path=Path.Combine(root,name);
        if(!File.Exists(path) || File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) return false;
        if(name=="checksums.txt"){
            using var lines=File.ReadLines(path).GetEnumerator();
            if(!lines.MoveNext() || lines.Current!=Checksums.Header) return false;
            var rows=Query("SELECT hash,bytes,ticks,name FROM files").Select(r=>string.Join('\t',r)).ToHashSet();
            if(rows.Count==0) return false;
            while(lines.MoveNext()) if(!rows.Remove(lines.Current)) return false;
            return rows.Count==0;
        }
        var original=Query($"SELECT body FROM imports WHERE name={Q(name)}").FirstOrDefault();
        if(original==null || original[0].Length==0 || original[0].Contains('�') || original[0]!=File.ReadAllText(path)) return false;
        return name!="links.txt" || PinShelfLog(original[0]);
    }

    public string[] RedundantFiles(string root)=>Directory.EnumerateFiles(root)
        .Select(p=>Path.GetFileName(p)).Where(name=>Redundant(root,name)).Order().ToArray();
}



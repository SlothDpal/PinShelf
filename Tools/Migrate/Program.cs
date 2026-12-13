using System.Text.Json;
using System.Text.Json.Nodes;

if(args.Length!=3 || args[0] is not ("stage" or "check"))throw new ArgumentException("stage|check source destination");
string root=Path.GetFullPath(args[1]), target=Path.GetFullPath(args[2]);
string P(string n)=>Path.Combine(root,n);
var files=Directory.GetFiles(root,"PinShelf-*.json");
var map=Directory.GetFiles(root,"PinShelf-*.renamed.tsv").Single();
var links=File.ReadAllLines(P("links.txt")).Where(l=>!string.IsNullOrWhiteSpace(l)).ToArray();
var sums=File.ReadLines(P("checksums.txt")).Skip(1).Select(l=>l.Split('\t')).ToDictionary(f=>f[3]);
var jpg=Directory.GetFiles(root,"*.jpg").Select(p=>Path.GetFileName(p)).ToHashSet();
if(files.Length!=3 || sums.Count!=568 || !jpg.SetEquals(sums.Keys))throw new IOException("Unexpected source");
var rows=File.ReadAllLines(map).Skip(1).ToArray();
if(args[0]=="stage")
{
    if(File.Exists(Path.Combine(target,"pinshelf.db")))throw new IOException("Already staged");
    using var staging=new Catalog(target);
    staging.Import(root);
    staging.Sync(root);
    // Only the most recent saved source for a name is authoritative.
    var keys=new Dictionary<string,HashSet<string>>();
    foreach(var item in staging.Query("SELECT name,url FROM events WHERE seq IN (SELECT MAX(seq) FROM events WHERE kind='Сохранено' GROUP BY name)")){
        var u=new Uri(item[1]);
        if(u.Host!="i.pinimg.com" || u.Segments.Length<4)continue;
        string key=string.Concat(u.Segments.Skip(2));
        if(!keys.ContainsKey(key))keys[key]=new();
        keys[key].Add(sums[item[0]][0]);
    }
    staging.Transaction(()=>{foreach(var (key,set) in keys) if(set.Count==1) staging.Remember(key,set.Single());});
}
if(!File.Exists(Path.Combine(target,"pinshelf.db"))) throw new IOException("Missing database");
using var db=new Catalog(target);
void Check(bool ok,string field){if(!ok)throw new IOException("Mismatch: "+field);}
Check(db.Scalar("PRAGMA integrity_check")=="ok","integrity");
var originals=db.Query("SELECT name,body FROM imports").ToDictionary(r=>r[0],r=>r[1]);
foreach(var file in files.Append(map).Append(P("links.txt")))
    Check(originals[Path.GetFileName(file)]==File.ReadAllText(file),"raw records");
foreach(var file in files)
    Check(JsonNode.DeepEquals(JsonNode.Parse(File.ReadAllText(file)),JsonSerializer.SerializeToNode(db.Load(Path.GetFileName(file)))),"job");
var actual=db.Query("SELECT name,hash,bytes,ticks FROM files");
Check(actual.Count==sums.Count && actual.All(r=>sums[r[0]].Take(3).SequenceEqual(r.Skip(1))),"checksums");
var changes=db.Query("SELECT old,new,temp FROM renames ORDER BY rowid");
Check(changes.Select(r=>string.Join('\t',r)).SequenceEqual(rows),"renames");
var events=db.Query("SELECT kind,name,url FROM events ORDER BY seq");
Check(events.Select(r=>r[0] switch{
    "Запуск"=>r[2],"Сохранено"=>r[1]+"\t"+r[2],"Перенумерация" or "Ошибка"=>r[0]+"\t"+r[2],_=>string.Join('\t',r)
}).SequenceEqual(links),"events");
Check(events.Where(r=>r[0]=="Сохранено").Select(r=>r[1]).ToHashSet().SetEquals(jpg),"coverage");
Console.WriteLine($"OK integrity, {files.Length} checkpoints, {links.Length} events, {changes.Count} renames, {actual.Count} files, "+db.Scalar("SELECT COUNT(*) FROM sources")+" cached keys");

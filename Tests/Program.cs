using System.Net;
if(BrowserLaunch.Preferred([false,false,false,false,true],0)!=(int)Browser.FirefoxLocal ||
   BrowserLaunch.Preferred([false,false,false,true],0)!=(int)Browser.Opera ||
   BrowserLaunch.Preferred([false,true,true],2)!=2 ||
   BrowserLaunch.Preferred([false,true,true],0)!=1 ||
   BrowserLaunch.Preferred([false,false,false],1)!=-1)
    throw new Exception("Browser selection");
foreach(var link in new[]{"https://ru.pinterest.com/ ","www.pinterest.com","https://pinterest.com/?ref=test"})
    if(!Downloader.Home(Downloader.Parse(link))) throw new Exception(link);
foreach(var link in new[]{"https://ru.pinterest.com/login/","https://pinterest.com.example.org/","https://ru.pinterest.com/search/pins/"})
{
    if(Downloader.Home(new Uri(link))) throw new Exception(link);
    try { Downloader.Parse(link); throw new Exception(link); } catch(ArgumentException) {}
}
foreach(var link in new[]{"https://ru.pinterest.com/pin/123/","https://ru.pinterest.com/search/pins/?q=test","https://pin.it/abc"})
    if(Downloader.Home(Downloader.Parse(link))) throw new Exception(link);
foreach(var host in new[]{"pinterest.be","www.pinterest.co.za","ar.pinterest.com.ar"})
    foreach(var path in new[]{"/","/pin/123/","/search/pins/?q=red%20fox&x=1"})
        if(Downloader.Parse(host+path).AbsoluteUri!="https://www.pinterest.com"+path) throw new Exception(host+path);
foreach(var host in new[]{"ru.pinterest.com","www.pinterest.co.uk","pinterest.com.br"})
    if(Downloader.Parse(host).Host!=host) throw new Exception(host);
foreach(var bad in new[]{"pinterest.fake","pinterest.com.example.org","notpinterest.be","https://user@pinterest.be/","pinterest.be/login/"})
    try { Downloader.Parse(bad); throw new Exception(bad); } catch(ArgumentException) {}
Console.WriteLine("Home feed and regional links OK");
foreach(string value in new[]{"0,5","0.5"})
{
    if(!Downloader.TryDelay(value,out var seconds) || DateTimeOffset.UnixEpoch.AddSeconds(seconds).ToUnixTimeMilliseconds()!=500) throw new Exception(value);
}
foreach(string value in new[]{"-1","3600.1","0,5.1",""})
    if(Downloader.TryDelay(value,out _)) throw new Exception(value);
Console.WriteLine("Delay OK");
var languageFile=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".txt");
try {
    Ui.Load(languageFile);
    if(Ui.English || Ui.T("Скачать")!="Скачать") throw new Exception("Default language");
    Ui.Select(true,languageFile);
    Ui.Load(languageFile);
    if(Ui.T("Скачать")!="Download" || Ui.Outcome("Достигнут лимит • исходник не сохранён")!="Limit reached • original not saved")
        throw new Exception("English translation");
    Ui.Select(false,languageFile);
    Ui.Load(languageFile);
    if(Ui.English || File.ReadAllText(languageFile)!="ru") throw new Exception("Russian preference");
    Console.WriteLine("RU/EN OK");
} finally {File.Delete(languageFile);}
var dir=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"PinShelf-test-"+Guid.NewGuid())).FullName;
File.WriteAllBytes(Path.Combine(dir,"0040 (1).jpg"),Mock.data);
var job=new Downloader{Paused=true,Delay=0};
Uri u=new("https://i.pinimg.com/originals/aa/test.jpg");
var run=job.Run(u,dir,0,Console.WriteLine,default);
await Task.Delay(350);
if(Mock.n!=0) throw new Exception();
job.Paused=false;
Console.WriteLine(await run);
if(Mock.n!=2 || job.Saved!=0 || Directory.GetFiles(dir,"*.jpg").Length!=1) throw new Exception();
var again=new Downloader{Resume=job.JobId};
await again.Run(u,dir,0,Console.WriteLine,default);
if(Mock.n!=2) throw new Exception();
if(job.Received!=Mock.data.Length || again.Received!=0 ||
   !job.TransferSummary(TimeSpan.FromHours(25)).EndsWith("25:00:00") ||
   !job.TransferSummary(TimeSpan.FromSeconds(2)).Contains(Ui.English?"8 B/s":"8 Б/с"))
    throw new Exception("Transfer statistics");
Directory.CreateDirectory(Path.Combine(dir,"sub"));
File.WriteAllBytes(Path.Combine(dir,"sub","0038.jpg"),Mock.data);
var different=Mock.data.ToArray();different[^1]^=1;
File.WriteAllBytes(Path.Combine(dir,"sub","0039.jpg"),different);
string summary=await Duplicates.Scan(dir,(k,d,p)=>Console.WriteLine(k+" "+d),Console.WriteLine,default);
Console.WriteLine(summary);
if(!summary.Contains("Групп 1  •  Копий 1") || Directory.GetFiles(dir,"*.jpg",SearchOption.AllDirectories).Length!=3)throw new Exception();

var original=Path.Combine(dir,"0040 (1).jpg");
var twin=Path.Combine(dir,"sub","0038.jpg");
var changed=Path.Combine(dir,"sub","0039.jpg");
var hash=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Mock.data));
var calls=new List<string>();
if(!CopyCheck.Recycle(original,twin,hash,calls.Add) ||
    CopyCheck.Recycle(original,changed,hash,calls.Add) ||
    CopyCheck.Recycle(changed,twin,hash,calls.Add) ||
    CopyCheck.Recycle(original,original,hash,calls.Add) ||
    calls.Count!=1 || calls[0]!=twin) throw new Exception();
Console.WriteLine("Cleanup OK");
var batch=Directory.CreateDirectory(Path.Combine(dir,"batch")).FullName;
string F(string name)=>Path.Combine(batch,name);
File.WriteAllText(F("0002.jpg"),"second");
File.WriteAllText(F("0003.jpg"),"third");
File.WriteAllText(F("10.png"),"tenth");
File.WriteAllText(F("notes.txt"),"keep");
using var catalog=new Catalog(batch);
await new Checksums(batch,catalog).Load(default);
var cache=new Checksums(batch,catalog);
await cache.Load(default);
if(cache.Reused!=3)throw new Exception("Cache");
File.AppendAllText(F("10.png"),"!");
cache=new Checksums(batch,catalog);
await cache.Load(default);
if(cache.Reused!=2)throw new Exception("Refresh");
string Inventory()=>string.Join(";",catalog.Query("SELECT name,hash,bytes,ticks FROM files ORDER BY name").Select(r=>string.Join("|",r)));
var snapshot=Inventory();
try {await new Checksums(batch,catalog).Load(new CancellationToken(true),true);throw new Exception("Cancel");}
catch(OperationCanceledException){}
if(snapshot!=Inventory())throw new Exception("Interrupted");
var full=new Checksums(batch,catalog);
await full.Load(default,true);
if(full.Reused!=0 || full.Count!=3)throw new Exception("Rescan");
var oldLog="https://www.pinterest.com/pin/123/\n0002.jpg\thttps://i.pinimg.com/0002.jpg\n0003.jpg\thttps://i.pinimg.com/b.jpg\nКопия пропущена\t10.png\thttps://i.pinimg.com/c.png\nПропущено\t0003.jpg\thttps://i.pinimg.com/d.jpg\nОшибка\thttps://i.pinimg.com/e.jpg\n";
File.WriteAllText(F("links.txt"),oldLog);
if(FolderPreference.OpenTarget(batch,null)!=batch || FolderPreference.OpenTarget(batch,F("missing"))!=batch || FolderPreference.OpenTarget(batch,dir)!=dir) throw new Exception("Open folder");
var oldJob=F("PinShelf-20261212-120000-000.json");
new Checkpoint{Url=u.AbsoluteUri,Count=2,Next=3}.Write(oldJob);
var plan=Ordering.Plan(batch);
Directory.CreateDirectory(F("0001.jpg"));
try {await Ordering.Apply(batch,plan,default,Console.WriteLine);throw new Exception("Conflict");}
catch(IOException){}
if(File.ReadAllText(F("0002.jpg"))!="second" || !File.Exists(F("10.png")))throw new Exception("Rollback");
if(File.ReadAllText(F("links.txt"))!=oldLog) throw new Exception("Link rollback");
Directory.Move(F("0001.jpg"),F("sub"));
Console.WriteLine(await Ordering.Apply(batch,plan,default,Console.WriteLine));
if(File.ReadAllText(F("0001.jpg"))!="second" || File.ReadAllText(F("0002.jpg"))!="third" || File.ReadAllText(F("0003.png"))!="tenth!" || File.ReadAllText(F("notes.txt"))!="keep") throw new Exception("Order");
cache=new Checksums(batch,catalog);
await cache.Load(default);
if(cache.Reused!=3)throw new Exception("New table");
using(var db=new Catalog(batch)){
    if(db.Scalar("PRAGMA integrity_check")!="ok" || db.Scalar("SELECT count(*) FROM renames")!="3" || db.Scalar("SELECT name FROM events WHERE url='https://i.pinimg.com/0002.jpg'")!="0001.jpg" ||
        db.Scalar("SELECT name FROM events WHERE url='https://i.pinimg.com/b.jpg'")!="0002.jpg" ||
        db.Scalar("SELECT name FROM events WHERE url='https://i.pinimg.com/c.png'")!="0003.png" ||
        !db.Load(Path.GetFileName(oldJob)).Renumbered) throw new Exception("Database ordering");
    db.Import(batch);
    if(db.Scalar("SELECT count(*) FROM jobs")!="1")throw new Exception("Duplicate import");
    db.Remove(Path.GetFileName(oldJob));
    db.Import(batch);
    if(db.Scalar("SELECT count(*) FROM jobs")!="0")throw new Exception("Delete");
}
var repeat=new Downloader{Delay=0};
await repeat.Run(u,dir,0,Console.WriteLine,default);
if(Mock.n!=2 || File.Exists(Path.Combine(dir,"links.txt")) || Directory.GetFiles(dir,"*.json").Length!=0) throw new Exception("URL cache");
Console.WriteLine("SQLite OK");
var pref=Path.Combine(dir,"settings","folder.txt");
FolderPreference.Write(pref,batch);
if(FolderPreference.Read(pref)!=batch || FolderPreference.StartAt(batch)!=batch || FolderPreference.StartAt(Path.Combine(batch,"missing"))!=batch || new Downloader().Delay!=0.5) throw new Exception("Defaults");
Console.WriteLine("Folder and defaults OK");
var settings=Path.Combine(dir,"settings.json");
File.WriteAllText(settings,System.Text.Json.JsonSerializer.Serialize(new{Folder=batch,Url=u.AbsoluteUri,Timestamp=true,Delay="0.75"}));
var initial=Preferences.Load(batch,settings);
if(initial!=new Preferences(u.AbsoluteUri,true,"0.75") || Preferences.Load(dir,settings)!=new Preferences()) throw new Exception("Migration");
var changedPrefs=new Preferences("https://example.org/a'b",false,"0,25",(int)Browser.Opera,1,123);
if(new Preferences().Url!="https://pinterest.com/")throw new Exception("Default home URL");
new Preferences("  ",true).Save(dir);
if(Preferences.Load(dir,settings)!=new Preferences("https://pinterest.com/",true))throw new Exception("Blank saved URL");
changedPrefs.Save(batch);
new Preferences("second",true,"1",1,2,99).Save(dir);
if(Preferences.Load(batch,settings)!=changedPrefs || Preferences.Load(dir,settings)!=new Preferences("second",true,"1",1,2,99)) throw new Exception("Folder isolation");
var emptyFolder=Directory.CreateDirectory(Path.Combine(dir,"пустая")).FullName;
if(Preferences.Load(emptyFolder,settings)!=new Preferences() || Directory.EnumerateFiles(emptyFolder).Any()) throw new Exception("Empty folder");
File.Copy(Path.Combine(batch,"pinshelf.db"),Path.Combine(emptyFolder,"pinshelf.db"));
if(Preferences.Load(emptyFolder,settings)!=changedPrefs) throw new Exception("Moved folder");Console.WriteLine("Preferences OK");
if(File.Exists(F("checksums.txt")) || File.Exists(Path.Combine(dir,"checksums.txt")))throw new Exception("Unwanted export");
if(catalog.Scalar("SELECT COUNT(*) FROM files")!="3" || catalog.Scalar("SELECT COUNT(*) FROM files WHERE name='10.png'")!="0") throw new Exception("Stale records");
var export=F("manual.txt");
catalog.Export(export);
if(File.ReadAllLines(export).Length!=4 || File.ReadLines(export).First()!=Checksums.Header)throw new Exception("Export");
File.WriteAllText(F("checksums.txt"),"independent user file");
File.Move(F("0003.png"),F("пример '3'.png"));
await new Checksums(batch,catalog).Load(default,true);
if(File.ReadAllText(F("checksums.txt"))!="independent user file" || catalog.Scalar("SELECT COUNT(*) FROM files WHERE name='0003.png'")!="0") throw new Exception("Legacy");
var target=Path.Combine(dir,"successful");
await new Downloader{Delay=0}.Run(u,target,0,Console.WriteLine,default);
using(var db2=new Catalog(target)){
    if(db2.Scalar("SELECT COUNT(*) FROM files")!="1" || File.Exists(Path.Combine(target,"checksums.txt"))) throw new Exception("SQLite download");
}
Console.WriteLine("Only SQLite, explicit export OK");
foreach(bool withPrefs in new[]{true,false}){
    var root=Directory.CreateDirectory(Path.Combine(dir,"upgrade-"+withPrefs)).FullName;
    using(var before=new Catalog(root)){
        before.Event("1","test","","");
        before.Remember("aa/a.jpg","one");
        before.Remember("bb/b.jpg","two");
        before.Event("1","Сохранено","","https://i.pinimg.com/736x/aa/a.jpg?test=1");
    }
    var sourcesView=TableSnapshot.Read(root,"sources");
    if(TableSnapshot.Filter(sourcesView,"https://i.pinimg.com/736x/aa/a.jpg?test=1").Count!=1 ||
       TableSnapshot.Filter(sourcesView,"https://i.pinimg.com/originals/bb/b.jpg").Count!=1)
        throw new Exception("Source URLs");
    using(var before=new Catalog(root)){
        before.Query("DELETE FROM events WHERE kind='Сохранено'");
        if(withPrefs) before.WritePreferences(System.Text.Json.JsonSerializer.Serialize(changedPrefs));
        else before.Query("DROP TABLE preferences");
        before.Query("PRAGMA user_version=1");
    }
    using(var viewer=Catalog.Inspect(root)){
        if(viewer.Scalar("PRAGMA user_version")!="1" || Directory.GetFiles(root,"*.bak").Length!=0)
            throw new Exception("Viewer migrated database");
        try {viewer.Query("DELETE FROM events");throw new Exception("Viewer writable");} catch(IOException){}
    }
    var eventsTable=TableSnapshot.Read(root,"events");
    var filtered=TableSnapshot.Filter(eventsTable,"TEST");
    if(filtered.Count!=1 || eventsTable.Columns["seq"]!.DataType!=typeof(long))throw new Exception("Viewer filter");
    filtered.Sort="seq DESC";
    var csv=Path.Combine(root,"events.csv");
    TableSnapshot.Export(filtered,csv);
    if(!File.ReadAllText(csv).Contains("\"test\"") || !TableSnapshot.Pretty("{\"key\":1}").Contains('\n'))
        throw new Exception("Viewer export");
    Console.WriteLine("Read-only viewer OK");
    var existingCopy=Path.Combine(root,"pinshelf.db.v1.bak");
    if(withPrefs) File.WriteAllText(existingCopy,"prior");
    if(Preferences.Load(root,settings)!=(withPrefs?changedPrefs:new Preferences())) throw new Exception("Upgrade preferences");
    using var after=new Catalog(root);
    if(after.Scalar("PRAGMA user_version")!="2" || after.Scalar("SELECT count(*) FROM events")!="1") throw new Exception("Upgrade");
    if(withPrefs && File.ReadAllText(existingCopy)!="prior") throw new Exception("Backup overwritten");
    var backup=Directory.GetFiles(root,"*.bak").Single(path=>!withPrefs || path!=existingCopy);
    after.Query($"ATTACH DATABASE '{backup.Replace("'","''")}' AS snapshot");
    if(after.Scalar("PRAGMA snapshot.user_version")!="1" || after.Scalar("SELECT count(*) FROM snapshot.events")!="1") throw new Exception("Backup");
    after.Query("DETACH DATABASE snapshot");
}
var broken=Directory.CreateDirectory(Path.Combine(dir,"broken")).FullName;
using(var db=new Catalog(broken)){
    db.Query("DROP TABLE preferences; CREATE TABLE preferences(wrong TEXT); PRAGMA user_version=1");
    try {using var bad=new Catalog(broken);throw new Exception("No rollback");} catch(IOException){}
    if(db.Scalar("PRAGMA user_version")!="1") throw new Exception("Rollback");
    db.Query("PRAGMA user_version=99");
    try {Preferences.Load(broken,settings);throw new Exception("Future schema");} catch(IOException){}
    if(db.Scalar("PRAGMA user_version")!="99" || Directory.GetFiles(broken,"*.bak").Length!=1) throw new Exception("Future modified");
}
Console.WriteLine("Migration and backup OK");
var cleanupRoot=Directory.CreateDirectory(Path.Combine(dir,"legacy")).FullName;
using(var db=new Catalog(cleanupRoot)){
    string LegacyPath(string name)=>Path.Combine(cleanupRoot,name);
    File.WriteAllText(LegacyPath("links.txt"),oldLog);
    File.WriteAllText(LegacyPath("PinShelf-test.pending.tsv"),"pending");
    File.WriteAllText(LegacyPath("user.txt"),"user");
    File.WriteAllText(LegacyPath("checksums.txt"),"user");
    db.Import(cleanupRoot);
    if(db.RedundantFiles(cleanupRoot).Single()!="links.txt") throw new Exception("Cleanup whitelist");
    File.AppendAllText(LegacyPath("links.txt"),"changed");
    if(db.RedundantFiles(cleanupRoot).Length!=0) throw new Exception("Changed log");
    db.FileRow("example.jpg",new string('a',64),1,2);
    File.WriteAllText(LegacyPath("checksums.txt"),Checksums.Header+"\n");
    db.Export(LegacyPath("checksums.txt"));
    if(db.RedundantFiles(cleanupRoot).Single()!="checksums.txt") throw new Exception("Known index");
    File.AppendAllText(LegacyPath("checksums.txt"),"changed");
    if(db.RedundantFiles(cleanupRoot).Length!=0) throw new Exception("Changed index");
}
Console.WriteLine("Legacy cleanup OK");
class Mock:HttpMessageHandler {
 public static int n;
 public static byte[] data=new byte[]{255,216,255,1,2,3,4,5,6,7,8,9,10,11,12,13};
 protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
 var r=new HttpResponseMessage(++n==1?HttpStatusCode.TooManyRequests:HttpStatusCode.OK);
 r.Headers.RetryAfter=new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(2));
 r.Content=new ByteArrayContent(data);
 return Task.FromResult(r);
 }
}
















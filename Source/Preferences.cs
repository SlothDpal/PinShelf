using System.Text.Json;

sealed record Preferences(string Url=Preferences.HomeUrl,bool Timestamp=false,string Delay="0,5",int Browser=0,int Conflict=0,int Limit=0)
{
    public const string HomeUrl="https://pinterest.com/";
    static string LinkOrHome(string url)=>string.IsNullOrWhiteSpace(url)?HomeUrl:url;
    public static string Pointer=>Path.Combine(Path.GetDirectoryName(FolderPreference.FileName)!,"last-folder.txt");
    public static string Legacy=>Path.Combine(Path.GetDirectoryName(Pointer)!,"settings.json");
    record OldSettings(string Folder,string Url,bool Timestamp,string Delay);

    static OldSettings? ReadLegacy(string path)
    {
        try {
            var p=JsonSerializer.Deserialize<OldSettings>(File.ReadAllText(path));
            if(p is { Url:not null,Folder:not null,Delay:not null } && Path.IsPathFullyQualified(p.Folder) && Downloader.TryDelay(p.Delay,out _)) return p;
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException or JsonException){}
        return null;
    }

    public static string StartupFolder()=>File.Exists(Pointer)?FolderPreference.Read(Pointer):
        ReadLegacy(Legacy)?.Folder??FolderPreference.Read(FolderPreference.FileName);

    public static bool SameFolder(string a,string b)=>string.Equals(
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),StringComparison.OrdinalIgnoreCase);

    public static Preferences Load(string root,string legacy)
    {
        if(File.Exists(Path.Combine(root,"pinshelf.db"))){
            using var db=new Catalog(root,readOnly:true);
            if(db.Scalar("SELECT count(*) FROM sqlite_master WHERE type='table' AND name='preferences'")=="1"
                && db.Query("SELECT body FROM preferences WHERE id=1").FirstOrDefault() is {} row){
                var p=JsonSerializer.Deserialize<Preferences>(row[0]);
                if(p is { Url:not null,Delay:not null,Browser:>=0 and <=(int)global::Browser.FirefoxLocal,Conflict:>=0 and <=2,Limit:>=0 and <=1000000 }
                    && Downloader.TryDelay(p.Delay,out _)) return p with {Url=LinkOrHome(p.Url)};
                throw new InvalidDataException(Ui.T("Некорректные настройки папки."));
            }
        }
        if(ReadLegacy(legacy) is {} old && SameFolder(root,old.Folder))
            return new(LinkOrHome(old.Url),old.Timestamp,old.Delay);
        return new();
    }

    public void Save(string root)
    {
        using var db=new Catalog(root);
        db.WritePreferences(JsonSerializer.Serialize(this));
    }
}

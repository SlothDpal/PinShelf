using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;

sealed partial class Catalog : IDisposable
{
    const string Lib="winsqlite3.dll";
    [DllImport(Lib)] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)] string file,out IntPtr db);
    [DllImport(Lib)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib)] static extern IntPtr sqlite3_errmsg(IntPtr db);
    delegate int Callback(IntPtr arg,int count,IntPtr values,IntPtr columns);
    [DllImport(Lib)] static extern int sqlite3_exec(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,Callback? cb,IntPtr arg,IntPtr error);
    IntPtr db;
    public void Dispose(){if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
    static string Q(string value)
    {
        if(value.Contains('\0')) throw new InvalidDataException(Ui.T("Недопустимый символ в данных."));
        return "'"+value.Replace("'","''")+"'";
    }
    public List<string[]> Query(string sql)
    {
        var rows=new List<string[]>();
        int rc=sqlite3_exec(db,sql,(_,n,values,_)=>{
            string[] row=new string[n];
            for(int i=0;i<n;i++) row[i]=Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(values,i*IntPtr.Size))??"";
            rows.Add(row);
            return 0;
        },IntPtr.Zero,IntPtr.Zero);
        if(rc!=0) throw new IOException("SQLite: "+Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
        return rows;
    }
    public string Scalar(string sql)=>Query(sql).FirstOrDefault()?[0]??"";
    public void Transaction(Action work)
    {
        Query("BEGIN IMMEDIATE");
        try {work(); Query("COMMIT");}
        catch {Query("ROLLBACK");throw;}
    }
    public void WritePreferences(string body)
    {

        Query($"INSERT OR REPLACE INTO preferences VALUES(1,{Q(body)})");
    }
    [DllImport(Lib)] static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string file,out IntPtr db,int flags,IntPtr vfs);
    public static Catalog Inspect(string root)=>new(root,true,false);
    public Catalog(string root,bool readOnly=false):this(root,readOnly,true){}
    Catalog(string root,bool readOnly,bool migrate)
    {
        string file=Path.Combine(root,"pinshelf.db");
        if(File.Exists(file) && File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) throw new IOException(Ui.T("Ссылка вместо базы."));
        try {
            if((readOnly?sqlite3_open_v2(file,out db,1,IntPtr.Zero):sqlite3_open16(file,out db))!=0) throw new IOException(Ui.T("Не удалось открыть ")+file);
            Query("PRAGMA busy_timeout=5000; PRAGMA trusted_schema=OFF; PRAGMA synchronous=FULL;");
            var version=Scalar("PRAGMA user_version");
            if(!readOnly && version=="0" && Scalar("SELECT count(*) FROM sqlite_master")=="0")
                Query("""
                BEGIN IMMEDIATE;
                CREATE TABLE jobs(id TEXT PRIMARY KEY,url TEXT NOT NULL,started TEXT,status TEXT,state TEXT NOT NULL);
                CREATE TABLE events(seq INTEGER PRIMARY KEY,job TEXT,kind TEXT,name TEXT,url TEXT,created TEXT DEFAULT CURRENT_TIMESTAMP);
                CREATE INDEX event_names ON events(name);
                CREATE TABLE renames(batch TEXT,old TEXT,new TEXT,temp TEXT,PRIMARY KEY(batch,old));
                CREATE TABLE sources(key TEXT PRIMARY KEY,hash TEXT NOT NULL);
                CREATE TABLE files(name TEXT PRIMARY KEY,hash TEXT,bytes INTEGER,ticks INTEGER);
                CREATE TABLE imports(name TEXT PRIMARY KEY,body TEXT NOT NULL);
                PRAGMA application_id=1347635270;
                CREATE TABLE preferences(id INTEGER PRIMARY KEY CHECK(id=1),body TEXT NOT NULL);
                PRAGMA user_version=2;
                COMMIT;
                """);
            if(Scalar("PRAGMA application_id")!="1347635270") throw new IOException(Ui.T("Неизвестный формат pinshelf.db."));
            int schema=int.Parse(Scalar("PRAGMA user_version"));
            if(schema>CurrentVersion) throw new IOException((Ui.English ? $"Database version {schema} requires a newer version of PinShelf. Please update the app." : $"База версии {schema} создана более новой версией PinShelf. Обновите программу."));
            if(schema<1) throw new IOException(Ui.T("Неизвестная версия pinshelf.db."));
            if(migrate && schema<CurrentVersion){
                if(readOnly){
                    Dispose();
                    using(var upgrade=new Catalog(root)){}
                    if(sqlite3_open_v2(file,out db,1,IntPtr.Zero)!=0) throw new IOException(Ui.T("Не удалось открыть ")+file);
                    Query("PRAGMA busy_timeout=5000; PRAGMA trusted_schema=OFF;");
                } else Upgrade(file);
            }
            if(!readOnly) Query("CREATE INDEX IF NOT EXISTS files_hash ON files(hash)");
        } catch {Dispose();throw;}
    }
    public void Save(string id,Checkpoint cp,string status="В работе",string? started=null)
    {
        string body=JsonSerializer.Serialize(cp);
        Query($"INSERT INTO jobs VALUES({Q(id)},{Q(cp.Url)},{Q(started??DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))},{Q(status)},{Q(body)}) ON CONFLICT(id) DO UPDATE SET state=excluded.state,status=excluded.status");
    }
    public Checkpoint Load(string id)=>JsonSerializer.Deserialize<Checkpoint>(Scalar($"SELECT state FROM jobs WHERE id={Q(id)}"))??throw new InvalidDataException();
    public void Remove(string id)=>Query($"DELETE FROM jobs WHERE id={Q(id)}");
    public void Event(string job,string kind,string name,string url)=>
        Query($"INSERT INTO events(job,kind,name,url) VALUES({Q(job)},{Q(kind)},{Q(name)},{Q(url)})");
    public string Known(string key)=>Scalar($"SELECT hash FROM sources WHERE key={Q(key)}");
    public void Remember(string key,string hash)=>Query($"INSERT OR REPLACE INTO sources VALUES({Q(key)},{Q(hash)})");
    public void FileRow(string name,string hash,long size,long ticks)=>
        Query($"INSERT OR REPLACE INTO files VALUES({Q(name)},{Q(hash)},{size},{ticks})");
    public void Rename(string batch,Ordering.Row[] changes,Action updateIndex)
    {
        Transaction(()=>{
            for(int i=0;i<changes.Length;i++) Map(batch,changes[i].Old,changes[i].New,$".pinshelf-{batch}-{i}.tmp");
            Query($"UPDATE events SET name=(SELECT new FROM renames WHERE batch={Q(batch)} AND old=events.name) WHERE name IN (SELECT old FROM renames WHERE batch={Q(batch)})");
            foreach(var r in Query("SELECT id,state FROM jobs")){
                var cp=JsonSerializer.Deserialize<Checkpoint>(r[1])!;
                cp.Renumbered=true;
                Query($"UPDATE jobs SET state={Q(JsonSerializer.Serialize(cp))} WHERE id={Q(r[0])}");
            }
            updateIndex();
            Event("","Перенумерация","",batch);
        });
    }
    void Map(string batch,string old,string name,string temp)=>Query($"INSERT INTO renames VALUES({Q(batch)},{Q(old)},{Q(name)},{Q(temp)})");
}




using System.Runtime.InteropServices;

sealed partial class Catalog
{
    const int CurrentVersion=2;
    [DllImport(Lib)] static extern IntPtr sqlite3_backup_init(IntPtr dest,string destName,IntPtr source,string sourceName);
    [DllImport(Lib)] static extern int sqlite3_backup_step(IntPtr backup,int pages);
    [DllImport(Lib)] static extern int sqlite3_backup_finish(IntPtr backup);

    // A separate reader copies the committed snapshot while BEGIN IMMEDIATE blocks writers.
    static void Backup(string file,int version)
    {
        string path=file+$".v{version}.bak";
        for(int i=1;File.Exists(path) || File.Exists(path+".tmp");i++) path=file+$".v{version}-{i}.bak";
        string pending=path+".tmp";
        using(File.Open(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
        try {CopySnapshot(file,pending,version); File.Move(pending,path);}
        finally {File.Delete(pending);}
    }

    static void CopySnapshot(string file,string path,int version)
    {
        using var source=new Catalog();
        using var copy=new Catalog();
        if(sqlite3_open_v2(file,out source.db,1,IntPtr.Zero)!=0 || sqlite3_open16(path,out copy.db)!=0)
            throw new IOException(Ui.T("Не удалось создать резервную копию ")+path);
        var handle=sqlite3_backup_init(copy.db,"main",source.db,"main");
        if(handle==IntPtr.Zero) throw new IOException(Ui.T("Не удалось начать резервное копирование."));
        int result=sqlite3_backup_step(handle,-1);
        int finish=sqlite3_backup_finish(handle);
        if(finish!=0 || result!=101)
            throw new IOException((Ui.English ? $"Backup error {result}/{finish}: {Marshal.PtrToStringUTF8(sqlite3_errmsg(copy.db))} {path}" : $"Ошибка копирования {result}/{finish}: {Marshal.PtrToStringUTF8(sqlite3_errmsg(copy.db))} {path}"));
        copy.Query("PRAGMA trusted_schema=OFF");
        copy.VerifyIntegrity();
        if(copy.Scalar("PRAGMA user_version")!=version.ToString()) throw new IOException(Ui.T("Неверная версия резервной копии."));
    }

    Catalog(){}
    void VerifyIntegrity()
    {
        if(Scalar("PRAGMA integrity_check")!="ok") throw new IOException(Ui.T("Нарушена целостность базы PinShelf."));
    }

    void Upgrade(string file)
    {
        Transaction(()=>{
            int version=int.Parse(Scalar("PRAGMA user_version"));
            if(version==CurrentVersion) return;
            if(version<1 || version>CurrentVersion) throw new IOException(Ui.T("Неизвестная версия базы."));
            Backup(file,version);
            while(version<CurrentVersion){
                switch(version){
                    case 1:
                        Query("CREATE TABLE IF NOT EXISTS preferences(id INTEGER PRIMARY KEY CHECK(id=1),body TEXT NOT NULL)");
                        Query("SELECT id,body FROM preferences LIMIT 0");
                        break;
                    default: throw new IOException(Ui.T("Нет миграции для версии ")+version);
                }
                Query($"PRAGMA user_version={++version}");
            }
            VerifyIntegrity();
        });
    }
}




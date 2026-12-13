static class Storage
{
    public static string Destination(string folder,bool timestamp) =>
        timestamp ? Path.Combine(folder,DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff")) : folder;

    public static StreamWriter Log(string dir)
    {
        var log=new StreamWriter(Path.Combine(dir,"links.txt"),true,System.Text.Encoding.UTF8){AutoFlush=true};
        if(log.BaseStream.Length>3) log.WriteLine();
        return log;
    }

    static bool Same(string path,byte[] data)
    {
        using var input=File.OpenRead(path);
        if(input.Length!=data.Length) return false;
        Span<byte> buffer=stackalloc byte[8192];
        for(int pos=0;pos<data.Length;)
        {
            int n=input.Read(buffer);
            if(n==0 || !buffer[..n].SequenceEqual(data.AsSpan(pos,n))) return false;
            pos+=n;
        }
        return true;
    }

    public static (string Name,bool Written) Save(string dir,string stem,string ext,byte[] data,Conflict mode)
    {
        string original=stem+"."+ext;
        string path=Path.Combine(dir,original);
        string temporary=Path.Combine(dir,".pinshelf-"+Guid.NewGuid()+".tmp");
        try
        {
            if(mode==Conflict.Skip && File.Exists(path)) return (original,false);
            File.WriteAllBytes(temporary,data);
            if(mode==Conflict.Overwrite)
            {
                File.Move(temporary,path,true);
                return (original,true);
            }
            if(mode==Conflict.Compare && File.Exists(path))
            {
                if(Same(path,data)) return (original,false);
                foreach(string other in Directory.EnumerateFiles(dir,stem+" (*)."+ext))
                {
                    string name=Path.GetFileName(other);
                    if(int.TryParse(Path.GetFileNameWithoutExtension(name)[(stem.Length+2)..^1],out int number)
                        && number>0 && Same(other,data)) return (name,false);
                }
            }
            for(int i=0;;i++)
            {
                string name=i==0 ? original : $"{stem} ({i}).{ext}";
                string candidate=Path.Combine(dir,name);
                try { File.Move(temporary,candidate); return (name,true); }
                catch(IOException) when(File.Exists(candidate))
                {
                    if(mode==Conflict.Skip || Same(candidate,data)) return (name,false);
                }
            }
        }
        finally { File.Delete(temporary); }
    }
}
enum Conflict { Compare, Skip, Overwrite }

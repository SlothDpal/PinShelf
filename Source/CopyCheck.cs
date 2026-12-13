using System.Security.Cryptography;

static class CopyCheck
{
    public static bool Matches(FileStream file,string hash) =>
        Convert.ToHexString(SHA256.HashData(file))==hash;

    public static bool Recycle(string keeper,string candidate,string hash,Action<string> move)
    {
        if(string.Equals(keeper,candidate,StringComparison.OrdinalIgnoreCase)) return false;
        foreach(var path in new[]{keeper,candidate})
        {
            for(string? p=path;p!=null;p=Path.GetDirectoryName(p))
                if(File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint)) return false;
        }
        using var original=File.OpenRead(keeper);
        if(!Matches(original,hash)) return false;
        using(var copy=File.OpenRead(candidate))
            if(!Matches(copy,hash)) return false;
        var dir=Path.GetDirectoryName(candidate)!;
        using var guard=Checksums.Lock(dir);
        using var db=File.Exists(Path.Combine(dir,"pinshelf.db"))?new Catalog(dir):null;
        move(candidate);
        if(!File.Exists(candidate))db?.ForgetFile(Path.GetFileName(candidate));
        return true;
    }
}


static class FolderPreference
{
    public static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PinShelf","folder.txt");

    public static string Read(string file)
    {
        try {
            var value=File.ReadAllText(file).Trim();
            if(Path.IsPathFullyQualified(value)) return value;
        } catch(Exception e) when(e is IOException or UnauthorizedAccessException) { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"PinShelf");
    }

    public static void Write(string file,string value)
    {
        value=value.Trim();
        if(!Path.IsPathFullyQualified(value)) return;
        var full=Path.GetFullPath(value);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file,full);
    }

    public static string? OpenTarget(string selected,string? last)
    {
        if(Directory.Exists(last)) return last;
        var path=selected.Trim();
        return Path.IsPathFullyQualified(path) && Directory.Exists(path) ? path : null;
    }

    public static string StartAt(string value)
    {
        string? path=value.Trim();
        while(Path.IsPathFullyQualified(path))
        {
            if(Directory.Exists(path)) return path;
            path=Path.GetDirectoryName(path);
            if(string.IsNullOrEmpty(path)) break;
        }
        return Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
    }
}


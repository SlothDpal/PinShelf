using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

// Called under Checksums.Lock, before a new checkpoint is created.
static class RenameHistory
{
    static void Replace(string path,byte[] content)
    {
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            File.WriteAllBytes(temp,content);
            File.Move(temp,path,true);
        } finally { File.Delete(temp); }
    }

    public static void Mark(string root,Dictionary<string,byte[]> originals)
    {
        foreach(string path in Directory.EnumerateFiles(root,"PinShelf-*.json"))
        {
            if(!Regex.IsMatch(Path.GetFileName(path),@"^PinShelf-\d{8}-\d{6}-\d{3}\.json$",RegexOptions.IgnoreCase)) continue;
            if(File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint)) continue;
            var bytes=File.ReadAllBytes(path);
            JsonObject? json;
            try { json=JsonNode.Parse(File.ReadAllText(path)) as JsonObject; }
            catch(JsonException ex){throw new IOException(Ui.T("Повреждён файл прогресса ")+path,ex);}
            if(json==null || !json.ContainsKey("Url") || !json.ContainsKey("Done") || !json.ContainsKey("Next")) continue;
            if(json[nameof(Checkpoint.Renumbered)]?.GetValue<bool>()==true) continue;
            json[nameof(Checkpoint.Renumbered)]=true;
            originals.Add(path,bytes);
            Replace(path,JsonSerializer.SerializeToUtf8Bytes(json));
        }
    }

    public static void Restore(Dictionary<string,byte[]> originals)
    {
        foreach(var (path,bytes) in originals) Replace(path,bytes);
    }

    public static void Migrate(string root)
    {
        var marker=Path.Combine(root,".pinshelf-renamed");
        if(!File.Exists(marker) || File.GetAttributes(marker).HasFlag(FileAttributes.ReparsePoint)) return;
        if(!Guid.TryParseExact(File.ReadAllText(marker).Trim(),"N",out _)) return;
        Mark(root,new());
        File.Delete(marker);
    }
}

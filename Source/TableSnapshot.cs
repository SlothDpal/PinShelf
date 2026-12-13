using System.Data;
using System.Text;
using System.Text.Json;

static class TableSnapshot
{
    public static readonly string[] Names=["files","sources","jobs","events","renames","imports","preferences"];

    public static DataTable Read(string root,string name)
    {
        if(!Names.Contains(name)) throw new ArgumentException(nameof(name));
        using var db=Catalog.Inspect(root);
        var data=new DataTable(name);
        foreach(var col in db.Query($"PRAGMA table_info([{name}])"))
            data.Columns.Add(col[1],col[2]=="INTEGER"?typeof(long):typeof(string));
        if(data.Columns.Count==0) return data;
        data.BeginLoadData();
        foreach(var row in db.Query($"SELECT * FROM [{name}]"))
        {
            object[] values=row.Cast<object>().ToArray();
            foreach(DataColumn col in data.Columns)
                if(col.DataType==typeof(long) && row[col.Ordinal]=="") values[col.Ordinal]=DBNull.Value;
            data.Rows.Add(values);
        }
        data.EndLoadData();
        if(name=="sources") AddSourceUrls(db,data);
        return data;
    }

    static void AddSourceUrls(Catalog db,DataTable data)
    {
        var addresses=new Dictionary<string,string>(StringComparer.Ordinal);
        // A saved file records the actual response URL. Older duplicate events
        // may only contain the card URL. Ignore failed requests and cache hits.
        foreach(var entry in db.Query("""
            SELECT url FROM events WHERE kind IN ('Сохранено','Копия пропущена')
            ORDER BY (kind='Сохранено') DESC, seq DESC
            """))
        {
            if(Uri.TryCreate(entry[0],UriKind.Absolute,out var uri) &&
                uri.Scheme=="https" && uri.Host=="i.pinimg.com" && uri.UserInfo=="")
                addresses.TryAdd(Downloader.Key(uri),uri.AbsoluteUri);
        }
        data.Columns.Add("url").SetOrdinal(0);
        data.Columns.Add("url_origin");
        foreach(DataRow row in data.Rows)
        {
            var key=(string)row["key"];
            bool recorded=addresses.TryGetValue(key,out var address);
            row["url"]=address??"https://i.pinimg.com/originals/"+key;
            row["url_origin"]=recorded ? "events" : "originals";
        }
    }

    public static DataView Filter(DataTable data,string text)
    {
        if(text.Length==0)return new DataView(data);
        return data.AsEnumerable().Where(row=>row.ItemArray.Any(value=>
            value?.ToString()?.Contains(text,StringComparison.OrdinalIgnoreCase)==true)).AsDataView();
    }

    public static string Pretty(string value)
    {
        if(value.TrimStart() is not (['{',..] or ['[',..])) return value;
        try {
            using var json=JsonDocument.Parse(value);
            return JsonSerializer.Serialize(json.RootElement,new JsonSerializerOptions{
                WriteIndented=true,Encoder=System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping});
        } catch(JsonException){return value;}
    }

    public static void Export(DataView rows,string path)
    {
        static string Quote(string value)
        {
            if(value.TrimStart() is ['=' or '+' or '-' or '@',..])value="'"+value;
            return "\""+value.Replace("\"","\"\"")+"\"";
        }
        using var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write);
        using var writer=new StreamWriter(stream,new UTF8Encoding(true));
        writer.WriteLine(string.Join(",",rows.Table!.Columns.Cast<DataColumn>().Select(c=>Quote(c.ColumnName))));
        foreach(DataRowView row in rows)
            writer.WriteLine(string.Join(",",row.Row.ItemArray.Select(v=>Quote(v?.ToString()??""))));
    }
}

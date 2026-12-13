sealed partial class Catalog {
    public void Sync(string root)
    {
        var table=Path.Combine(root,"checksums.txt");
        if(!File.Exists(table))return;
        using var reader=File.OpenText(table);
        if(reader.ReadLine()!=Checksums.Header) throw new InvalidDataException("Неизвестный checksums.txt");
        Transaction(()=>{
            Query("DELETE FROM files");
            while(reader.ReadLine() is string line)
            {
                if(line=="") continue;
                var f=line.Split('\t');
                if(f.Length!=4 || f[0].Length!=64 || !f[0].All(Uri.IsHexDigit)) throw new InvalidDataException("Повреждён checksums.txt");
                FileRow(f[3],f[0],long.Parse(f[1]),long.Parse(f[2]));
            }
        });
    }
}

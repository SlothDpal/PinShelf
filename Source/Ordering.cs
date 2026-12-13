using System.Text.RegularExpressions;

static class Ordering
{
    public record Row(string Old,string New,long Size,long Ticks);
    public static void EnsureReady(string root)
    {
        if(Directory.EnumerateFiles(root,"PinShelf-*.pending.tsv").Any())
            throw new IOException(Ui.T("Обнаружена незавершённая перенумерация. Проверьте карту *.pending.tsv перед дальнейшими изменениями."));
    }

    public static Row[] Plan(string root)
    {
        EnsureReady(root);
        return Checksums.Images(root)
            .OrderBy(f=>Regex.Replace(f.Name,@"[0-9]+",m=>m.Value.TrimStart('0').PadLeft(30,'0')),StringComparer.OrdinalIgnoreCase)
            .ThenBy(f=>f.Name,StringComparer.Ordinal)
            .Select((f,i)=>new Row(f.Name,(i+1).ToString("D4")+f.Extension,f.Length,f.LastWriteTimeUtc.Ticks)).ToArray();
    }

    public static async Task<string> Apply(string root,Row[] plan,CancellationToken ct,Action<string> progress)
    {
        using var guard=Checksums.Lock(root);

        if(!Plan(root).SequenceEqual(plan)) throw new IOException(Ui.T("Состав папки изменился. Повторите проверку."));
        using var db=new Catalog(root);
        db.Import(root);
        var index=new Checksums(root,db);
        string P(string name)=>Path.Combine(root,name);
        var id=Guid.NewGuid().ToString("N");
        string Temp(int i)=>$".pinshelf-{id}-{i}.tmp";
        var changes=plan.Where(x=>x.Old!=x.New).ToArray();
        string map=P($"PinShelf-{id}.pending.tsv");
        int staged=0,finished=0;
        if(changes.Length>0)
        {
            File.WriteAllLines(map,new[]{"До\tПосле\tВременное имя"}.Concat(changes.Select((r,i)=>$"{r.Old}\t{r.New}\t{Temp(i)}")),System.Text.Encoding.UTF8);
            try
            {

                progress(Ui.T("Переименовываю файлы…"));
                for(;staged<changes.Length;staged++)
                {
                    ct.ThrowIfCancellationRequested();
                    File.Move(P(changes[staged].Old),P(Temp(staged)));
                }
                for(;finished<changes.Length;finished++)
                {
                    ct.ThrowIfCancellationRequested();
                    File.Move(P(Temp(finished)),P(changes[finished].New));
                }
                ct.ThrowIfCancellationRequested();
                progress(Ui.T("Пересчитываю SHA-256 и обновляю базу…"));
                await index.Load(ct,true,progress,id,changes);
            }
            catch
            {
                try
                {
                    for(int i=finished-1;i>=0;i--) File.Move(P(changes[i].New),P(Temp(i)));
                    for(int i=staged-1;i>=0;i--) File.Move(P(Temp(i)),P(changes[i].Old));
                    File.Delete(map);
                }
                catch(Exception e){throw new IOException(Ui.T("Не удалось вернуть все имена. Карта восстановления — ")+map,e);}
                throw;
            }

        }
        if(changes.Length>0) File.Delete(map);
        else await index.Load(ct,true,progress);
        return (Ui.English ? $"Renamed {changes.Length} • Checked {index.Count} • SQLite updated" : $"Переименовано {changes.Length} • Проверено {index.Count} • SQLite обновлена");
    }
}

using System.Text.Json;
using System.Net.Http.Headers;

sealed class Checkpoint
{
    public string Url {get;set;}="";
    public int Next {get;set;}=1;
    public int Count {get;set;}
    public bool Main {get;set;}
    public bool Renumbered {get;set;}
    public HashSet<string> Done {get;set;}=new();
    public HashSet<string> Hashes {get;set;}=new();
    public DateTimeOffset Until {get;set;}
    public static Checkpoint Load(string file) =>
        JsonSerializer.Deserialize<Checkpoint>(File.ReadAllText(file)) ?? throw new IOException(Ui.T("Повреждён файл прогресса."));
    public void Write(string file)
    {
        var temp=file+"."+Guid.NewGuid()+".tmp";
        File.WriteAllText(temp,JsonSerializer.Serialize(this));
        File.Move(temp,file,true);
    }
}

sealed partial class Downloader
{
    public volatile bool Paused;
    public double Delay=0.5;
    public static bool TryDelay(string text,out double seconds) =>
        double.TryParse(text.Trim().Replace(',','.'),System.Globalization.NumberStyles.AllowDecimalPoint,
            System.Globalization.CultureInfo.InvariantCulture,out seconds) && seconds is >=0 and <=3600;
    public string? Resume;
    public Action<string>? OnPause;
    Action<string> notify=null!;
    Checkpoint state=new();
    string path="";
    Catalog db=null!;
    public string JobId=>path;
    IBrowser? current;
    DateTimeOffset nextRequest;
    async Task Gate(CancellationToken ct,bool inspect=false)
    {
        while(true)
        {
            ct.ThrowIfCancellationRequested();
            if(Paused){await Task.Delay(150,ct);continue;}
            var left=state.Until-DateTimeOffset.UtcNow;
            if(left>TimeSpan.Zero)
            {
                notify((Ui.English ? $"HTTP 429 • Rate limit. Retrying in {Math.Ceiling(left.TotalSeconds):0} s" : $"HTTP 429 • Ограничение запросов. Повтор через {Math.Ceiling(left.TotalSeconds):0} с"));
                await Task.Delay((int)Math.Clamp(left.TotalMilliseconds,1,1000),ct);
                continue;
            }
            if(inspect && current!=null && current.Scan(true).GetString() is {Length:>0} reason)
            {
                Paused=true;
                OnPause?.Invoke(Ui.T(reason)+Ui.T(" Проверьте окно браузера и нажмите «Продолжить»."));
                continue;
            }
            return;
        }
    }

    static DateTimeOffset Deadline(RetryConditionHeaderValue? header,int attempt)
    {
        var now=DateTimeOffset.UtcNow;
        var until=header?.Date ?? now.Add(header?.Delta ?? TimeSpan.FromSeconds(60*(1<<Math.Min(attempt,5))));
        return until>now.AddSeconds(1)?until:now.AddSeconds(1);
    }
}






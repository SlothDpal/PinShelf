using System.Diagnostics;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text.Json;

enum Browser { Firefox, Chrome, Edge, Opera, FirefoxLocal }
interface IBrowser : IDisposable
{
    void Start(string url,bool test,CancellationToken token);
    JsonElement Scan(bool check=false);
}

sealed class Chromium(Browser browser) : IBrowser
{
    readonly ClientWebSocket socket=new();
    int sequence;
    public void Start(string url,bool test,CancellationToken token)
    {
        var psi=BrowserLaunch.Create(browser,test,out var profile);
        string info=Path.Combine(profile,"DevToolsActivePort");
        psi.ArgumentList.Add("--remote-debugging-port=0");
        if(test) psi.ArgumentList.Add("--headless=new");
        psi.ArgumentList.Add("about:blank");
        var previous=File.Exists(info)?File.ReadAllText(info):"";
        using var proc=Process.Start(psi)!;
        using var http=new HttpClient(new HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromSeconds(2)};
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(25000);
        for(int i=0;i<100;i++)
        {
            token.ThrowIfCancellationRequested();
            Thread.Sleep(200);
            try {
                if(!File.Exists(info)) continue;
                var text=File.ReadAllText(info);
                if(text==previous || !int.TryParse(text.Split('\n')[0],out var port)) continue;
                string json=http.GetStringAsync($"http://127.0.0.1:{port}/json/list",timeout.Token).GetAwaiter().GetResult();
                using var pages=JsonDocument.Parse(json);
                foreach(var page in pages.RootElement.EnumerateArray())
                {
                    if(page.GetProperty("type").GetString()!="page" || page.GetProperty("url").GetString()!="about:blank") continue;
                    var address=new Uri(page.GetProperty("webSocketDebuggerUrl").GetString()!);
                    if(!address.IsLoopback || address.Port!=port) continue;
                    socket.ConnectAsync(address,timeout.Token).GetAwaiter().GetResult();
                    Call("Page.navigate",new { url });
                    return;
                }
            } catch(IOException) when(socket.State==WebSocketState.None) { }
              catch(HttpRequestException) { }
        }
        throw new Exception((Ui.English ? $"Close the {browser} window opened by PinShelf and try again." : $"Закройте окно {browser}, запущенное PinShelf, и повторите."));
    }

    JsonElement Call(string method,object args)
    {
        using var timeout=new CancellationTokenSource(method=="Browser.close"?2000:15000);
        var ct=timeout.Token;
        int id=++sequence;
        var msg=JsonSerializer.SerializeToUtf8Bytes(new {id,method,@params=args});
        socket.SendAsync(new ArraySegment<byte>(msg),WebSocketMessageType.Text,true,ct).GetAwaiter().GetResult();
        var buffer=new byte[16384];
        while(true)
        {
            using var data=new MemoryStream();
            WebSocketReceiveResult part;
            do {
                part=socket.ReceiveAsync(new ArraySegment<byte>(buffer),ct).GetAwaiter().GetResult();
                if(part.MessageType==WebSocketMessageType.Close) throw new IOException(Ui.T("Окно браузера закрыто."));
                data.Write(buffer,0,part.Count);
            } while(!part.EndOfMessage);
            var reply=JsonSerializer.Deserialize<JsonElement>(data.ToArray());
            if(!reply.TryGetProperty("id",out var received) || received.GetInt32()!=id) continue;
            if(reply.TryGetProperty("error",out var error)) throw new IOException(error.ToString());
            return reply.GetProperty("result");
        }
    }

    public JsonElement Scan(bool check=false)
    {
        var result=Call("Runtime.evaluate",new {expression="(function(){"+(check?Firefox.Guard:Firefox.Script)+"})()",returnByValue=true});
        return result.GetProperty("result").GetProperty("value");
    }

    public void Dispose()
    {
        try { if(socket.State==WebSocketState.Open) Call("Browser.close",new {}); } catch { }
        socket.Dispose();
    }
}

static class BrowserLaunch
{
    public static string? Find(Browser browser)
    {
        if(browser==Browser.FirefoxLocal) return File.Exists(LocalFirefox.Exe)?LocalFirefox.Exe:null;
        string[] paths=browser switch {
            Browser.Firefox=>[@"Mozilla Firefox\firefox.exe"],
            Browser.Chrome=>[@"Google\Chrome\Application\chrome.exe"],
            Browser.Edge=>[@"Microsoft\Edge\Application\msedge.exe"],
            Browser.Opera=>[@"Programs\Opera\opera.exe",@"Opera\opera.exe",
                            @"Programs\Opera\launcher.exe",@"Opera\launcher.exe"],
            _=>throw new ArgumentOutOfRangeException(nameof(browser))
        };
        foreach(string key in new[]{"ProgramFiles","ProgramFiles(x86)","LOCALAPPDATA"})
        {
            var root=Environment.GetEnvironmentVariable(key);
            if(string.IsNullOrEmpty(root) || !Path.IsPathFullyQualified(root)) continue;
            foreach(string relative in paths)
            {
                string exe=Path.Combine(root,relative);
                if(File.Exists(exe)) return exe;
            }
        }
        return null;
    }

    public static int Preferred(bool[] installed,int index) =>
        index>=0 && index<installed.Length && installed[index] ? index : Array.IndexOf(installed,true);

    public static ProcessStartInfo Create(Browser browser,bool test,out string profile)
    {
        string exe=Find(browser) ?? throw new Exception(Ui.English ? $"{browser} was not found." : $"{browser} не найден.");
        profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PinShelf",(test?"Test":"")+browser);
        Directory.CreateDirectory(profile);

        var psi=new ProcessStartInfo(exe){UseShellExecute=false,CreateNoWindow=true};
        if(browser is Browser.Firefox or Browser.FirefoxLocal) {
            psi.ArgumentList.Add("-no-remote");
            psi.ArgumentList.Add("-profile");
            psi.ArgumentList.Add(profile);
            return psi;
        }
        foreach(string arg in new[]{"--user-data-dir="+profile,"--no-first-run",
            "--no-default-browser-check","--disable-background-mode","--disable-session-crashed-bubble"})
            psi.ArgumentList.Add(arg);
        return psi;
    }
}

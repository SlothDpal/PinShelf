using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

sealed class Firefox : IBrowser
{
    readonly TcpClient client = new();
    NetworkStream stream = null!;
    Process? process;
    int seq;

    public void Start(string url, bool test, CancellationToken token)
    {
        var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "PinShelf", test ? "TestFirefox" : "Firefox");
        Directory.CreateDirectory(profile);
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        File.WriteAllText(Path.Combine(profile,"user.js"), $"""
            user_pref("marionette.port", {port});
            user_pref("browser.shell.checkDefaultBrowser", false);
            user_pref("browser.startup.homepage_override.mstone", "ignore");
            """);
        string exe = new[]{"ProgramFiles","ProgramFiles(x86)","LOCALAPPDATA"}
            .Select(k => Path.Combine(Environment.GetEnvironmentVariable(k) ?? "", @"Mozilla Firefox\firefox.exe"))
            .FirstOrDefault(File.Exists) ?? throw new Exception(Ui.T("Firefox не найден в стандартных папках."));
        var psi = new ProcessStartInfo(exe) { UseShellExecute=false, CreateNoWindow=true };
        foreach(string arg in new[]{"-no-remote","-profile",profile,"-marionette"}) psi.ArgumentList.Add(arg);
        if(test) psi.ArgumentList.Add("-headless");
        psi.ArgumentList.Add("about:blank");
        process = Process.Start(psi)!;
        for(int i=0;;i++)
        {
            token.ThrowIfCancellationRequested();
            if(process.HasExited || i>20) throw new Exception(Ui.T("Не удалось подключиться к Firefox. Закройте окно Firefox программы и повторите."));
            try { client.Connect(IPAddress.Loopback,port); break; }
            catch(SocketException) { Thread.Sleep(250); }
        }
        stream=client.GetStream();
        stream.ReadTimeout=15000;
        Read();
        Call("WebDriver:NewSession",new {capabilities=new {alwaysMatch=new {pageLoadStrategy="none"}}});
        Call("WebDriver:Navigate",new {url});
    }

    JsonElement Read()
    {
        int length=0;
        for(int b;(b=stream.ReadByte())!=':';)
        {
            if(b<48 || b>57 || length>2000000) throw new IOException(Ui.T("Соединение с Firefox прервано."));
            length=length*10+b-48;
        }
        byte[] bytes=new byte[length];
        stream.ReadExactly(bytes);
        return JsonSerializer.Deserialize<JsonElement>(bytes);
    }

    JsonElement Call(string method, object args)
    {
        byte[] data=JsonSerializer.SerializeToUtf8Bytes(new object[]{0,++seq,method,args});
        stream.Write(Encoding.ASCII.GetBytes(data.Length+":"));
        stream.Write(data);
        var reply=Read();
        if(reply[2].ValueKind!=JsonValueKind.Null) throw new Exception(reply[2].GetProperty("message").GetString());
        return reply[3];
    }

    public JsonElement Scan(bool check=false) => Call("WebDriver:ExecuteScript",new {
        script=check?Guard:Script, args=Array.Empty<object>(), newSandbox=true
    }).GetProperty("value");

    public void Dispose()
    {
        try {
            if(stream!=null) {
                stream.ReadTimeout=2500;
                Call("Marionette:Quit",new {flags=new[]{"eForceQuit"}});
            }
        } catch { }
        client.Dispose();
        process?.Dispose();
    }

    public const string Guard = """
const visible=e=>e.getClientRects().length && getComputedStyle(e).visibility!=='hidden';
const text=(document.body?.innerText||'').slice(0,20000);
const notices=[...document.querySelectorAll('[role=alert],[role=dialog],[role=status],[data-test-id*=toast]')].filter(visible).map(x=>x.innerText).join('\n');
const message=notices+'\n'+(text.length<3500?text:text.slice(0,500));
if(/слишком много запросов|ограничили вашу активность|ограничение активности|временно заблокир|превышен лимит|слишком часто|too many requests|temporarily blocked|rate limit|we.ve limited|slow down|activity limit|please wait a few minutes/i.test(message))
 return 'Pinterest сообщает об ограничении активности.';
if(/\/(captcha|challenge)\//i.test(location.pathname)||/подтвердите,? что вы (не робот|человек)|проверка безопасности|verify (that )?you.re human|verify you are human|prove you.re not a robot|security check/i.test(message)||
 [...document.querySelectorAll('iframe[src*="captcha"],iframe[src*="challenges.cloudflare.com"]')].some(e=>visible(e)&&e.offsetWidth>150&&e.offsetHeight>60))
 return 'Возможна CAPTCHA.';
if(/\/login\/?$/i.test(location.pathname)) return 'Pinterest запрашивает вход.';
return '';
""";
    public const string Script = """
return (() => {
const id=location.pathname.match(/(\d+)\/?$/)?.[1];
let main=document.querySelector('meta[property="og:image"]')?.content;
let rows=[];
for(const i of document.images){
 const a=i.closest('a[href*="/pin/"]'), card=i.closest('[data-test-id="pin"],[data-test-id="pinWrapper"],[data-grid-item]');
 const link=a||card?.querySelector('a[href*="/pin/"]');
 const src=i.currentSrc||i.src;
 if(!src.includes('i.pinimg.com/')||/avatars|user|profile|75x75|60x60/.test(src))continue;
 const pin=link?.pathname.match(/(\d+)\/?$/)?.[1];
 if(id && (i.closest('[data-test-id="closeup-image"],[data-test-id="visual-content-container"]')||pin===id)){if(!main)main=src;continue}
 if((pin||card)&&Math.max(i.width,i.naturalWidth)>=110)rows.push(src)
}
window.scrollBy(0,Math.max(300,innerHeight*0.78));return [main?.startsWith('https://i.pinimg.com/')?main:null,rows,new URLSearchParams(location.search).get("q"),location.href]
})();
""";
}




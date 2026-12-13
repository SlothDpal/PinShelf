using System.Diagnostics;
using System.Net.Http;

static class LocalFirefox
{
    static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PinShelf");
    public static readonly string Folder=Path.Combine(Root,"FirefoxBin");
    public static readonly string Exe=Path.Combine(Folder,"firefox.exe");

    public static async Task Download(bool english,IProgress<string> progress,CancellationToken token)
    {
        string work=Path.Combine(Root,"download-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(work);
        try {
            using var client=new HttpClient { Timeout=TimeSpan.FromMinutes(15) };
            string url="https://download.mozilla.org/?product=firefox-latest-ssl&os=win64&lang="+(english?"en-US":"ru");
            using var stop=CancellationTokenSource.CreateLinkedTokenSource(token);
            stop.CancelAfter(TimeSpan.FromMinutes(15));
            var ct=stop.Token;
            using(var response=await client.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false)){
                response.EnsureSuccessStatusCode();
                using var input=await response.Content.ReadAsStreamAsync(ct);
                using var output=File.Create(Path.Combine(work,"setup.exe"));
                byte[] buffer=new byte[81920];
                int read;
                long last=0;
                while((read=await input.ReadAsync(buffer,ct))>0){
                    await output.WriteAsync(buffer.AsMemory(0,read),ct);
                    if(output.Length>300_000_000) throw new InvalidDataException("Firefox > 300 MB");
                    long mb=output.Length/1_000_000;
                    if(mb!=last) progress.Report($"Firefox · {mb} MB");
                    last=mb;
                }
            }
            progress.Report(english?"Verifying and unpacking Firefox…":"Проверяю и распаковываю Firefox…");
            await Extract(work,english,ct);
            ct.ThrowIfCancellationRequested();
            Directory.Move(Path.Combine(work,"core"),Folder);
        } finally {
            try {Directory.Delete(work,true);} catch(IOException){} catch(UnauthorizedAccessException){}
        }
    }

    internal static async Task Extract(string work,bool english,CancellationToken ct)
    {
        async Task Run(string tool,string error,params string[] args)
        {
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,tool)){
                UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=work
            };
            start.Environment.Remove("PSModulePath");
            foreach(string arg in args)start.ArgumentList.Add(arg);
            using var proc=Process.Start(start) ?? throw new IOException(error);
            try {await proc.WaitForExitAsync(ct);}
            catch(OperationCanceledException){
                if(!proc.HasExited)proc.Kill();
                await proc.WaitForExitAsync();
                throw;
            }
            if(proc.ExitCode!=0) throw new IOException(error);
        }
        await Run(@"WindowsPowerShell\v1.0\powershell.exe",
            english?"Cannot verify the Mozilla signature.":"Не удалось подтвердить подпись Mozilla.",
            "-NoProfile","-NonInteractive","-Command",
            @"Import-Module ""$PSHOME\Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1"" -ErrorAction Stop; $s=Get-AuthenticodeSignature -LiteralPath .\setup.exe; if($s.Status -ne 'Valid' -or $s.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'Mozilla Corporation'){exit 1}");
        string failed=english?"Failed to unpack Firefox.":"Не удалось распаковать Firefox.";
        await Run("tar.exe",failed,"-xf","setup.exe","core");
        if(!File.Exists(Path.Combine(work,"core","firefox.exe")))throw new IOException(failed);
    }
}

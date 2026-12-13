param([string]$OutputDir="Release")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
function Wait-PinShelfExit {
    while ($running = @(Get-Process -Name PinShelf -ErrorAction SilentlyContinue)) {
        Write-Warning 'PinShelf запущен. Закройте программу, чтобы продолжить сборку. Жду закрытия.'
        $running | Wait-Process -ErrorAction SilentlyContinue
    }
}
Wait-PinShelfExit
$env:DOTNET_CLI_HOME="$PSScriptRoot/.build"
$env:DOTNET_NOLOGO='1'
dotnet restore Source --source Source
if($LASTEXITCODE){exit $LASTEXITCODE}
Wait-PinShelfExit
dotnet publish Source -c Release --no-restore -o $OutputDir
if($LASTEXITCODE){exit $LASTEXITCODE}
$test="$PSScriptRoot/.build/checks"
New-Item -ItemType Directory -Force $test | Out-Null
Copy-Item Tests/* $test -Force
Copy-Item Source/*.cs $test -Exclude MainForm.cs,Journal.cs,Cleanup.cs,OrganizeForm.cs,HistoryForm.cs,LayoutForm.cs,DatabaseForm.cs -Force
(Get-Content Source/Downloader.cs -Raw).Replace('http = new()', 'http = new(new Mock())') | Set-Content "$test/Downloader.cs"
dotnet restore $test --source Source
if($LASTEXITCODE){exit $LASTEXITCODE}
dotnet run --project $test --no-restore
exit $LASTEXITCODE






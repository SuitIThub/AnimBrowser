# Dev harness: runs one Anim Browser dev job in HS2 Studio, unattended.
# Never touches a Studio that is already running. Temporarily installs the freshly built HS2 DLL (the installed one is
# backed up and restored afterwards unless -Keep), writes the job file, starts Studio, waits for the job log, quits.
#   powershell -File scripts/run-studio.ps1 -Job "dump-catalog C:\x.tsv;quit" [-TimeoutMin 20] [-Keep] [-NoQuit]
param(
    [Parameter(Mandatory = $true)][string]$Job,
    [int]$TimeoutMin = 20,
    [switch]$Keep,
    [switch]$NoQuit
)
$ErrorActionPreference = "Stop"
$Game = "D:\Honey Select"
$Exe = Join-Path $Game "StudioNEOV2.exe"
$Cfg = Join-Path $Game "BepInEx\config"
$JobFile = Join-Path $Cfg "AnimBrowser.devjob.txt"
$Plugins = Join-Path $Game "BepInEx\plugins\HS2-Sandbox"
$Dll = Join-Path $Plugins "HS2Sandbox.AnimBrowser.dll"
$Built = Join-Path $PSScriptRoot "..\targets\HS2\AnimBrowser\bin\Release\HS2Sandbox.AnimBrowser.dll"
$Backup = Join-Path $Game "BepInEx\_backup\animbrowser-installed"

if (Get-Process StudioNEOV2 -ErrorAction SilentlyContinue) { Write-Output "ABORT: Studio is running - nothing touched."; exit 2 }
New-Item -ItemType Directory -Force $Backup | Out-Null
if (-not (Test-Path (Join-Path $Backup "HS2Sandbox.AnimBrowser.dll"))) { Copy-Item $Dll $Backup }
$data = Join-Path $Cfg "com.hs2.sandbox"
$dataBackup = Join-Path $Backup ("data-" + (Get-Date -Format "yyyyMMdd_HHmmss"))
New-Item -ItemType Directory -Force $dataBackup | Out-Null
Get-ChildItem $data -Filter "anim_*" | Copy-Item -Destination $dataBackup
Copy-Item $Built $Dll -Force

foreach ($f in @("$JobFile.log", "$JobFile.running")) { if (Test-Path $f) { Remove-Item $f } }
$lines = $Job.Split(";") | ForEach-Object { $_.Trim() } | Where-Object { $_ }
Set-Content -Path $JobFile -Value $lines -Encoding UTF8

$r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = "`"$Exe`""; CurrentDirectory = $Game }
if ($r.ReturnValue -ne 0) { Write-Output "ABORT: could not start Studio"; exit 4 }
$p = Get-Process -Id $r.ProcessId
Write-Output "started Studio pid $($p.Id) at $(Get-Date -Format HH:mm:ss)"
$deadline = (Get-Date).AddMinutes($TimeoutMin)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 5
    if (Test-Path "$JobFile.log") { break }
    if ($p.HasExited) { break }
}
if (Test-Path "$JobFile.log") { Get-Content "$JobFile.log" } else { Write-Output "no job log (timeout or crash)" }
if (-not $NoQuit) {
    if (-not $p.WaitForExit(90000)) { Write-Output "stopping own Studio pid $($p.Id)"; Stop-Process -Id $p.Id -Force; Start-Sleep 3 }
    if (-not $Keep) { Copy-Item (Join-Path $Backup "HS2Sandbox.AnimBrowser.dll") $Dll -Force; Write-Output "restored installed DLL" }
}
if (Test-Path $JobFile) { Remove-Item $JobFile }

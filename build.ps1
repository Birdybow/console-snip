# Builds Snip.exe with the C# compiler that ships with Windows (.NET Framework 4.x).
#   .\build.ps1                 build only
#   .\build.ps1 -Startup        also start Snip automatically when you log in
#   .\build.ps1 -Startup -Run   ...and start it now
param([switch]$Startup, [switch]$Run)
$ErrorActionPreference = 'Stop'
$dir = $PSScriptRoot

$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { throw "csc.exe not found. Snip needs .NET Framework 4.x (included in Windows 10/11)." }

Get-Process Snip -ErrorAction SilentlyContinue | Stop-Process -Force
& $csc /nologo /target:winexe /optimize+ /out:"$dir\Snip.exe" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll "$dir\Snip.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
"Built: $dir\Snip.exe"

if ($Startup) {
    $lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'Snip.lnk'
    $s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    $s.TargetPath = "$dir\Snip.exe"
    $s.WorkingDirectory = $dir
    $s.Description = 'Console Snip'
    $s.Save()
    "Startup shortcut: $lnk"
}
if ($Run) { Start-Process "$dir\Snip.exe"; "Snip started" }

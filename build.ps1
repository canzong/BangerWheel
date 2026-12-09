# Banger Wheel for Live: derler ve kurar. Ek kurulum gerekmez (Windows'un kendi C# derleyicisini kullanır).
#   powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
# Kurulan yerler:
#   %LOCALAPPDATA%\BangerWheel\BangerWheel.exe        uygulama (+ config.json, index.json, kaynak kod kopyası)
#   <User Library>\Remote Scripts\BangerWheel\        Live'ın içinde çalışan Remote Script
#   Başlat menüsü > Banger Wheel Ayarlar              ayarlar penceresini açan kısayol
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$dest = Join-Path $env:LOCALAPPDATA 'BangerWheel'
$fw   = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'

New-Item -ItemType Directory -Force $dest | Out-Null
Get-Process BangerWheel -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

$refs = "$fw\WPF\PresentationCore.dll", "$fw\WPF\PresentationFramework.dll", "$fw\WPF\WindowsBase.dll",
        'System.Xaml.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll', 'System.Web.Extensions.dll'
$src = (Get-ChildItem "$here\app\*.cs").FullName
& "$fw\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ "/out:$dest\BangerWheel.exe" ($refs | ForEach-Object { "/r:$_" }) $src
if ($LASTEXITCODE -ne 0) { throw 'Derleme basarisiz.' }

# Live'ın User Library yolu (Library.cfg'den; bulunamazsa varsayılan).
$lib = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Ableton\User Library'
$cfg = Get-ChildItem "$env:APPDATA\Ableton\Live *\Preferences\Library.cfg" -ErrorAction SilentlyContinue | Sort-Object LastWriteTime | Select-Object -Last 1
if ($cfg) {
    $m = [regex]::Match((Get-Content $cfg.FullName -Raw), '<UserLibrary>.*?<ProjectPath Value="([^"]+)"', 'Singleline')
    if ($m.Success) { $lib = Join-Path ($m.Groups[1].Value -replace '/', '\') 'User Library' }
}
$scripts = Join-Path $lib 'Remote Scripts\BangerWheel'
New-Item -ItemType Directory -Force $scripts | Out-Null
Copy-Item "$here\remote_script\BangerWheel\__init__.py" $scripts -Force

# Kaynak kodun bir kopyası uygulamanın yanında dursun.
$keep = Join-Path $dest 'src'
if ($here -ne $keep) {
    New-Item -ItemType Directory -Force "$keep\app", "$keep\remote_script\BangerWheel", "$keep\tools" | Out-Null
    Copy-Item "$here\app\*.cs" "$keep\app" -Force
    Copy-Item "$here\remote_script\BangerWheel\__init__.py" "$keep\remote_script\BangerWheel" -Force
    Copy-Item "$here\tools\*" "$keep\tools" -Force
    Copy-Item "$here\build.ps1", "$here\README.md" $keep -Force -ErrorAction SilentlyContinue
}

$lnk = (New-Object -ComObject WScript.Shell).CreateShortcut("$env:APPDATA\Microsoft\Windows\Start Menu\Programs\Banger Wheel Ayarlar.lnk")
$lnk.TargetPath = "$dest\BangerWheel.exe"
$lnk.Arguments = '--settings'
$lnk.WorkingDirectory = $dest
$lnk.Save()

"Kuruldu: $dest\BangerWheel.exe"
"Remote Script: $scripts"

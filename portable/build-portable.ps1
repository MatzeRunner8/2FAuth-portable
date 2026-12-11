# 2FAuth portabel (jb) - baut den portablen Ordner und das ZIP
#
#   .\portable\build-portable.ps1 [-Out <Zielordner>] [-PhpDir <PHP-Ordner>] [-Composer <composer.phar>]
#
# Voraussetzungen: committeter Stand (git archive HEAD), gebautes Frontend in public/build,
# PHP 8.4 NTS x64 (Ordner), composer.phar, Roslyn-csc aus Visual Studio / Build Tools.
# Der Ordner "Daten" im Ziel wird nie angefasst.
param(
    [string]$Out = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) '2FAuth'),
    [string]$PhpDir = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) '2FAuth-build\php'),
    [string]$Composer = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) '2FAuth-build\composer.phar'),
    [string]$Work = (Join-Path (Split-Path (Split-Path $PSScriptRoot)) '2FAuth-build')
)
# Cmdlets brechen bei Fehlern ab; native Programme (php, git, tar) werden ueber $LASTEXITCODE geprueft,
# damit ihre stderr-Ausgabe unter Windows PowerShell 5.1 nicht als Abbruch gilt.
$ErrorActionPreference = 'Continue'
$PSDefaultParameterValues['*:ErrorAction'] = 'Stop'
$src = Split-Path $PSScriptRoot
$php = Join-Path $PhpDir 'php.exe'

$m = Select-String -Path "$src\config\2fauth.php" -Pattern "'version' => '([^']+)'" | Select-Object -First 1
if (-not $m) { throw 'Version in config/2fauth.php nicht gefunden.' }
$ver = $m.Matches[0].Groups[1].Value
$ver4 = (($ver -replace '\+de\.', '.') -split '[.+-]')[0..3] -join '.'
Write-Host "2FAuth $ver ($ver4)"

if (git -C $src status --porcelain --untracked-files=no) { Write-Warning 'Arbeitsbaum hat uncommittete Aenderungen - gebaut wird HEAD.' }

# 1) Anwendung aus HEAD bereitstellen
$stage = Join-Path $Work 'stage'
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force $stage | Out-Null
$tar = Join-Path $Work 'stage.tar'
git -C $src archive --format=tar -o $tar HEAD
if ($LASTEXITCODE) { throw 'git archive fehlgeschlagen.' }
tar -xf $tar -C $stage
Remove-Item $tar

$drop = 'tests', 'docs', 'docker', '.github', 'resources\js', 'portable\launcher', 'portable\docs', 'portable\php.ini',
        'portable\build-portable.ps1', 'Dockerfile', 'nginx.conf', 'Procfile', 'app.json', 'phpunit.xml',
        'phpunit-mysql.xml', 'phpstan.neon', 'pint.json', '.env.testing', '.env.travis', '.travis.yml',
        '.styleci.yml', 'crowdin.yml', 'eslint.config.js', 'tsconfig.json', 'vite.config.js', 'vite.version.js',
        'package.json', 'package-lock.json', '.dockerignore', '.editorconfig'
foreach ($d in $drop) { $p = Join-Path $stage $d; if (Test-Path $p) { Remove-Item -Recurse -Force $p } }

Push-Location $stage
try {
    & $php $Composer install --no-dev --optimize-autoloader --no-scripts --no-interaction --no-progress
    if ($LASTEXITCODE) { throw 'composer install fehlgeschlagen.' }
    & $php artisan package:discover --no-ansi
    if ($LASTEXITCODE) { throw 'package:discover fehlgeschlagen.' }
    & $php $Composer audit --no-dev --no-interaction --abandoned=report
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { Write-Warning "composer audit meldet Befunde (Exit $LASTEXITCODE)." }
} finally { Pop-Location }

# 2) Zielordner: app\ und php\ spiegeln, Daten\ bleibt unberuehrt
New-Item -ItemType Directory -Force $Out | Out-Null
robocopy $stage (Join-Path $Out 'app') /MIR /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy app fehlgeschlagen ($LASTEXITCODE)." }
robocopy $PhpDir (Join-Path $Out 'php') /MIR /NFL /NDL /NJH /NJS /NP /XF php.ini php.ini-development php.ini-production phpdbg.exe php-cgi.exe /XD dev extras | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy php fehlgeschlagen ($LASTEXITCODE)." }
Copy-Item "$PSScriptRoot\php.ini" (Join-Path $Out 'php\php.ini') -Force
foreach ($dll in 'vcruntime140.dll', 'vcruntime140_1.dll', 'msvcp140.dll') {
    $sys = Join-Path $env:WINDIR "System32\$dll"
    if (Test-Path $sys) { Copy-Item $sys (Join-Path $Out "php\$dll") -Force }
}

# 3) Startprogramm 2FAuth.exe
$csc = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) { $csc = & $vswhere -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1 }
if (-not $csc) { throw 'Roslyn-Compiler (csc.exe) nicht gefunden.' }

$obj = Join-Path $Work 'obj'
New-Item -ItemType Directory -Force $obj | Out-Null

# Symbol aus dem 2FAuth-Logo (PNG-Eintraege in einer ICO-Datei)
Add-Type -AssemblyName System.Drawing
$logo = [System.Drawing.Image]::FromFile("$src\public\favicon_lg.png")
$sizes = 16, 24, 32, 48, 64, 128, 256
$pngs = foreach ($s in $sizes) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($logo, 0, 0, $s, $s)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    , $ms.ToArray()
}
$logo.Dispose()
$ico = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $ico
$bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $s = $sizes[$i]; $b = if ($s -ge 256) { 0 } else { $s }
    $bw.Write([byte]$b); $bw.Write([byte]$b); $bw.Write([byte]0); $bw.Write([byte]0)
    $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$pngs[$i].Length); $bw.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $bw.Write($p) }
$bw.Flush()
[System.IO.File]::WriteAllBytes("$obj\2fauth.ico", $ico.ToArray())

@"
[assembly: System.Reflection.AssemblyTitle("2FAuth portabel")]
[assembly: System.Reflection.AssemblyProduct("2FAuth")]
[assembly: System.Reflection.AssemblyDescription("2FAuth portabel - Startprogramm")]
[assembly: System.Reflection.AssemblyCopyright("2FAuth (c) Bubka, AGPL-3.0; portabel: justbox")]
[assembly: System.Reflection.AssemblyVersion("$ver4")]
[assembly: System.Reflection.AssemblyFileVersion("$ver4")]
[assembly: System.Reflection.AssemblyInformationalVersion("$ver")]
"@ | Set-Content -Encoding UTF8 "$obj\AssemblyInfo.cs"

$launcherSrc = Get-Content -Raw "$PSScriptRoot\launcher\Launcher.cs"
if ($launcherSrc -notmatch [regex]::Escape("Version = `"$ver`"")) { throw "Launcher.cs: Version stimmt nicht mit $ver ueberein." }

$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& $csc /nologo /noconfig /nostdlib /platform:x64 /optimize+ /utf8output /target:winexe "/lib:$fw" `
    /r:mscorlib.dll /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
    "/win32manifest:$PSScriptRoot\launcher\app.manifest" "/win32icon:$obj\2fauth.ico" `
    "/out:$(Join-Path $Out '2FAuth.exe')" "$PSScriptRoot\launcher\Launcher.cs" "$obj\AssemblyInfo.cs"
if ($LASTEXITCODE) { throw 'Startprogramm konnte nicht gebaut werden.' }

# 4) Texte
Copy-Item "$PSScriptRoot\LIESMICH.md" (Join-Path $Out 'LIESMICH.md') -Force
Copy-Item "$src\LICENSE" (Join-Path $Out 'LICENSE-2FAuth.txt') -Force
$components = Join-Path (Split-Path $src) '2FAuth-Components\LICENSE'
if (-not (Test-Path $components)) { throw "Lizenz der Komponenten fehlt: $components" }
Copy-Item $components (Join-Path $Out 'LICENSE-2FAuth-Components.txt') -Force

# 5) ZIP ohne Daten
$dist = Join-Path $Work 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$zip = Join-Path $dist "2FAuth-$ver-portable-win-x64.zip"
if (Test-Path $zip) { Remove-Item $zip }
$zipRoot = Join-Path $Work 'ziproot'
if (Test-Path $zipRoot) { Remove-Item -Recurse -Force $zipRoot }
New-Item -ItemType Directory -Force "$zipRoot\2FAuth" | Out-Null
robocopy $Out "$zipRoot\2FAuth" /E /XD (Join-Path $Out 'Daten') /NFL /NDL /NJH /NJS /NP | Out-Null
tar -a -cf $zip -C $zipRoot 2FAuth
if ($LASTEXITCODE) { throw 'ZIP konnte nicht erstellt werden.' }
Remove-Item -Recurse -Force $zipRoot
Write-Host "Fertig: $Out"
Write-Host "ZIP:    $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"

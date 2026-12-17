$ErrorActionPreference = 'Stop'
$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path $PSScriptRoot 'Program.cs'
$manifest = Join-Path $PSScriptRoot 'app.manifest'
$help = Join-Path $PSScriptRoot 'help.txt'
$outDir = Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$exe = Join-Path $outDir 'LolAutostartManager.exe'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:"$exe" /win32manifest:"$manifest" "/resource:$help,lol_help.txt" /reference:System.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "$src"
if ($LASTEXITCODE -ne 0) { throw "csc failed with exit code $LASTEXITCODE" }
"Built: $exe"
Get-Item -LiteralPath $exe | Select-Object FullName, Length, LastWriteTime | Format-List

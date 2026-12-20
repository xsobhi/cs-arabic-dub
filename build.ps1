# Builds the CS 1.6 / CZ Arabic dub: voices (ElevenLabs eleven_v4), shaped menu text,
# BotChatter.db, the Setup.exe installer and the manual-install zip.
#
#   powershell -ExecutionPolicy Bypass -File build.ps1            # full build
#   powershell -ExecutionPolicy Bypass -File build.ps1 -SkipTts   # reuse existing build\ audio
#
# Needs: Windows with .NET Framework 4.x (built in). API key in 11labs-key.txt or $env:ELEVENLABS_API_KEY.
# Generated audio is cached in .\cache, so re-running never pays twice for the same line.
param(
    [switch]$SkipTts,
    [string]$RadioVoice     = "uv2ODjTzuTx5bekTjI5q",  # Rami - energetic MSA (Z/X/C radio voice)
    [string]$AnnouncerVoice = "G8JlAkRqultLZRw96K8h",  # Sami - deep, authoritative (round end / bomb / hostage announcer)
    [string]$BotVoice       = "rPNcQ53R703tTmtue1AT",  # Mazen Lawand (squad voice; the game pitch-shifts per bot)
    [string]$Version        = "1.2.0"
)
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$fw  = Split-Path $csc
New-Item -ItemType Directory -Force bin, build, dist | Out-Null

function Invoke-Checked([string]$exe, [string[]]$argv) {
    & $exe @argv
    if ($LASTEXITCODE -ne 0) { throw "$exe failed ($LASTEXITCODE)" }
}

Write-Host "== compiling dubtool"
Invoke-Checked $csc @("-nologo", "-optimize", "-out:bin\dubtool.exe",
    "-r:$fw\System.IO.Compression.dll", "tools\dubtool.cs", "tools\ArabicShaper.cs", "tools\FontPatch.cs", "tools\Outfits.cs")

# Valve used a separate announcer for round results and objective events
$announcer = "bombdef,bombpl,ctwin,terwin,rounddraw,hosdown,rescued"
# originals report in fast: bots 1.25x and radio 1.15x (pitch-preserving WSOLA), long pauses capped at 120 ms
$fx = @("--fx", "war", "--stability", "0.35", "--lufs", "-10")
if (-not $SkipTts) {
    Write-Host "== radio commands + announcer"
    Invoke-Checked bin\dubtool.exe (@("tts", "data\radio.tsv", "build\cstrike\sound\radio", $RadioVoice, "--speed", "1.1", "--tempo", "1.15", "--maxpause", "120", "--exclude", $announcer) + $fx)
    Invoke-Checked bin\dubtool.exe (@("tts", "data\radio.tsv", "build\announcer", $AnnouncerVoice, "--speed", "1.0", "--only", $announcer) + $fx)
    Copy-Item build\announcer\*.wav build\cstrike\sound\radio\
    Invoke-Checked bin\dubtool.exe (@("tts", "data\radio_czero.tsv", "build\czero\sound\radio", $AnnouncerVoice, "--speed", "1.0") + $fx)
    Write-Host "== bot chatter"
    Invoke-Checked bin\dubtool.exe (@("tts", "data\bot.tsv", "build\czero\sound\radio\bot", $BotVoice, "--speed", "1.1", "--tempo", "1.25", "--maxpause", "120") + $fx)
    Invoke-Checked bin\dubtool.exe (@("tts", "data\bot_extra.tsv", "build\bot_extra", $BotVoice, "--speed", "1.0", "--tempo", "1.25", "--maxpause", "120") + $fx)
}

Write-Host "== text + chatter db"
Invoke-Checked bin\dubtool.exe @("shape", "data\titles_ar.txt", "build\titles_ar.txt")
Invoke-Checked bin\dubtool.exe @("chatter", "data\chatter_spec.txt", "build\BotChatter.db")
Invoke-Checked bin\dubtool.exe @("shapeloc", "data\loc_ar.tsv", "build\loc_ar.tsv")

Write-Host "== Noto Kufi Arabic + Noto Sans Latin, presentation forms, engine-safe aliases (OFL, modified)"
New-Item -ItemType Directory -Force build\fonts | Out-Null
Invoke-Checked bin\dubtool.exe @("fontpf", "data\fonts\NotoKufiArabic-Bold.ttf", "build\fonts\NotoKufiArabic-Bold.ttf", "--latin", "data\fonts\NotoSans-Bold.ttf", "--fit", "--symbol")
# the same font, symbol-only and named "Tahoma": the engine draws everything above U+00FF with a font it
# requests as Tahoma (with the scheme font's symbol flag), and only this copy answers that request
Invoke-Checked bin\dubtool.exe @("fontpf", "data\fonts\NotoKufiArabic-Bold.ttf", "build\fonts\NotoKufiArabic-Bold-Fallback.ttf", "--latin", "data\fonts\NotoSans-Bold.ttf", "--fit", "--symbol", "--as", "Tahoma")
Copy-Item data\fonts\NotoKufiArabic-OFL.txt, data\fonts\NotoSans-OFL.txt build\fonts\

Write-Host "== extra outfits: Metamod-R + AMX Mod X (GPL, downloaded and checked) + the outfit menu plugin"
# Only what the plugin needs: Metamod-R, AMX Mod X core, the cstrike module and its game data. The models
# themselves are downloaded from GameBanana by the installer on the player's PC (tools\Outfits.cs), never shipped.
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$deps = @(
    @{ Url = "https://www.amxmodx.org/amxxdrop/1.10/amxmodx-1.10.0-git5491-base-windows.zip";    Sha = "31187B0CFD06EF8B6A39A68FD3BFB0212D4806003D378E315EC41B3EBFE43947" },
    @{ Url = "https://www.amxmodx.org/amxxdrop/1.10/amxmodx-1.10.0-git5491-cstrike-windows.zip"; Sha = "9E0390536D87036C0031E99838C327D5DEE8A709F01DC2981E0ACB8C06A6D5BD" },
    @{ Url = "https://github.com/rehlds/Metamod-R/releases/download/1.3.0.149/metamod-bin-1.3.0.149.zip"; Sha = "EDE7F59C4E0220AFE8C02AA348A130CCE527F87D36FFDB674E37A501CE57BE94" })
New-Item -ItemType Directory -Force cache\server | Out-Null
$src = "build\server_src"
if (Test-Path $src) { Remove-Item -Recurse -Force $src }
foreach ($d in $deps) {
    $zip = Join-Path "cache\server" (Split-Path $d.Url -Leaf)
    if (-not (Test-Path $zip)) { Invoke-WebRequest -UseBasicParsing -Uri $d.Url -OutFile $zip }
    if ((Get-FileHash -Algorithm SHA256 $zip).Hash -ne $d.Sha) { throw "checksum mismatch: $zip" }
    Expand-Archive -Force $zip $src
}
$srv = "build\server"
if (Test-Path $srv) { Remove-Item -Recurse -Force $srv }
$mm = "$srv\addons\metamod"; $ax = "$srv\addons\amxmodx"
New-Item -ItemType Directory -Force $mm, "$ax\dlls", "$ax\modules", "$ax\configs", "$ax\plugins", "$ax\data", "$ax\scripting" | Out-Null
Copy-Item "$src\addons\metamod\metamod.dll", "$src\addons\metamod\config.ini" $mm
Set-Content -Encoding ascii "$mm\plugins.ini" "win32 addons\amxmodx\dlls\amxmodx_mm.dll"
Copy-Item "$src\addons\amxmodx\dlls\amxmodx_mm.dll" "$ax\dlls\"
Copy-Item "$src\addons\amxmodx\modules\cstrike_amxx.dll" "$ax\modules\"
Copy-Item "$src\addons\amxmodx\configs\core.ini" "$ax\configs\"
Copy-Item -Recurse "$src\addons\amxmodx\data\gamedata" "$ax\data\"
# master.games.txt only loads the files listed for the running game: keep Counter-Strike's (cstrike + czero)
Get-ChildItem "$ax\data\gamedata\common.games" -Directory | ForEach-Object {
    Get-ChildItem $_.FullName -Directory | Where-Object { $_.Name -ne "cstrike" } | Remove-Item -Recurse -Force }
Copy-Item "$src\addons\amxmodx\LICENSE.txt", "$src\addons\amxmodx\GPLv2.txt", "$src\addons\amxmodx\GPLv3.txt", "$src\addons\amxmodx\ACKNOWLEDGEMENTS.txt" $ax
Set-Content -Encoding ascii "$ax\configs\modules.ini" "cstrike"
Set-Content -Encoding ascii "$ax\configs\plugins.ini" "ar_outfits.amxx"
Set-Content -Encoding ascii "$ax\configs\amxx.cfg" "// CS Arabic Dub: AMX Mod X runs only the outfit menu (ar_outfits.amxx)"
Copy-Item server\THIRD-PARTY.txt "$srv\addons\"
Invoke-Checked bin\dubtool.exe @("outfitinc", "$ax\scripting\ar_outfits_text.inc")
Copy-Item server\ar_outfits.sma "$ax\scripting\"
& "$src\addons\amxmodx\scripting\amxxpc.exe" "$ax\scripting\ar_outfits.sma" "-i$src\addons\amxmodx\scripting\include" "-i$ax\scripting" "-o$ax\plugins\ar_outfits.amxx" | Select-Object -Last 1
if (-not (Test-Path "$ax\plugins\ar_outfits.amxx")) { throw "ar_outfits.sma failed to compile" }

Write-Host "== Arabic chat helper"
Invoke-Checked $csc @("-nologo", "-optimize", "-target:winexe", "-out:build\ArabicChat.exe", "-win32manifest:installer\app.manifest",
    "-r:System.Windows.Forms.dll", "-r:System.Drawing.dll", "installer\ArabicChat.cs", "tools\ArabicShaper.cs")

Write-Host "== payload"
Invoke-Checked bin\dubtool.exe @("pack", "build\payload.zip",
    "radio=build\cstrike\sound\radio",
    "radio_czero=build\czero\sound\radio",
    "bot=build\czero\sound\radio\bot",
    "bot_extra=build\bot_extra",
    "BotChatter.db=build\BotChatter.db",
    "BotProfile.db=data\BotProfile.db",
    "loc_ar.tsv=build\loc_ar.tsv",
    "loc_czero_keys.txt=data\loc_czero_keys.txt",
    "fonts=build\fonts",
    "ArabicChat.exe=build\ArabicChat.exe",
    "titles_ar.txt=build\titles_ar.txt",
    "server=build\server\**")

Write-Host "== installer"
$exe = "dist\CS-Arabic-Dub-Setup-v$Version.exe"
$iconArg = @(); if (Test-Path installer\icon.ico) { $iconArg = @("-win32icon:installer\icon.ico") }
Invoke-Checked $csc (@("-nologo", "-optimize", "-target:winexe", "-out:$exe",
    "-win32manifest:installer\app.manifest",
    "-resource:build\payload.zip,payload.zip",
    "-r:$fw\System.IO.Compression.dll", "-r:System.Windows.Forms.dll", "-r:System.Drawing.dll") + $iconArg + @("installer\Setup.cs", "tools\ArabicShaper.cs", "tools\Outfits.cs"))

Write-Host "== manual zip"
$stage = "build\manual"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force "$stage\cstrike\sound\radio\bot", "$stage\czero\sound\radio\bot" | Out-Null
Copy-Item build\cstrike\sound\radio\*.wav "$stage\cstrike\sound\radio\"
Copy-Item build\czero\sound\radio\bot\*.wav "$stage\cstrike\sound\radio\bot\"
Copy-Item build\bot_extra\*.wav "$stage\cstrike\sound\radio\bot\"
Copy-Item build\BotChatter.db "$stage\cstrike\"
Copy-Item data\BotProfile.db "$stage\cstrike\"
Copy-Item build\czero\sound\radio\bot\*.wav "$stage\czero\sound\radio\bot\"
Copy-Item build\czero\sound\radio\escaped.wav "$stage\czero\sound\radio\"
Copy-Item installer\MANUAL-INSTALL.txt "$stage\"
Invoke-Checked bin\dubtool.exe @("pack", "dist\CS-Arabic-Dub-v$Version-manual.zip",
    "MANUAL-INSTALL.txt=$stage\MANUAL-INSTALL.txt",
    "cstrike/BotChatter.db=$stage\cstrike\BotChatter.db",
    "cstrike/BotProfile.db=$stage\cstrike\BotProfile.db",
    "cstrike/sound/radio=$stage\cstrike\sound\radio",
    "cstrike/sound/radio/bot=$stage\cstrike\sound\radio\bot",
    "czero/sound/radio=$stage\czero\sound\radio",
    "czero/sound/radio/bot=$stage\czero\sound\radio\bot")

Get-ChildItem dist | Format-Table Name, @{n="MB"; e={[math]::Round($_.Length / 1MB, 1)}}

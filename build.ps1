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
    [string]$RadioVoice = "rPNcQ53R703tTmtue1AT",  # Mazen Lawand - Deep & Professional (MSA)
    [string]$BotVoice   = "rPNcQ53R703tTmtue1AT",  # Mazen Lawand (same squad voice; the game pitch-shifts per bot)
    [string]$Version    = "1.0.0"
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
    "-r:$fw\System.IO.Compression.dll", "tools\dubtool.cs")

if (-not $SkipTts) {
    Write-Host "== radio commands"
    Invoke-Checked bin\dubtool.exe @("tts", "data\radio.tsv", "build\cstrike\sound\radio", $RadioVoice, "--fx", "war", "--speed", "1.1", "--stability", "0.35")
    Invoke-Checked bin\dubtool.exe @("tts", "data\radio_czero.tsv", "build\czero\sound\radio", $RadioVoice, "--fx", "war", "--speed", "1.1", "--stability", "0.35")
    Write-Host "== bot chatter"
    Invoke-Checked bin\dubtool.exe @("tts", "data\bot.tsv", "build\czero\sound\radio\bot", $BotVoice, "--fx", "war", "--speed", "1.1", "--stability", "0.35")
    Invoke-Checked bin\dubtool.exe @("tts", "data\bot_extra.tsv", "build\bot_extra", $BotVoice, "--fx", "war", "--speed", "1.0", "--stability", "0.35")
}

Write-Host "== text + chatter db"
Invoke-Checked bin\dubtool.exe @("shape", "data\titles_ar.txt", "build\titles_ar.txt")
Invoke-Checked bin\dubtool.exe @("chatter", "data\chatter_spec.txt", "build\BotChatter.db")

Write-Host "== payload"
Invoke-Checked bin\dubtool.exe @("pack", "build\payload.zip",
    "radio=build\cstrike\sound\radio",
    "radio_czero=build\czero\sound\radio",
    "bot=build\czero\sound\radio\bot",
    "bot_extra=build\bot_extra",
    "BotChatter.db=build\BotChatter.db",
    "BotProfile.db=data\BotProfile.db",
    "titles_ar.txt=build\titles_ar.txt")

Write-Host "== installer"
$exe = "dist\CS-Arabic-Dub-Setup-v$Version.exe"
$iconArg = @(); if (Test-Path installer\icon.ico) { $iconArg = @("-win32icon:installer\icon.ico") }
Invoke-Checked $csc (@("-nologo", "-optimize", "-target:winexe", "-out:$exe",
    "-win32manifest:installer\app.manifest",
    "-resource:build\payload.zip,payload.zip",
    "-r:$fw\System.IO.Compression.dll", "-r:System.Windows.Forms.dll", "-r:System.Drawing.dll") + $iconArg + @("installer\Setup.cs"))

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

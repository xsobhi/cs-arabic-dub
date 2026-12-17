<div dir="rtl">

# دبلجة عربية لكاونتر سترايك 1.6 و Condition Zero

أصوات عربية بطابع **راديو عسكري** لكل أوامر الراديو وكلام البوتات، وقوائم الراديو (Z / X / C) بالعربي — عشان اللي ما يعرف إنجليزي يفهم كل شيء في اللعبة.

## التحميل والتثبيت

1. حمّل **`CS-Arabic-Dub-Setup-v1.0.0.exe`** من صفحة [Releases](../../releases/latest).
2. أغلق اللعبة وشغّل الملف. سيجد مجلد اللعبة تلقائياً من Steam.
3. اضغط **تثبيت / Install** ثم شغّل اللعبة.

> قد يظهر تحذير من Windows SmartScreen لأن الملف غير موقّع: اضغط **More info ← Run anyway**.
> للإزالة شغّل نفس الملف واضغط **إزالة واسترجاع الأصلي** — كل الملفات الأصلية تُحفظ وتُسترجع كما هي.

## ماذا يتضمن؟

| | |
|---|---|
| 🎙️ **أوامر الراديو** | كل الأوامر (غطّني، علم وينفذ، انطلقوا، قنبلة!…) بصوت عربي بأداء عسكري ومؤثر لاسلكي — CS 1.6 و CZ |
| 🤖 **كلام البوتات** | 480 جملة للبوتات (رصد العدو، القنبلة في موقع بي، أحتاج مساعدة…) |
| 📻 **قوائم Z / X / C** | القوائم ورسائل الدردشة "(راديو)" مكتوبة بالعربي داخل اللعبة |
| 🧑‍✈️ **البوتات في CS 1.6** | في السيرفرات التي فيها بوتات، البوتات تتكلم بالعربي (اللعبة تشغّل الأصوات من جهازك). في Condition Zero البوتات تعمل بدون إنترنت ولكل بوت طبقة صوت مختلفة |

</div>

---

# Arabic Dub for Counter-Strike 1.6 & Condition Zero

Arabic **military-radio** voice lines for every radio command and all bot chatter, plus Arabic radio menus (Z / X / C) — so players who don't speak English understand everything in game.

![Z radio menu in Arabic](docs/radio-menu-z.jpg)
![C radio menu and radio chat in Arabic](docs/radio-menu-c.jpg)

## Install

1. Download **`CS-Arabic-Dub-Setup-v1.0.0.exe`** from [Releases](../../releases/latest).
2. Close the game, run the installer — it finds your Steam Half-Life folder automatically.
3. Click **Install**, start the game.

SmartScreen may warn because the exe isn't code-signed: **More info → Run anyway**.
To remove, run it again and click **Uninstall** — every original file is backed up and restored byte-for-byte.
Prefer copying files yourself? Use the `-manual.zip` from the release (voices only; the menu translation needs the installer).

## What's inside

- **Radio commands** (45 lines, `cstrike/sound/radio`) — used by CS 1.6 and Condition Zero.
- **Bot chatter** (480 lines, `czero/sound/radio/bot`) — every phrase CZ bots say.
- **Arabic Z/X/C menus + radio chat text** — patched into `titles.txt`. GoldSrc can't render right-to-left or join Arabic letters, so the text is pre-shaped (Arabic Presentation Forms) and stored in visual order.
- **Bot voices in CS 1.6** — stock CS 1.6 can't host bots itself (its game DLL has the CZ bot code switched off), but on servers that run bots the client plays the chatter from its *own* `cstrike/sound/radio/bot` files, so with this installed those bots talk Arabic. Offline bots: use Condition Zero, where each bot's `VoicePitch` makes the one voice sound like a whole squad.
  The installer also drops a generated `BotChatter.db` and a 32-bot Arabic-named `BotProfile.db` into `cstrike` (only if you don't have one). Stock 1.6 ignores them; with a bot-enabled game DLL such as ReGameDLL, local 1.6 bots become fully Arabic.

No Valve files are redistributed: the installer patches your own `titles.txt` in place and keeps backups in `Half-Life\_arabic_dub_backup`.

## How it's made

- Voices: [ElevenLabs](https://elevenlabs.io) **Eleven v4** (`eleven_v4`), voice "Mazen Lawand", with per-line acting tags (`[shouting]`, `[urgent]`, `[whispering]`…) — see the 4th column of `data/*.tsv`.
- War-radio processing (`tools/dubtool.cs`): 380–2900 Hz band-pass, mid "honk", overdrive, static bed and a squelch tail; output 16-bit mono 22.05 kHz WAV.
- Every generated line was checked by transcribing it back with ElevenLabs Scribe.

### Build from source

Windows only, nothing to install (uses the built-in .NET Framework compiler):

```powershell
# put your ElevenLabs key in 11labs-key.txt (git-ignored) or $env:ELEVENLABS_API_KEY
powershell -ExecutionPolicy Bypass -File build.ps1
```

Outputs `dist\CS-Arabic-Dub-Setup-v*.exe` and `dist\CS-Arabic-Dub-v*-manual.zip`. Audio is cached in `cache\`, so re-runs only pay for changed lines.
Edit translations in `data/radio.tsv` and `data/bot.tsv`, menu text in `data/titles_ar.txt`.

Silent install for scripting: `Setup.exe /install [/path "...\Half-Life"] [/noradio] [/nomenus] [/nocz] [/nocs16bots]`, `Setup.exe /uninstall`.

---

Counter-Strike is a trademark of Valve Corporation. This is an unofficial fan project, not affiliated with or endorsed by Valve.

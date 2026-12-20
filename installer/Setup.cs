// CS 1.6 / Condition Zero - Arabic Dub installer
// Build: see build.ps1 (csc.exe from .NET Framework 4.x, C# 5)
//
// GUI by default.  Command line (for scripting/testing):
//   Setup.exe /install   [/path "D:\Steam\steamapps\common\Half-Life"] [/noradio] [/nomenus] [/noui] [/nochat] [/nocz] [/nocs16bots]
//   Setup.exe /uninstall [/path "..."]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("CS Arabic Dub Setup")]
[assembly: AssemblyProduct("CS 1.6 & Condition Zero Arabic Dub")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]

namespace CsArabicDub
{
    class Options
    {
        public bool RadioVoices = true;   // cstrike/sound/radio (CS 1.6 + CZ)
        public bool MenuText = true;      // titles.txt Z/X/C menus + radio chat text
        public bool CzBots = true;        // czero/sound/radio/bot
        public bool Cs16Bots = true;      // cstrike/BotChatter.db + cstrike/sound/radio/bot
        public bool Interface = true;     // full Arabic UI (buy menu, scoreboard, HUD, main menu, places) + Noto Kufi Arabic font
        public bool ChatHelper = true;    // ArabicChat.exe: live Arabic typing in the Y/U chat box (starts with Windows)
        public bool Outfits = true;       // extra characters (downloaded from GameBanana) + Arabic character menu for games you host (Metamod-R + AMX Mod X)
        public bool OutfitDownloads = false;   // friends without the dub download the extra characters from the host when they join
    }

    class Installer
    {
        public const string BackupFolder = "_arabic_dub_backup";
        readonly string hl;
        readonly Action<string> log;
        readonly Encoding latin1 = Encoding.GetEncoding(28591);
        readonly Dictionary<string, char> manifest = new Dictionary<string, char>(StringComparer.OrdinalIgnoreCase);

        public Installer(string halfLifeDir, Action<string> logger)
        {
            hl = halfLifeDir;
            log = logger;
        }

        string Backup { get { return Path.Combine(hl, BackupFolder); } }
        string ManifestPath { get { return Path.Combine(Backup, "manifest.txt"); } }
        public bool HasCstrike { get { return Directory.Exists(Path.Combine(hl, "cstrike")); } }
        public bool HasCzero { get { return Directory.Exists(Path.Combine(hl, "czero")); } }
        public bool IsInstalled { get { return File.Exists(ManifestPath); } }

        void LoadManifest()
        {
            manifest.Clear();
            if (!File.Exists(ManifestPath)) return;
            foreach (var l in File.ReadAllLines(ManifestPath))
                if (l.Length > 2) manifest[l.Substring(2)] = l[0];
        }

        void SaveManifest()
        {
            Directory.CreateDirectory(Backup);
            File.WriteAllLines(ManifestPath, manifest.Select(kv => kv.Value + " " + kv.Key).OrderBy(s => s).ToArray());
        }

        // Record + back up the original before we overwrite or create rel.
        void Protect(string rel)
        {
            if (manifest.ContainsKey(rel)) return;
            string target = Path.Combine(hl, rel);
            if (File.Exists(target))
            {
                string b = Path.Combine(Backup, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(b));
                File.Copy(target, b, true);
                manifest[rel] = 'B';
            }
            else manifest[rel] = 'C';
        }

        void WriteFile(string rel, byte[] data)
        {
            Protect(rel);
            string target = Path.Combine(hl, rel);
            // unchanged files are left alone (also avoids failing on files the game keeps open, e.g. fonts)
            if (File.Exists(target) && new FileInfo(target).Length == data.Length && File.ReadAllBytes(target).SequenceEqual(data)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
            File.WriteAllBytes(target, data);
        }

        static byte[] ReadEntry(ZipArchiveEntry e)
        {
            using (var s = e.Open())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        public void Install(Options o)
        {
            if (!HasCstrike && !HasCzero) throw new Exception("No cstrike or czero folder found in " + hl);
            LoadManifest();
            try
            {
            using (var payload = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"))
            using (var zip = new ZipArchive(payload, ZipArchiveMode.Read))
            {
                var entries = zip.Entries.Where(e => e.Name.Length > 0).ToList();
                Func<string, IEnumerable<ZipArchiveEntry>> dir = p => entries.Where(e => e.FullName.StartsWith(p + "/", StringComparison.Ordinal));
                int n;

                if (o.RadioVoices && HasCstrike)
                {
                    n = 0;
                    foreach (var e in dir("radio")) { WriteFile(@"cstrike\sound\radio\" + e.Name, ReadEntry(e)); n++; }
                    log("✔ Radio voices (CS 1.6 + CZ): " + n + " files");
                }
                if (o.RadioVoices && HasCzero)
                {
                    foreach (var e in dir("radio_czero")) WriteFile(@"czero\sound\radio\" + e.Name, ReadEntry(e));
                }
                if (o.CzBots && HasCzero)
                {
                    n = 0;
                    foreach (var e in dir("bot")) { WriteFile(@"czero\sound\radio\bot\" + e.Name, ReadEntry(e)); n++; }
                    log("✔ Condition Zero bot voices: " + n + " files");
                }
                if (o.Cs16Bots && HasCstrike)
                {
                    n = 0;
                    foreach (var e in dir("bot")) { WriteFile(@"cstrike\sound\radio\bot\" + e.Name, ReadEntry(e)); n++; }
                    // non-verbal grunts: prefer CZ originals, else our Arabic ones
                    foreach (var e in dir("bot_extra"))
                    {
                        string czOriginal = Path.Combine(hl, @czeroOriginal(e.Name));
                        byte[] data = File.Exists(czOriginal) ? File.ReadAllBytes(czOriginal) : ReadEntry(e);
                        WriteFile(@"cstrike\sound\radio\bot\" + e.Name, data);
                        n++;
                    }
                    // Stock CS 1.6 can't host bots, but on servers with bots the client plays these
                    // local files, so bots talk Arabic. The .db files below are only read by a
                    // bot-enabled game DLL (e.g. ReGameDLL) and make local 1.6 bots fully Arabic.
                    WriteFile(@"cstrike\BotChatter.db", ReadEntry(zip.GetEntry("BotChatter.db")));
                    log("✔ CS 1.6 bot voices: " + n + " files (servers with bots will talk Arabic)");
                    string prof = Path.Combine(hl, @"cstrike\BotProfile.db");
                    if (!File.Exists(prof) || (manifest.ContainsKey(@"cstrike\BotProfile.db") && manifest[@"cstrike\BotProfile.db"] == 'C'))
                        WriteFile(@"cstrike\BotProfile.db", ReadEntry(zip.GetEntry("BotProfile.db")));
                }
                Dictionary<string, string> loc = null;
                if (o.Interface) loc = ReadLoc(Encoding.UTF8.GetString(ReadEntry(zip.GetEntry("loc_ar.tsv"))));
                if (o.MenuText || o.Interface)
                {
                    // the build writes engine-safe aliases that only the bundled font draws; without it, use the standard forms
                    string titles = Encoding.UTF8.GetString(ReadEntry(zip.GetEntry("titles_ar.txt")));
                    if (!o.Interface) titles = ArabicShaper.FromEngineSafe(titles);
                    var patch = o.MenuText ? ParseTitles(titles) : new Dictionary<string, string[]>();
                    foreach (var mod in new[] { "cstrike", "czero" })
                    {
                        string rel = mod + @"\titles.txt";
                        if (!File.Exists(Path.Combine(hl, rel))) continue;
                        int c = PatchTitles(rel, patch, loc);
                        log("✔ Arabic HUD messages + radio menus in " + mod + ": " + c + " entries");
                    }
                }
                if (o.Interface) InstallInterface(zip, entries, loc);
                if (o.ChatHelper && zip.GetEntry("ArabicChat.exe") != null) InstallChatHelper(ReadEntry(zip.GetEntry("ArabicChat.exe")));
                if (o.Outfits) InstallOutfits(dir("server").ToList(), o.OutfitDownloads);
            }
            }
            finally { SaveManifest(); }   // record every backup even if something failed half-way
            File.WriteAllText(Path.Combine(Backup, "README.txt"),
                "Original files replaced by the CS Arabic Dub are stored here.\r\n" +
                "Run the installer again and press Uninstall to restore them.\r\n");
        }

        // CZ keeps the original grunts (we never overwrite them) - but if a backup exists, use that.
        string czeroOriginal(string name)
        {
            string rel = @"czero\sound\radio\bot\" + name;
            string backed = Path.Combine(BackupFolder, rel);
            return File.Exists(Path.Combine(hl, backed)) ? backed : rel;
        }

        // ---- titles.txt patching: replace whole "Name { ... }" blocks
        static Dictionary<string, string[]> ParseTitles(string text)
        {
            var result = new Dictionary<string, string[]>();
            var lines = text.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string name = lines[i].Trim();
                if (name.Length == 0 || name.StartsWith("//") || name == "{" || name == "}") continue;
                if (i + 1 < lines.Length && lines[i + 1].Trim() == "{")
                {
                    var body = new List<string>();
                    int j = i + 2;
                    while (j < lines.Length && lines[j].Trim() != "}") body.Add(lines[j++]);
                    result[name] = body.ToArray();
                    i = j;
                }
            }
            return result;
        }

        // Blocks without a hand-made replacement are filled from the UI translation
        // (key Cstrike_TitlesTXT_<Block>); its numbered %sN placeholders are mapped onto the
        // block's own printf placeholders (%s, %.2s ...) by number.
        static string[] TitlesFromLoc(string name, string[] original, Dictionary<string, string> loc)
        {
            string v;
            if (loc == null || !loc.TryGetValue("Cstrike_TitlesTXT_" + name, out v) || !HasArabic(v)) return null;
            var ph = Regex.Matches(string.Join("\n", original), @"%[-+ #0-9.]*[sdi]").Cast<Match>().Select(m => m.Value).ToList();
            bool ok = true;
            v = Regex.Replace(v, @"%s(\d)", m => { int k = m.Groups[1].Value[0] - '1'; if (k < ph.Count) return ph[k]; ok = false; return m.Value; });
            if (!ok || Regex.Matches(v, "%").Count != ph.Count) return null;
            return v.Replace("\\\"", "\"").Split(new[] { "\\n" }, StringSplitOptions.None);
        }

        static bool HasArabic(string s) { return s.Any(c => (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFE70' && c <= '\uFEFF')); }

        int PatchTitles(string rel, Dictionary<string, string[]> patch, Dictionary<string, string> loc)
        {
            string path = Path.Combine(hl, rel);
            // Work on the ORIGINAL (backup) when re-installing, so patches never stack.
            Protect(rel);
            string source = manifest[rel] == 'B' ? Path.Combine(Backup, rel) : path;
            string text = latin1.GetString(File.ReadAllBytes(source));
            bool crlf = text.Contains("\r\n");
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            int count = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                string name = lines[i].Trim();
                if (name.Length == 0 || name.StartsWith("//") || name.StartsWith("$")) continue;
                int open = i + 1;
                while (open < lines.Count && lines[open].Trim().Length == 0) open++;
                if (open >= lines.Count || lines[open].Trim() != "{") continue;
                int close = open + 1;
                while (close < lines.Count && lines[close].Trim() != "}") close++;
                if (close >= lines.Count) break;
                string[] repl;
                if (!patch.TryGetValue(name, out repl))
                {
                    repl = TitlesFromLoc(name, lines.GetRange(open + 1, close - open - 1).ToArray(), loc);
                    if (repl == null) { i = close; continue; }
                }
                lines.RemoveRange(open + 1, close - open - 1);
                // store UTF-8 bytes through the latin1 string so untouched parts stay byte-identical
                lines.InsertRange(open + 1, repl.Select(r => latin1.GetString(Encoding.UTF8.GetBytes(r))));
                i = open + 1 + repl.Length;
                count++;
            }
            string outText = string.Join(crlf ? "\r\n" : "\n", lines.ToArray());
            File.SetAttributes(path, FileAttributes.Normal);
            File.WriteAllBytes(path, latin1.GetBytes(outText));
            return count;
        }

        // ---- Arabic interface: VGUI2 localisation files, Noto Kufi Arabic font, scheme fonts
        static Dictionary<string, string> ReadLoc(string tsv)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var line in tsv.Replace("\r\n", "\n").Split('\n'))
            {
                int t = line.IndexOf('\t');
                if (t > 0) d[line.Substring(0, t)] = line.Substring(t + 1);
            }
            return d;
        }

        // Source text for a file we patch: the original from the backup when re-installing.
        string OriginalOf(string rel)
        {
            Protect(rel);
            return manifest[rel] == 'B' ? Path.Combine(Backup, rel) : Path.Combine(hl, rel);
        }

        // a file this installer created earlier (not a backed-up original)
        bool IsOurs(string rel) { char st; return manifest.TryGetValue(rel, out st) && st == 'C'; }

        static string ReadUtf16(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return Encoding.UTF8.GetString(b, 3, b.Length - 3);
            return Encoding.UTF8.GetString(b);
        }

        static byte[] Utf16Bytes(string s) { return new byte[] { 0xFF, 0xFE }.Concat(Encoding.Unicode.GetBytes(s)).ToArray(); }

        // Replace the values of translated keys in a Valve VGUI2 localisation file, keeping every
        // other byte (comments, layout, untranslated keys); optionally append keys it lacks.
        static string MergeLoc(string text, Dictionary<string, string> tr, IEnumerable<string> addKeys, out int replaced, out int added)
        {
            var sb = new StringBuilder(text.Length + 8192);
            var tok = new List<string>();
            var have = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int i = 0, n = text.Length, depth = 0, tokensEnd = -1;
            replaced = 0; added = 0;
            while (i < n)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) { int j = i; while (j < n && char.IsWhiteSpace(text[j])) j++; sb.Append(text, i, j - i); i = j; continue; }
                if (c == '/' && i + 1 < n && text[i + 1] == '/') { int j = text.IndexOf('\n', i); if (j < 0) j = n; sb.Append(text, i, j - i); i = j; continue; }
                if (c == '{') { depth++; tok.Clear(); sb.Append(c); i++; continue; }
                if (c == '}') { depth--; tok.Clear(); if (depth == 1 && tokensEnd < 0) tokensEnd = sb.Length; sb.Append(c); i++; continue; }
                string t;
                if (c == '"')
                {
                    int j = i + 1;
                    while (j < n && text[j] != '"') { if (text[j] == '\\' && j + 1 < n) j++; j++; }
                    j = Math.Min(n, j + 1);
                    t = text.Substring(i, j - i); i = j;
                }
                else
                {
                    int j = i;
                    while (j < n && !char.IsWhiteSpace(text[j]) && text[j] != '"' && text[j] != '{' && text[j] != '}') j++;
                    t = text.Substring(i, j - i); i = j;
                }
                tok.Add(t);
                if (tok.Count == 2)
                {
                    string k = tok[0].Trim('"'), v;
                    tok.Clear();
                    have.Add(k);
                    if (depth == 2 && !k.StartsWith("[") && tr.TryGetValue(k, out v)) { t = "\"" + v + "\""; replaced++; }
                }
                sb.Append(t);
            }
            if (addKeys != null && tokensEnd >= 0)
            {
                var ins = new StringBuilder();
                foreach (var k in addKeys)
                {
                    string v;
                    if (!have.Contains(k) && tr.TryGetValue(k, out v)) { ins.Append("\"" + k + "\"\t\t\"" + v + "\"\r\n"); added++; }
                }
                sb.Insert(tokensEnd, ins.ToString());
            }
            return sb.ToString();
        }

        // Swap the scheme's Latin-only UI fonts for Noto Kufi Arabic (with Noto Sans Latin merged in at build
        // time; bold, antialiased, sized up because its line height includes room for Arabic marks) and
        // register the bundled TTF.
        const string FontFace = "Noto Kufi Arabic";
        static readonly Regex SwapFont = new Regex("^(Verdana|Verdana Bold|Tahoma|Arial|Arial Bold|Trebuchet MS)$", RegexOptions.IgnoreCase);
        static string PatchScheme(string text, string[] fontFiles, out int swapped)
        {
            int count = 0;
            var head = Regex.Match(text, @"(?m)^\s*Fonts\s*$\s*\{");
            if (head.Success)
            {
                int start = head.Index + head.Length, depth = 1, end = start;
                while (end < text.Length && depth > 0) { if (text[end] == '{') depth++; else if (text[end] == '}') depth--; end++; }
                string body = text.Substring(start, end - start);
                body = Regex.Replace(body, @"\{([^{}]*)\}", m =>
                {
                    string blk = m.Groups[1].Value;
                    var nm = Regex.Match(blk, "\"name\"\\s+\"([^\"]+)\"");
                    if (!nm.Success || !SwapFont.IsMatch(nm.Groups[1].Value)) return m.Value;
                    count++;
                    blk = Regex.Replace(blk, "(\"name\"\\s+)\"[^\"]+\"", "${1}\"" + FontFace + "\"");
                    blk = Regex.Replace(blk, "(\"tall\"\\s+)\"(\\d+)\"", mm => mm.Groups[1].Value + "\"" + (int)Math.Round(int.Parse(mm.Groups[2].Value) * 1.25) + "\"");
                    var w = Regex.Match(blk, "\"weight\"\\s+\"(\\d+)\"");
                    if (w.Success) { if (int.Parse(w.Groups[1].Value) < 700) blk = Regex.Replace(blk, "(\"weight\"\\s+)\"\\d+\"", "${1}\"700\""); }
                    else blk = blk.TrimEnd() + "\r\n\t\t\t\t\"weight\"\t\t\"700\"\r\n\t\t\t";
                    if (Regex.IsMatch(blk, "\"antialias\"")) blk = Regex.Replace(blk, "(\"antialias\"\\s+)\"\\d\"", "${1}\"1\"");
                    else blk = blk.TrimEnd() + "\r\n\t\t\t\t\"antialias\"\t\"1\"\r\n\t\t\t";
                    // The engine draws a scheme font only up to U+00FF and asks for everything above it,
                    // all of Arabic, from "Tahoma" with the same flags. As symbol fonts, that request
                    // reaches the bundled symbol-only copy named Tahoma (tools\FontPatch.cs --as),
                    // never the real one: Arabic comes out in the mod's font.
                    if (Regex.IsMatch(blk, "\"symbol\"")) blk = Regex.Replace(blk, "(\"symbol\"\\s+)\"\\d\"", "${1}\"1\"");
                    else blk = blk.TrimEnd() + "\r\n\t\t\t\t\"symbol\"\t\t\"1\"\r\n\t\t\t";
                    return "{" + blk + "}";
                });
                text = text.Substring(0, start) + body + text.Substring(end);
            }
            swapped = count;
            if (count == 0) return text;
            string list = string.Concat(fontFiles.Select((f, k) => "\t\t\"" + (21 + k) + "\"\t\t\"" + f + "\"\r\n").ToArray());
            var cff = Regex.Match(text, @"(?m)^\s*CustomFontFiles\s*$\s*\{");
            if (cff.Success)
            {
                int close = text.IndexOf('}', cff.Index + cff.Length);
                text = text.Substring(0, close) + list + "\t" + text.Substring(close);
            }
            else
            {
                int last = text.LastIndexOf('}');
                text = text.Substring(0, last) + "\tCustomFontFiles\r\n\t{\r\n" + list + "\t}\r\n" + text.Substring(last);
            }
            return text;
        }

        void InstallInterface(ZipArchive zip, List<ZipArchiveEntry> entries, Dictionary<string, string> loc)
        {
            var latin = latin1;
            // 1) font files (OFL), loaded privately by the game through CustomFontFiles; fonts an earlier
            //    version installed (Tajawal) are removed
            var fonts = entries.Where(e => e.FullName.StartsWith("fonts/", StringComparison.Ordinal)).ToList();
            var current = new HashSet<string>(fonts.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
            foreach (var old in manifest.Where(kv => kv.Value == 'C' && Regex.IsMatch(kv.Key, @"^(cstrike|czero)\\resource\\fonts\\[^\\]+$", RegexOptions.IgnoreCase) && !current.Contains(Path.GetFileName(kv.Key))).Select(kv => kv.Key).ToList())
            {
                string p = Path.Combine(hl, old);
                if (File.Exists(p)) File.Delete(p);
                manifest.Remove(old);
            }
            var ttfs = new List<string>();
            foreach (var mod in new[] { "cstrike", "czero" })
            {
                if (!Directory.Exists(Path.Combine(hl, mod))) continue;
                foreach (var e in fonts) WriteFile(mod + @"\resource\fonts\" + e.Name, ReadEntry(e));
            }
            foreach (var e in fonts) if (e.Name.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase)) ttfs.Add("resource/fonts/" + e.Name);
            string[] ttfArr = ttfs.OrderBy(s => s).ToArray();

            // 2) game text: <mod>_<language>.txt for every installed language (keys are the same)
            var czKeys = Encoding.UTF8.GetString(ReadEntry(zip.GetEntry("loc_czero_keys.txt"))).Replace("\r", "").Split('\n').Where(k => k.Length > 0).ToList();
            int total = 0;
            foreach (var mod in new[] { "cstrike", "czero" })
            {
                string rdir = Path.Combine(hl, mod, "resource");
                if (!Directory.Exists(rdir)) continue;
                foreach (var f in Directory.GetFiles(rdir, mod + "_*.txt"))
                {
                    string rel = mod + @"\resource\" + Path.GetFileName(f);
                    int rep, add;
                    string merged = MergeLoc(ReadUtf16(OriginalOf(rel)), loc, mod == "cstrike" ? czKeys : null, out rep, out add);
                    WriteFile(rel, Utf16Bytes(merged));
                    total += rep + add;
                }
            }
            // 3) main menu / options / base HUD strings: per-mod copies of valve's files, so Half-Life itself stays English
            if (Directory.Exists(Path.Combine(hl, "cstrike")))
            {
                foreach (var pattern in new[] { "gameui_*.txt", "valve_*.txt" })
                    foreach (var f in Directory.GetFiles(Path.Combine(hl, @"valve\resource"), pattern))
                    {
                        string rel = @"cstrike\resource\" + Path.GetFileName(f);
                        string src = IsOurs(rel) || !File.Exists(Path.Combine(hl, rel)) ? f : OriginalOf(rel);
                        int rep, add;
                        string merged = MergeLoc(ReadUtf16(src), loc, null, out rep, out add);
                        WriteFile(rel, Utf16Bytes(merged));
                        total += rep;
                    }
            }
            log("✔ Arabic game interface: " + total + " strings (buy menu, scoreboard, HUD, main menu, places)");

            // 4) fonts: client + engine schemes, CZ career/tutor schemes
            int swappedTotal = 0;
            var schemes = new List<string[]>
            {
                new[] { @"cstrike\resource\ClientScheme.res", null },
                new[] { @"cstrike\resource\TrackerScheme.res", @"valve\resource\TrackerScheme.res" },
            };
            foreach (var s in new[] { "CareerScheme.res", "CareerBoxScheme.res", "CareerClientScheme.res", "TutorScheme.res" })
                schemes.Add(new[] { @"czero\resource\" + s, null });
            foreach (var s in schemes)
            {
                string rel = s[0];
                string src = File.Exists(Path.Combine(hl, rel)) && !IsOurs(rel) ? OriginalOf(rel) : (s[1] != null && File.Exists(Path.Combine(hl, s[1])) ? Path.Combine(hl, s[1]) : null);
                if (src == null) continue;
                int sw;
                string patched = PatchScheme(latin.GetString(File.ReadAllBytes(src)), ttfArr, out sw);
                if (sw == 0) continue;
                WriteFile(rel, latin.GetBytes(patched));
                swappedTotal += sw;
            }
            log("✔ " + FontFace + " font: " + swappedTotal + " UI fonts switched (sharp, bold, Arabic-ready)");

            // 5) right-to-left menus: right-align every text control in the team / class / buy menus,
            //    and swap the label | value columns of the class and weapon info panels
            int layouts = 0;
            var menuRes = new Regex(@"^(Teammenu|Classmenu_\w+|MainBuyMenu|BuyMenu|Buy(Pistols|Shotguns|SubMachineguns|Rifles|Machineguns|Equipment)\w*)\.res$", RegexOptions.IgnoreCase);
            foreach (var mod in new[] { "cstrike", "czero" })
            {
                var rels = new List<string>();
                string ui = Path.Combine(hl, mod, @"resource\UI");
                if (Directory.Exists(ui))
                    foreach (var f in Directory.GetFiles(ui, "*.res")) if (menuRes.IsMatch(Path.GetFileName(f))) rels.Add(mod + @"\resource\UI\" + Path.GetFileName(f));
                string cl = Path.Combine(hl, mod, "classes");
                if (Directory.Exists(cl))
                    foreach (var f in Directory.GetFiles(cl, "*.res")) rels.Add(mod + @"\classes\" + Path.GetFileName(f));
                foreach (var rel in rels)
                {
                    int n;
                    string patched = PatchRes(latin.GetString(File.ReadAllBytes(OriginalOf(rel))), rel.Contains(@"\classes\"), out n);
                    if (n == 0) continue;
                    WriteFile(rel, latin.GetBytes(patched));
                    layouts++;
                }
            }
            log("✔ Right-to-left menus: titles, descriptions and weapon stats right-aligned (" + layouts + " layouts)");
        }

        // Right-align text controls (blocks with a labelText); with mirror, also flip their x inside the panel.
        static string PatchRes(string text, bool mirror, out int changed)
        {
            var block = new Regex("\\{([^{}]*)\\}");
            var num = new Func<string, string, int>((body, key) =>
            {
                var m = Regex.Match(body, "\"" + key + "\"\\s+\"(-?\\d+)\"", RegexOptions.IgnoreCase);
                return m.Success ? int.Parse(m.Groups[1].Value) : int.MinValue;
            });
            int width = 0;
            if (mirror)
                foreach (Match m in block.Matches(text))
                {
                    int x = num(m.Groups[1].Value, "xpos"), w = num(m.Groups[1].Value, "wide");
                    if (x != int.MinValue && w != int.MinValue) width = Math.Max(width, x + w);
                }
            int n = 0;
            string result = block.Replace(text, m =>
            {
                string body = m.Groups[1].Value;
                if (body.IndexOf("\"labelText\"", StringComparison.OrdinalIgnoreCase) < 0) return m.Value;
                // buttons keep their layout: the game draws the menu number only when it leads the text
                if (Regex.IsMatch(body, "\"ControlName\"\\s+\"\\w*Button\"", RegexOptions.IgnoreCase)) return m.Value;
                string nb = Regex.Replace(body, "(\"textAlignment\"\\s+\")(north-|south-)?west\"", mm => mm.Groups[1].Value + mm.Groups[2].Value + "east\"", RegexOptions.IgnoreCase);
                if (mirror && width > 0)
                {
                    int x = num(body, "xpos"), w = num(body, "wide");
                    if (x != int.MinValue && w != int.MinValue && w < width)
                        nb = Regex.Replace(nb, "(\"xpos\"\\s+\")-?\\d+\"", mm => mm.Groups[1].Value + (width - x - w) + "\"", RegexOptions.IgnoreCase);
                }
                if (nb != body) n++;
                return "{" + nb + "}";
            });
            changed = n;
            return result;
        }

        // ---- extra outfits: community player models downloaded from GameBanana on this PC (tools\Outfits.cs),
        //      and Metamod-R + AMX Mod X with ar_outfits.amxx, which puts them in the character menu when
        //      this PC hosts a game. Friends see them when they have the dub installed too.
        const string OurMetamod = @"addons\metamod\metamod.dll";
        const string LogsMarker = @"addons\amxmodx\logs\cs-arabic-dub.txt";
        static readonly Regex GameDll = new Regex("^(gamedll\\s+\")([^\"]*)(\")", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        static readonly Regex OutfitModel = new Regex(@"^(cstrike|czero)\\models\\player\\(ar_[^\\]+)\\", RegexOptions.IgnoreCase);

        void InstallOutfits(List<ZipArchiveEntry> server, bool downloads)
        {
            var mods = new[] { "cstrike", "czero" }.Where(m => Directory.Exists(Path.Combine(hl, m))).ToList();
            if (mods.Count == 0) return;

            // outfits an earlier version installed that are no longer in the list
            foreach (var key in manifest.Keys.ToList())
            {
                var m = OutfitModel.Match(key);
                if (!m.Success || manifest[key] != 'C' || Outfits.Known(m.Groups[2].Value)) continue;
                string f = Path.Combine(hl, key);
                if (File.Exists(f)) File.Delete(f);
                manifest.Remove(key);
                PruneEmpty(Path.GetDirectoryName(f));
            }

            log("• Extra outfits: downloading " + Outfits.List.Length + " characters from GameBanana...");
            string work = Path.Combine(Path.GetTempPath(), "cs_arabic_dub_outfits");
            Dictionary<string, byte[]> models;
            try { models = Outfits.Fetch(work, log); }
            finally { try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch { } }
            if (models.Count == 0) log("• The GameBanana characters were skipped: nothing could be downloaded (no internet?). Run the installer again later.");

            foreach (var mod in mods)
            {
                foreach (var kv in models)
                    WriteFile(Path.Combine(mod, "models", "player", kv.Key, kv.Key + ".mdl"), kv.Value);
                // the other game's version of the stock characters, from this PC's own install
                int classics = 0;
                foreach (var c in Outfits.Classics.Where(c => c.ToMod == mod))
                {
                    string src = Path.Combine(hl, c.FromMod, "models", "player", c.Model, c.Model + ".mdl");
                    byte[] data = File.Exists(src) ? Outfits.FromStock(src, c.Name) : null;
                    if (data == null) continue;
                    WriteFile(Path.Combine(mod, "models", "player", c.Name, c.Name + ".mdl"), data);
                    classics++;
                }
                if (server.Count == 0 || models.Count + classics == 0) continue;

                // the menu needs the game DLL loaded through Metamod; leave someone else's setup alone
                string lib = mod + @"\liblist.gam";
                string libPath = Path.Combine(hl, lib);
                if (!File.Exists(libPath)) continue;
                string text = latin1.GetString(File.ReadAllBytes(libPath));
                var g = GameDll.Match(text);
                string current = g.Success ? g.Groups[2].Value.Replace('/', '\\') : "";
                bool ours = current.Equals(OurMetamod, StringComparison.OrdinalIgnoreCase) && IsOurs(mod + @"\" + OurMetamod);
                if (!ours && !current.Equals(@"dlls\mp.dll", StringComparison.OrdinalIgnoreCase))
                {
                    log("• " + mod + ": " + (models.Count + classics) + " outfit models added; your own Metamod setup (" + current + ") was left alone - add ar_outfits.amxx to it to get the menu");
                    continue;
                }
                foreach (var e in server)
                    WriteFile(mod + @"\" + e.FullName.Substring("server/".Length).Replace('/', '\\'), ReadEntry(e));
                WriteFile(mod + @"\addons\amxmodx\configs\ar_outfits.ini", Encoding.ASCII.GetBytes(OutfitIni(downloads)));
                if (!Directory.Exists(Path.Combine(hl, mod, @"addons\amxmodx\logs")))
                    WriteFile(mod + @"\" + LogsMarker, Encoding.ASCII.GetBytes("AMX Mod X logs for the CS Arabic Dub outfit menu; removed on uninstall.\r\n"));
                if (!ours)
                {
                    Protect(lib);
                    File.WriteAllBytes(libPath, latin1.GetBytes(GameDll.Replace(text, "${1}" + OurMetamod + "${3}", 1)));
                }
                int t = Outfits.List.Count(o => o.Team == "T" && models.ContainsKey(o.Name)), ct = models.Count - t;
                log("✔ Extra outfits in " + mod + ": " + t + " new terrorists + " + ct + " new counter-terrorists" +
                    (classics > 0 ? " + the " + classics + (mod == "czero" ? " CS 1.6" : " Condition Zero") + " versions of the standard characters" : "") +
                    " in the character menu when you host (/zi in chat to change)" +
                    (downloads ? "; friends without the dub download them when they join" : "; friends see them when they have the dub too"));
            }
        }

        // read by ar_outfits.amxx when a map starts
        static string OutfitIni(bool downloads)
        {
            return "; CS Arabic Dub - extra characters (ar_outfits.amxx), read when a map starts.\r\n" +
                   "; download 0: players who have the characters (the dub installed) see them; the rest see the stock characters.\r\n" +
                   "; download 1: everyone who joins your game downloads them first (about 50 MB, a slower first join).\r\n" +
                   "; The installer writes this file: run it again to change the setting.\r\n" +
                   "download " + (downloads ? "1" : "0") + "\r\n";
        }

        // folders the outfits leave behind: AMX Mod X logs, then any folder left empty
        // files AMX Mod X writes itself while running (removed only where the installer put AMX Mod X)
        static readonly string[] AmxxRuntimeFiles = { @"addons\amxmodx\configs\cmdaccess.ini", @"addons\amxmodx\data\vault.ini" };

        void RemoveOutfitLeftovers(IEnumerable<string> mods, IEnumerable<string> logMods, IEnumerable<string> amxxMods)
        {
            foreach (var mod in amxxMods)
                foreach (var f in AmxxRuntimeFiles)
                {
                    string p = Path.Combine(hl, mod, f);
                    if (File.Exists(p)) File.Delete(p);
                }
            foreach (var mod in logMods)
            {
                string logs = Path.Combine(hl, mod, @"addons\amxmodx\logs");
                if (Directory.Exists(logs)) Directory.Delete(logs, true);
            }
            foreach (var mod in mods)
            {
                PruneEmpty(Path.Combine(hl, mod, "addons"));
                string players = Path.Combine(hl, mod, "models", "player");
                if (Directory.Exists(players))
                    foreach (var d in Directory.GetDirectories(players, "ar_*")) PruneEmpty(d);
            }
        }

        static void PruneEmpty(string dir)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var d in Directory.GetDirectories(dir)) PruneEmpty(d);
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }

        // ---- Arabic chat typing helper
        const string ChatRel = @"cs_arabic_chat\ArabicChat.exe";

        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        static void StopChatHelper()
        {
            foreach (var p in Process.GetProcessesByName("ArabicChat")) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
        }

        void InstallChatHelper(byte[] exe)
        {
            StopChatHelper();
            WriteFile(ChatRel, exe);
            string path = Path.Combine(hl, ChatRel);
            string cmd = "\"" + path + "\" \"" + hl.TrimEnd('\\') + "\"";
            using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue("CsArabicChat", cmd);
            try { Process.Start(new ProcessStartInfo(path, "\"" + hl.TrimEnd('\\') + "\"") { UseShellExecute = false }); } catch { }
            log("✔ Arabic chat typing (Y / U): helper running, starts with Windows (tray icon)");
        }

        public void Uninstall()
        {
            LoadManifest();
            StopChatHelper();
            using (var k = Registry.CurrentUser.OpenSubKey(RunKey, true)) if (k != null && k.GetValue("CsArabicChat") != null) k.DeleteValue("CsArabicChat");
            if (manifest.Count == 0) { log("Nothing to uninstall (no backup found)."); return; }
            var mods = new[] { "cstrike", "czero" };
            var outfitLogs = mods.Where(mod => IsOurs(mod + @"\" + LogsMarker)).ToList();
            var outfitAmxx = mods.Where(mod => IsOurs(mod + @"\addons\amxmodx\dlls\amxmodx_mm.dll")).ToList();
            int restored = 0, removed = 0;
            foreach (var kv in manifest)
            {
                string target = Path.Combine(hl, kv.Key);
                if (kv.Value == 'B')
                {
                    string b = Path.Combine(Backup, kv.Key);
                    if (File.Exists(b))
                    {
                        if (File.Exists(target)) File.SetAttributes(target, FileAttributes.Normal);
                        File.Copy(b, target, true);
                        restored++;
                    }
                }
                else if (File.Exists(target)) { File.Delete(target); removed++; }
            }
            foreach (var d in new[] { @"cstrike\sound\radio\bot", @"cstrike\resource\fonts", @"czero\resource\fonts", @"cs_arabic_chat" })
            {
                string full = Path.Combine(hl, d);
                if (Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any()) Directory.Delete(full);
            }
            RemoveOutfitLeftovers(mods, outfitLogs, outfitAmxx);
            Directory.Delete(Backup, true);
            log("✔ Restored " + restored + " original files, removed " + removed + " added files.");
        }

        // ---- Steam detection
        public static List<string> FindHalfLifeDirs()
        {
            var libs = new List<string>();
            foreach (var key in new[] { @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath",
                                        @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath",
                                        @"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam|InstallPath" })
            {
                var p = key.Split('|');
                try
                {
                    var v = Registry.GetValue(p[0], p[1], null) as string;
                    if (!string.IsNullOrEmpty(v)) libs.Add(v.Replace('/', '\\'));
                }
                catch { }
            }
            libs.Add(@"C:\Program Files (x86)\Steam");
            foreach (var steam in libs.ToArray())
            {
                try
                {
                    string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                    if (!File.Exists(vdf)) continue;
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                        libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                }
                catch { }
            }
            var found = new List<string>();
            foreach (var lib in libs)
            {
                string dir = Path.Combine(lib, @"steamapps\common\Half-Life");
                try
                {
                    if (File.Exists(Path.Combine(dir, "hl.exe")) &&
                        !found.Any(f => string.Equals(Path.GetFullPath(f), Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)))
                        found.Add(dir);
                }
                catch { }
            }
            return found;
        }

        public static bool GameRunning()
        {
            return Process.GetProcessesByName("hl").Length > 0;
        }
    }

    class MainForm : Form
    {
        TextBox pathBox, logBox;
        Label status;
        CheckBox cbRadio, cbMenus, cbUi, cbChat, cbCz, cbCs16, cbOutfits, cbFriends;
        const int W = 920, H = 632;    // client size: wide enough for the longest option line
        Button install, uninstall, browse;

        public MainForm()
        {
            Text = "CS 1.6 & Condition Zero — Arabic Dub  |  دبلجة عربية";
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(W, H);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var title = new Label
            {
                Text = "كاونتر سترايك بالعربي: أصوات وواجهة\nCounter-Strike in Arabic: voices & interface",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                AutoSize = false, UseMnemonic = false, Location = new Point(16, 12), Size = new Size(W - 30, 64),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(title);

            Controls.Add(new Label { Text = "مجلد Half-Life  /  Half-Life folder:", Location = new Point(16, 86), AutoSize = true });
            pathBox = new TextBox { Location = new Point(16, 112), Width = W - 130 };
            pathBox.TextChanged += (s, e) => Refresh_();
            Controls.Add(pathBox);
            browse = new Button { Text = "...", Location = new Point(W - 106, 110), Size = new Size(90, 30) };
            browse.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Select the Half-Life folder (contains hl.exe) — اختر مجلد Half-Life" })
                    if (d.ShowDialog(this) == DialogResult.OK) pathBox.Text = d.SelectedPath;
            };
            Controls.Add(browse);
            status = new Label { Location = new Point(16, 146), Size = new Size(W - 30, 24), ForeColor = Color.DimGray };
            Controls.Add(status);

            int y = 176;
            cbRadio = AddCheck("أصوات أوامر الراديو بالعربي (Z / X / C)  —  Arabic radio command voices", ref y);
            cbMenus = AddCheck("قوائم الراديو ورسائل الدردشة بالعربي  —  Arabic radio menus & chat text", ref y);
            cbUi = AddCheck("واجهة اللعبة كاملة بالعربي + خط نوتو كوفي (الشراء، النتائج، الأماكن، القائمة)  —  Full Arabic game interface + Noto Kufi font", ref y);
            cbChat = AddCheck("الكتابة بالعربي في الدردشة (Y / U) — برنامج صغير يعمل مع ويندوز  —  Arabic typing in chat (small helper, starts with Windows)", ref y);
            cbCz = AddCheck("أصوات البوتات بالعربي في Condition Zero  —  Arabic bot voices in CZ", ref y);
            cbCs16 = AddCheck("أصوات البوتات بالعربي في CS 1.6 (سيرفرات البوتات)  —  Arabic bot voices in CS 1.6 servers", ref y);
            cbOutfits = AddCheck("شخصيات إضافية لكل فريق عند استضافة اللعب (تُنزَّل من GameBanana)  —  Extra characters for both teams when you host", ref y);
            cbFriends = AddCheck("أصدقاؤك بدون التعريب يحمّلون الشخصيات عند الدخول (حوالي 50 ميجا)  —  Friends without the dub download them when they join (~50 MB)", ref y);
            cbFriends.Left = 44; cbFriends.Checked = false;
            cbOutfits.CheckedChanged += (s, e) => cbFriends.Enabled = cbOutfits.Checked;

            install = new Button { Text = "تثبيت  /  Install", Location = new Point(16, y + 8), Size = new Size((W - 40) / 2, 44), Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            install.Click += (s, e) => Run(true);
            Controls.Add(install);
            uninstall = new Button { Text = "إزالة واسترجاع الأصلي  /  Uninstall", Location = new Point(24 + (W - 40) / 2, y + 8), Size = new Size((W - 40) / 2, 44) };
            uninstall.Click += (s, e) => Run(false);
            Controls.Add(uninstall);

            logBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(16, y + 62), Size = new Size(W - 32, H - (y + 62) - 12), BackColor = Color.White };
            Controls.Add(logBox);

            var dirs = Installer.FindHalfLifeDirs();
            if (dirs.Count > 0) pathBox.Text = dirs[0];
            else Log("لم يتم العثور على اللعبة تلقائياً، اختر المجلد يدوياً.  Game not found automatically — please browse to your Half-Life folder.");
            Refresh_();
        }

        CheckBox AddCheck(string text, ref int y)
        {
            var c = new CheckBox { Text = text, UseMnemonic = false, Checked = true, Location = new Point(20, y), AutoSize = true };
            Controls.Add(c);
            y += 32;
            return c;
        }

        void Refresh_()
        {
            string p = pathBox.Text.Trim();
            bool cs = Directory.Exists(Path.Combine(p, "cstrike")), cz = Directory.Exists(Path.Combine(p, "czero"));
            cbCz.Enabled = cz;
            cbCs16.Enabled = cs;
            cbRadio.Enabled = cs;
            string installed = Directory.Exists(Path.Combine(p, Installer.BackupFolder)) ? "   •   مثبّت / installed" : "";
            status.Text = (cs ? "✔ CS 1.6" : "✘ CS 1.6") + "     " + (cz ? "✔ Condition Zero" : "✘ Condition Zero") + installed;
            install.Enabled = cs || cz;
        }

        void Log(string s) { logBox.AppendText(s + Environment.NewLine); }

        void Run(bool doInstall)
        {
            if (Installer.GameRunning())
            {
                MessageBox.Show(this, "أغلق اللعبة أولاً.\nPlease close Counter-Strike first.", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            UseWaitCursor = true;
            install.Enabled = uninstall.Enabled = false;
            try
            {
                var inst = new Installer(pathBox.Text.Trim(), Log);
                if (doInstall)
                {
                    inst.Install(new Options { RadioVoices = cbRadio.Checked && cbRadio.Enabled, MenuText = cbMenus.Checked, Interface = cbUi.Checked, ChatHelper = cbChat.Checked, CzBots = cbCz.Checked && cbCz.Enabled, Cs16Bots = cbCs16.Checked && cbCs16.Enabled, Outfits = cbOutfits.Checked, OutfitDownloads = cbFriends.Checked && cbOutfits.Checked });
                    Log("");
                    Log("تم التثبيت بنجاح! شغّل اللعبة واستمتع.  Done! Start the game and enjoy.");
                    Log("ملاحظة: إذا قمت بـ Verify Integrity في Steam ستعود الملفات الأصلية — شغّل المثبّت من جديد.");
                }
                else
                {
                    inst.Uninstall();
                    Log("تمت إزالة الدبلجة واسترجاع الملفات الأصلية.  Arabic dub removed, originals restored.");
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                Log("ERROR: " + ex.Message);
                MessageBox.Show(this, "لا توجد صلاحية للكتابة. شغّل المثبّت كمسؤول (Run as administrator).\nNo write permission — run the installer as administrator.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (Exception ex)
            {
                Log("ERROR: " + ex.Message);
            }
            finally
            {
                UseWaitCursor = false;
                install.Enabled = uninstall.Enabled = true;
                Refresh_();
            }
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            var a = new HashSet<string>(args.Select(x => x.ToLowerInvariant()));
            if (a.Contains("/install") || a.Contains("/uninstall"))
            {
                string logPath = Path.Combine(Path.GetTempPath(), "cs_arabic_dub_setup.log");
                var sb = new StringBuilder();
                Action<string> log = s => sb.AppendLine(s);
                int rc = 0;
                try
                {
                    string path = null;
                    for (int i = 0; i < args.Length - 1; i++) if (args[i].ToLowerInvariant() == "/path") path = args[i + 1];
                    if (path == null) { var d = Installer.FindHalfLifeDirs(); if (d.Count == 0) throw new Exception("Half-Life folder not found, use /path"); path = d[0]; }
                    log("Half-Life: " + path);
                    if (Installer.GameRunning() && !a.Contains("/force")) throw new Exception("Close Counter-Strike first (hl.exe is running) - or pass /force");
                    var inst = new Installer(path, log);
                    if (a.Contains("/install"))
                        inst.Install(new Options { RadioVoices = !a.Contains("/noradio"), MenuText = !a.Contains("/nomenus"), Interface = !a.Contains("/noui"), ChatHelper = !a.Contains("/nochat"), CzBots = !a.Contains("/nocz"), Cs16Bots = !a.Contains("/nocs16bots"), Outfits = !a.Contains("/nooutfits"), OutfitDownloads = a.Contains("/friendsdownload") });
                    else inst.Uninstall();
                    log("OK");
                }
                catch (Exception ex) { log("ERROR: " + ex); rc = 1; }
                File.WriteAllText(logPath, sb.ToString(), Encoding.UTF8);
                return rc;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }
    }
}

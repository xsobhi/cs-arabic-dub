// CS 1.6 / Condition Zero - Arabic Dub installer
// Build: see build.ps1 (csc.exe from .NET Framework 4.x, C# 5)
//
// GUI by default.  Command line (for scripting/testing):
//   Setup.exe /install   [/path "D:\Steam\steamapps\common\Half-Life"] [/noradio] [/nomenus] [/nocz] [/nocs16bots]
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
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace CsArabicDub
{
    class Options
    {
        public bool RadioVoices = true;   // cstrike/sound/radio (CS 1.6 + CZ)
        public bool MenuText = true;      // titles.txt Z/X/C menus + radio chat text
        public bool CzBots = true;        // czero/sound/radio/bot
        public bool Cs16Bots = true;      // cstrike/BotChatter.db + cstrike/sound/radio/bot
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
                if (o.MenuText)
                {
                    var patch = ParseTitles(Encoding.UTF8.GetString(ReadEntry(zip.GetEntry("titles_ar.txt"))));
                    foreach (var mod in new[] { "cstrike", "czero" })
                    {
                        string rel = mod + @"\titles.txt";
                        if (!File.Exists(Path.Combine(hl, rel))) continue;
                        int c = PatchTitles(rel, patch);
                        log("✔ Arabic radio menus + messages in " + mod + ": " + c + " entries");
                    }
                }
            }
            SaveManifest();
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

        int PatchTitles(string rel, Dictionary<string, string[]> patch)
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
                string[] repl;
                if (!patch.TryGetValue(name, out repl)) continue;
                int open = i + 1;
                while (open < lines.Count && lines[open].Trim().Length == 0) open++;
                if (open >= lines.Count || lines[open].Trim() != "{") continue;
                int close = open + 1;
                while (close < lines.Count && lines[close].Trim() != "}") close++;
                if (close >= lines.Count) break;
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

        public void Uninstall()
        {
            LoadManifest();
            if (manifest.Count == 0) { log("Nothing to uninstall (no backup found)."); return; }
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
            foreach (var d in new[] { @"cstrike\sound\radio\bot" })
            {
                string full = Path.Combine(hl, d);
                if (Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any()) Directory.Delete(full);
            }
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
        CheckBox cbRadio, cbMenus, cbCz, cbCs16;
        Button install, uninstall, browse;

        public MainForm()
        {
            Text = "CS 1.6 & Condition Zero — Arabic Dub  |  دبلجة عربية";
            Font = new Font("Segoe UI", 10f);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(720, 560);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var title = new Label
            {
                Text = "دبلجة عربية لأوامر الراديو والبوتات\nArabic voices for radio commands & bots",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                AutoSize = false, Location = new Point(16, 12), Size = new Size(690, 64),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(title);

            Controls.Add(new Label { Text = "مجلد Half-Life  /  Half-Life folder:", Location = new Point(16, 86), AutoSize = true });
            pathBox = new TextBox { Location = new Point(16, 112), Width = 590 };
            pathBox.TextChanged += (s, e) => Refresh_();
            Controls.Add(pathBox);
            browse = new Button { Text = "...", Location = new Point(614, 110), Size = new Size(90, 30) };
            browse.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Select the Half-Life folder (contains hl.exe) — اختر مجلد Half-Life" })
                    if (d.ShowDialog(this) == DialogResult.OK) pathBox.Text = d.SelectedPath;
            };
            Controls.Add(browse);
            status = new Label { Location = new Point(16, 146), Size = new Size(690, 24), ForeColor = Color.DimGray };
            Controls.Add(status);

            int y = 176;
            cbRadio = AddCheck("أصوات أوامر الراديو بالعربي (Z / X / C)  —  Arabic radio command voices", ref y);
            cbMenus = AddCheck("قوائم الراديو ورسائل الدردشة بالعربي  —  Arabic radio menus & chat text", ref y);
            cbCz = AddCheck("أصوات البوتات بالعربي في Condition Zero  —  Arabic bot voices in CZ", ref y);
            cbCs16 = AddCheck("أصوات البوتات بالعربي في CS 1.6 (سيرفرات البوتات)  —  Arabic bot voices in CS 1.6 servers", ref y);

            install = new Button { Text = "تثبيت  /  Install", Location = new Point(16, y + 8), Size = new Size(340, 44), Font = new Font("Segoe UI", 11f, FontStyle.Bold) };
            install.Click += (s, e) => Run(true);
            Controls.Add(install);
            uninstall = new Button { Text = "إزالة واسترجاع الأصلي  /  Uninstall", Location = new Point(364, y + 8), Size = new Size(340, 44) };
            uninstall.Click += (s, e) => Run(false);
            Controls.Add(uninstall);

            logBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Location = new Point(16, y + 62), Size = new Size(688, 560 - (y + 62) - 12), BackColor = Color.White };
            Controls.Add(logBox);

            var dirs = Installer.FindHalfLifeDirs();
            if (dirs.Count > 0) pathBox.Text = dirs[0];
            else Log("لم يتم العثور على اللعبة تلقائياً، اختر المجلد يدوياً.  Game not found automatically — please browse to your Half-Life folder.");
            Refresh_();
        }

        CheckBox AddCheck(string text, ref int y)
        {
            var c = new CheckBox { Text = text, Checked = true, Location = new Point(20, y), AutoSize = true };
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
                    inst.Install(new Options { RadioVoices = cbRadio.Checked && cbRadio.Enabled, MenuText = cbMenus.Checked, CzBots = cbCz.Checked && cbCz.Enabled, Cs16Bots = cbCs16.Checked && cbCs16.Enabled });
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
                    var inst = new Installer(path, log);
                    if (a.Contains("/install"))
                        inst.Install(new Options { RadioVoices = !a.Contains("/noradio"), MenuText = !a.Contains("/nomenus"), CzBots = !a.Contains("/nocz"), Cs16Bots = !a.Contains("/nocs16bots") });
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

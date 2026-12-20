// Extra characters ("outfits") for games the player hosts: community-made player models from GameBanana.
// Nothing of theirs is shipped: the installer downloads each pack from GameBanana on the player's PC,
// checks it against the SHA-256 pinned below, takes the one model it needs and writes it as
// models/player/ar_<name>/ar_<name>.mdl, with any separate texture file (xxxT.mdl) merged in so each
// outfit is one file. Picked for: real new models (not recolours), the stock 111-animation order (so
// they animate correctly in CS 1.6 and Condition Zero) and no real armed group's insignia or name.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

public static class Outfits
{
    public class Pack
    {
        public string Id, Title, Author, Url, Sha256;
        public Pack(string id, string title, string author, string url, string sha)
        { Id = id; Title = title; Author = author; Url = url; Sha256 = sha; }
        public string Page { get { return "https://gamebanana.com/mods/" + Id; } }
    }

    public class Outfit
    {
        public string Name, Team, Arabic, English, PackId, Main, Tex, Base;
        public Outfit(string name, string team, string ar, string en, string pack, string main, string tex, string bas)
        { Name = name; Team = team; Arabic = ar; English = en; PackId = pack; Main = main; Tex = tex; Base = bas; }
    }

    public static readonly Pack[] Packs =
    {
        new Pack("627356", "Middle-East Extremists Pack with new anims", "Djiesse (models), LexonFlipao (animations), Felix8, OffTheVoid",
                 "https://gamebanana.com/dl/1544447", "ea8b2793a60793099216388a6ab770012aef34d90bfa895a83e09e6d76a9a09d"),
        new Pack("228455", "Arab Guerilla", "DeFraGGG, Laca, Shiban, Killing In the Name, Valve",
                 "https://gamebanana.com/dl/227838", "917df32ded2c82ca1bf5ae48525eab29c72024da42c333098701e68dcc6b5a05"),
        new Pack("225652", "CS GO Elite Crew - new models", "RoOTns (port), Valve (original models)",
                 "https://gamebanana.com/dl/368572", "40fb44b051cb6b7ffb49e3740681b0839c1883699f0e4678f3f29965b7697ad6"),
        new Pack("225632", "Shiban's Extremists", "Shiban",
                 "https://gamebanana.com/dl/221936", "14a2ebac92f5c2c7761cfb8dbb92d948f06478fcb000a735fecb44a7e3b6e1ee"),
        new Pack("228643", "algerian B.R.I special forces", "Te9chira (texture), unknown original authors",
                 "https://gamebanana.com/dl/406163", "44faa66acb05b0013c041b10e8e001c306479011d7ec11046be9a9a6f3f1d3bd"),
        new Pack("228470", "Lebanese State Security replace gign", "CounterStrikeModder961",
                 "https://gamebanana.com/dl/511350", "eb3a82688a62f5493513f51bf9b5bdf46cf62d6b706ee3c48a70482c9b5fea04"),
        new Pack("228630", "BF2 Special ops (Desert camo)", "Teh Legg and others",
                 "https://gamebanana.com/dl/241168", "8fc32a1946c1c9f10a84926c9983027665f6f2820e013221c00debf3311fc297"),
        new Pack("225680", "Fighters in multicam", "nexomul, zulmargera87",
                 "https://gamebanana.com/dl/196416", "0195262c866e9e5e7880cfabe035e33250eab7e6d48652cf08a9def364bd8370"),
    };

    const string ME = "cstrike/models/player/", EC = "NEW_LEET/cstrike/models/player/", SE = "ShibanExtremists/models/player/";

    // Base = the stock character whose class the outfit joins as (CS and CZ have all of them)
    public static readonly Outfit[] List =
    {
        new Outfit("ar_t_keffiyeh", "T",  "ملثم بالكوفية",   "Keffiyeh fighter", "627356", ME + "terror/terror.mdl",     null, "terror"),
        new Outfit("ar_t_sniper",   "T",  "قناص الصحراء",    "Desert sniper",    "627356", ME + "arctic/arctic.mdl",     null, "arctic"),
        new Outfit("ar_t_commando", "T",  "كوماندوز الصحراء", "Desert commando",  "627356", ME + "guerilla/guerilla.mdl", null, "guerilla"),
        new Outfit("ar_t_vest",     "T",  "مقاتل بسترة",     "Vest fighter",     "627356", ME + "leet/leet.mdl",         null, "leet"),
        new Outfit("ar_t_turban",   "T",  "مقاتل بعمامة",    "Turban fighter",   "228455", "Guerilla.mdl", "GuerillaT.mdl", "guerilla"),
        new Outfit("ar_t_shemagh",  "T",  "مقاتل بالشماغ",   "Shemagh fighter",  "225652", EC + "arctic/arctic.mdl", EC + "arctic/arcticT.mdl", "leet"),
        new Outfit("ar_t_black",    "T",  "ملثم بالأسود",    "Black balaclava",  "225632", SE + "leet/leet.mdl",         null, "leet"),
        new Outfit("ar_t_white",    "T",  "ملثم بالأبيض",    "White head wrap",  "225632", SE + "guerilla/guerilla.mdl", null, "guerilla"),
        new Outfit("ar_ct_algeria", "CT", "قوات خاصة جزائرية", "Algerian special forces", "228643", "models/player/urban/urban.mdl", null, "urban"),
        new Outfit("ar_ct_lebanon", "CT", "أمن الدولة اللبناني", "Lebanese State Security", "228470", "lebanese state security skin/gign.mdl", null, "gign"),
        new Outfit("ar_ct_desert",  "CT", "عمليات خاصة صحراوية", "Desert special ops", "228630",
                   "special ops bf2 for cs 1.6/default anims/sas.mdl", "special ops bf2 for cs 1.6/default anims/sasT.mdl", "sas"),
        new Outfit("ar_ct_multicam","CT", "قوات خاصة مموهة",  "Multicam special forces", "225680", "Fighters in multicam/urban/urban.mdl", null, "urban"),
    };

    // The other game's version of the stock characters, copied on the player's PC from their own install:
    // Condition Zero's models (militia and spetsnaz included) into CS 1.6 and CS 1.6's into Condition Zero.
    // Both games use the same 111-animation player skeleton order. Never shipped.
    public class Classic
    {
        public string Name, Team, Label, FromMod, ToMod, Model;
        public Classic(string name, string team, string label, string from, string to, string model)
        { Name = name; Team = team; Label = label; FromMod = from; ToMod = to; Model = model; }
    }

    public static readonly Classic[] Classics = MakeClassics();

    static Classic[] MakeClassics()
    {
        string[] t = { "terror", "leet", "arctic", "guerilla", "militia" }, ct = { "urban", "gsg9", "sas", "gign", "spetsnaz" };
        string[] tn = { "PHOENIX CONNEXION", "ELITE CREW", "ARCTIC AVENGERS", "GUERILLA WARFARE", "MIDWEST MILITIA" };
        string[] ctn = { "SEAL TEAM 6", "GSG-9", "SAS", "GIGN", "SPETSNAZ" };
        var l = new List<Classic>();
        for (int i = 0; i < 5; i++) l.Add(new Classic("ar_cz_" + t[i], "T", tn[i] + " (CZ)", "czero", "cstrike", t[i]));
        for (int i = 0; i < 5; i++) l.Add(new Classic("ar_cz_" + ct[i], "CT", ctn[i] + " (CZ)", "czero", "cstrike", ct[i]));
        for (int i = 0; i < 4; i++) l.Add(new Classic("ar_cs_" + t[i], "T", tn[i] + " (1.6)", "cstrike", "czero", t[i]));
        for (int i = 0; i < 4; i++) l.Add(new Classic("ar_cs_" + ct[i], "CT", ctn[i] + " (1.6)", "cstrike", "czero", ct[i]));
        return l.ToArray();
    }

    // A stock model as an outfit: renamed (and its xxxT.mdl merged in, if it has one); null if unusable.
    public static byte[] FromStock(string modelFile, string newName)
    {
        byte[] main = File.ReadAllBytes(modelFile);
        if (!IsPlayerModel(main)) return null;
        string tex = Path.Combine(Path.GetDirectoryName(modelFile), Path.GetFileNameWithoutExtension(modelFile) + "T.mdl");
        return Merge(main, File.Exists(tex) ? File.ReadAllBytes(tex) : null, newName);
    }

    public static bool Known(string name)
    {
        return List.Any(o => o.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ||
               Classics.Any(c => c.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    // Menu text for the server plugin (server/ar_outfits.sma); shaped at build time like the rest of the UI
    public const string MenuTitle = "اختر شخصية";      // same title as the game's own class menu
    public const string MenuTitleLater = "اختر الزي";
    public const string MenuAuto = "اختيار تلقائي";
    public const string MenuExit = "خروج";
    public const string MenuNext = "المزيد";
    public const string MenuBack = "رجوع";
    public const string ChatHint = "لتغيير الزي اكتب /zi في الدردشة";

    static int I32(byte[] d, int o) { return BitConverter.ToInt32(d, o); }
    static void W32(byte[] d, int o, int v) { BitConverter.GetBytes(v).CopyTo(d, o); }

    // A GoldSrc (v10) studio model with the stock player animation count, or null.
    static bool IsPlayerModel(byte[] d)
    {
        return d != null && d.Length > 244 && Encoding.ASCII.GetString(d, 0, 4) == "IDST" && I32(d, 4) == 10 && I32(d, 164) == 111;
    }

    // One self-contained model: textures from an external xxxT.mdl are appended and the offsets moved;
    // the header's own name field (64 bytes at 8) becomes newName.mdl.
    public static byte[] Merge(byte[] main, byte[] tex, string newName)
    {
        byte[] d;
        if (tex != null && I32(main, 180) == 0)
        {
            if (tex.Length < 244 || Encoding.ASCII.GetString(tex, 0, 4) != "IDST" || I32(tex, 180) == 0) return null;
            int pad = (main.Length + 3) & ~3;
            d = new byte[pad + tex.Length];
            Buffer.BlockCopy(main, 0, d, 0, main.Length);
            Buffer.BlockCopy(tex, 0, d, pad, tex.Length);
            int n = I32(tex, 180), ti = I32(tex, 184);
            W32(d, 180, n); W32(d, 184, ti + pad); W32(d, 188, I32(tex, 188) + pad);      // textures, texture data
            W32(d, 192, I32(tex, 192)); W32(d, 196, I32(tex, 196)); W32(d, 200, I32(tex, 200) + pad);   // skins
            for (int i = 0; i < n; i++) { int o = pad + ti + 80 * i; W32(d, o + 76, I32(d, o + 76) + pad); }
            W32(d, 72, d.Length);
        }
        else d = (byte[])main.Clone();
        if (I32(d, 180) == 0) return null;   // still no textures: not usable
        var nm = Encoding.ASCII.GetBytes(newName + ".mdl");
        for (int k = 0; k < 64; k++) d[8 + k] = k < nm.Length && k < 63 ? nm[k] : (byte)0;
        return d;
    }

    static string Sha256(string file)
    {
        using (var s = File.OpenRead(file))
        using (var h = SHA256.Create())
            return BitConverter.ToString(h.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
    }

    static void Download(string url, string file)
    {
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2 on .NET 4.0
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) cs-arabic-dub-installer";
                req.Timeout = 60000; req.ReadWriteTimeout = 60000;
                using (var resp = req.GetResponse())
                using (var s = resp.GetResponseStream())
                using (var f = File.Create(file))
                    s.CopyTo(f);
                return;
            }
            catch (WebException)
            {
                if (attempt >= 4) throw;
                System.Threading.Thread.Sleep(3000 * attempt);   // a network that is just waking up, a busy mirror
            }
        }
    }

    // Windows' own tar (libarchive: zip, 7z, rar) first, then 7-Zip if it is installed.
    static IEnumerable<string[]> Extractors(string archive, string outDir, IEnumerable<string> members)
    {
        string m = string.Join(" ", members.Select(x => "\"" + x + "\"").ToArray());
        string win = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
        foreach (var sys in new[] { "Sysnative", "System32" })
        {
            string tar = Path.Combine(win, sys, "tar.exe");
            if (File.Exists(tar)) { yield return new[] { tar, "-xf \"" + archive + "\" -C \"" + outDir + "\" " + m }; break; }
        }
        foreach (var pf in new[] { Environment.GetEnvironmentVariable("ProgramW6432"), Environment.GetEnvironmentVariable("ProgramFiles"), Environment.GetEnvironmentVariable("ProgramFiles(x86)") })
        {
            if (string.IsNullOrEmpty(pf)) continue;
            string z = Path.Combine(pf, @"7-Zip\7z.exe");
            if (File.Exists(z)) { yield return new[] { z, "x -y \"-o" + outDir + "\" \"" + archive + "\" " + m }; break; }
        }
    }

    static bool Extract(string archive, string outDir, List<string> members)
    {
        foreach (var x in Extractors(archive, outDir, members))
        {
            Directory.CreateDirectory(outDir);
            var psi = new ProcessStartInfo(x[0], x[1]) { UseShellExecute = false, CreateNoWindow = true };
            try
            {
                using (var p = Process.Start(psi))
                    if (!p.WaitForExit(120000)) { try { p.Kill(); } catch { } }
            }
            catch { continue; }
            // some archives hold an entry with an unreadable name: the exit code says error, the files are fine
            if (members.All(mm => File.Exists(Path.Combine(outDir, mm.Replace('/', '\\'))))) return true;
        }
        return false;
    }

    // Downloads the packs and returns each outfit's model (outfit name -> bytes). work is a scratch
    // folder the caller deletes afterwards. Outfits that fail are logged and left out.
    public static Dictionary<string, byte[]> Fetch(string work, Action<string> log)
    {
        var result = new Dictionary<string, byte[]>();
        foreach (var pack in Packs)
        {
            var outfits = List.Where(o => o.PackId == pack.Id).ToList();
            if (outfits.Count == 0) continue;
            string archive = Path.Combine(work, pack.Id + ".bin"), dir = Path.Combine(work, pack.Id);
            try
            {
                Directory.CreateDirectory(work);
                if (!File.Exists(archive) || Sha256(archive) != pack.Sha256) Download(pack.Url, archive);
                if (Sha256(archive) != pack.Sha256) { log("  skipped \"" + pack.Title + "\": the download from GameBanana has changed (checksum)"); continue; }
                var members = outfits.SelectMany(o => o.Tex == null ? new[] { o.Main } : new[] { o.Main, o.Tex }).ToList();
                if (!Extract(archive, dir, members)) { log("  skipped \"" + pack.Title + "\": could not unpack it (needs Windows 10 or later, or 7-Zip)"); continue; }
                foreach (var o in outfits)
                {
                    byte[] main = File.ReadAllBytes(Path.Combine(dir, o.Main.Replace('/', '\\')));
                    byte[] tex = o.Tex == null ? null : File.ReadAllBytes(Path.Combine(dir, o.Tex.Replace('/', '\\')));
                    byte[] data = IsPlayerModel(main) ? Merge(main, tex, o.Name) : null;
                    if (data == null) { log("  skipped " + o.Name + ": not a usable player model"); continue; }
                    result[o.Name] = data;
                }
            }
            catch (Exception e) { log("  skipped \"" + pack.Title + "\": " + e.Message); }
        }
        return result;
    }

    static string Pawn(string s)
    {
        bool arabic = s.Any(ch => ch >= '\u0600' && ch <= '\u06FF');   // Latin names (the stock characters) stay as they are
        string v = arabic ? ArabicShaper.ToEngineSafe(ArabicShaper.ToVisual(s)) : s;
        if (v.IndexOf('"') >= 0 || v.IndexOf('^') >= 0) throw new ArgumentException("menu text needs escaping: " + s);
        return "\"" + v + "\"";
    }

    // dubtool outfitinc <out.inc>: the outfit table and menu text as a Pawn include (UTF-8)
    public static int RunInc(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: outfitinc <out.inc>"); return 1; }
        // every outfit, then the other game's stock characters: the plugin lists the ones present in the game it runs in
        var all = List.Select(o => new { o.Name, o.Team, Base = o.Base, Label = o.Arabic })
            .Concat(Classics.Select(c => new { c.Name, c.Team, Base = c.Model, Label = c.Label })).ToList();
        var sb = new StringBuilder();
        sb.Append("// generated by dubtool outfitinc from tools/Outfits.cs - do not edit\n");
        sb.Append("#define OUTFIT_COUNT " + all.Count + "\n");
        sb.Append("new const OUTFIT_MODEL[][] = { " + string.Join(", ", all.Select(o => "\"" + o.Name + "\"")) + " };\n");
        sb.Append("new const OUTFIT_TEAM[] = { " + string.Join(", ", all.Select(o => o.Team == "T" ? "1" : "2")) + " };\n");
        sb.Append("new const OUTFIT_BASE[][] = { " + string.Join(", ", all.Select(o => "\"" + o.Base + "\"")) + " };\n");
        sb.Append("new const OUTFIT_NAME[][] = { " + string.Join(", ", all.Select(o => Pawn(o.Label))) + " };\n");
        sb.Append("new const TXT_TITLE[] = " + Pawn(MenuTitle) + ";\n");
        sb.Append("new const TXT_TITLE_LATER[] = " + Pawn(MenuTitleLater) + ";\n");
        sb.Append("new const TXT_AUTO[] = " + Pawn(MenuAuto) + ";\n");
        sb.Append("new const TXT_EXIT[] = " + Pawn(MenuExit) + ";\n");
        sb.Append("new const TXT_NEXT[] = " + Pawn(MenuNext) + ";\n");
        sb.Append("new const TXT_BACK[] = " + Pawn(MenuBack) + ";\n");
        sb.Append("new const TXT_HINT[] = " + Pawn(ChatHint) + ";\n");
        File.WriteAllText(args[1], sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(Path.GetFileName(args[1]) + ": " + List.Length + " outfits + " + Classics.Length + " stock characters from the other game");
        return 0;
    }

    // dubtool outfits <out-dir>: download the packs and write every outfit model there (for testing)
    public static int Run(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: outfits <out-dir>"); return 1; }
        string work = Path.Combine(Path.GetTempPath(), "cs_arabic_dub_outfits");
        var models = Fetch(work, Console.WriteLine);
        foreach (var kv in models)
        {
            string f = Path.Combine(args[1], kv.Key, kv.Key + ".mdl");
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            File.WriteAllBytes(f, kv.Value);
            Console.WriteLine(f + " " + kv.Value.Length);
        }
        Console.WriteLine(models.Count + " of " + List.Length + " outfits");
        return models.Count == List.Length ? 0 : 1;
    }
}

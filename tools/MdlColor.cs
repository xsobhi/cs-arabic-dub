// Recoloured player models ("outfits") made from the stock GoldSrc models on the player's own PC
// (nothing of Valve's is shipped). A rule picks fabric colours by hue / saturation / brightness and
// gives them a new tint while keeping their shading; skin tones are never matched. Rules work on
// colour alone, so they are applied to each texture's 256-colour palette: geometry, UV layout and
// pixels stay byte-identical, and the model keeps the stock model's bounds (mp_consistency).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

public static class MdlColor
{
    public class Outfit
    {
        public string Name, Team, Arabic, English;
        public string BaseCs, BaseCz;        // stock model folder in cstrike / czero
        public string Rule, Tint;
        public Outfit(string name, string team, string ar, string en, string cs, string cz, string rule, string tint)
        { Name = name; Team = team; Arabic = ar; English = en; BaseCs = cs; BaseCz = cz; Rule = rule; Tint = tint; }
    }

    public static readonly Outfit[] Outfits =
    {
        new Outfit("ar_t_desert", "T",  "تمويه صحراوي", "Desert camo",  "arctic",   "arctic",  "grey",   "desert"),
        new Outfit("ar_t_olive",  "T",  "تمويه زيتي",   "Olive camo",   "guerilla", "terror",  "yellow", "olive"),
        new Outfit("ar_t_night",  "T",  "تمويه ليلي",   "Night camo",   "terror",   "arctic",  "grey",   "night"),
        new Outfit("ar_t_sand",   "T",  "سترة رملية",   "Sand jacket",  "leet",     "leet",    "green",  "sand"),
        new Outfit("ar_ct_desert","CT", "قوات خاصة صحراوية", "Desert",     "gign",     "gign",    "blue",   "desert"),
        new Outfit("ar_ct_olive", "CT", "قوات خاصة زيتية",   "Olive",      "gsg9",     "gsg9",    "blue",   "olive"),
        new Outfit("ar_ct_black", "CT", "قوات خاصة سوداء",   "Black",      "urban",    "urban",   "green",  "night"),
        new Outfit("ar_ct_grey",  "CT", "قوات خاصة رمادية",  "Urban grey", "gsg9",     "gsg9",    "blue",   "grey"),
    };

    // Menu text for the server plugin (server/ar_outfits.sma); shaped at build time like the rest of the UI
    public const string MenuTitle = "اختر شخصية";      // same title as the game's own class menu
    public const string MenuTitleLater = "اختر الزي";
    public const string MenuAuto = "اختيار تلقائي";
    public const string MenuExit = "خروج";
    public const string ChatHint = "لتغيير الزي اكتب /zi في الدردشة";

    static void ToHsv(double r, double g, double b, out double h, out double s, out double v)
    {
        double mx = Math.Max(r, Math.Max(g, b)), mn = Math.Min(r, Math.Min(g, b)), d = mx - mn;
        v = mx; s = mx <= 0 ? 0 : d / mx; h = 0;
        if (d > 0)
        {
            if (mx == r) h = 60 * (((g - b) / d) % 6);
            else if (mx == g) h = 60 * ((b - r) / d + 2);
            else h = 60 * ((r - g) / d + 4);
            if (h < 0) h += 360;
        }
    }

    static void FromHsv(double h, double s, double v, out double r, out double g, out double b)
    {
        double c = v * s, x = c * (1 - Math.Abs((h / 60) % 2 - 1)), m = v - c;
        double r1 = 0, g1 = 0, b1 = 0;
        if (h < 60) { r1 = c; g1 = x; } else if (h < 120) { r1 = x; g1 = c; } else if (h < 180) { g1 = c; b1 = x; }
        else if (h < 240) { g1 = x; b1 = c; } else if (h < 300) { r1 = x; b1 = c; } else { r1 = c; b1 = x; }
        r = r1 + m; g = g1 + m; b = b1 + m;
    }

    // skin: orange-pink hues; never recoloured, whatever the rule says
    static bool Skin(double h, double s, double v) { return (h < 34 || h > 345) && s >= 0.18 && v >= 0.3; }

    static bool Match(string rule, double h, double s, double v)
    {
        if (Skin(h, s, v)) return false;
        switch (rule)
        {
            case "grey":   return s < 0.16 && v >= 0.30;                          // white / grey camo
            case "yellow": return h >= 36 && h <= 70 && s >= 0.12 && v >= 0.18;  // yellow / sand camo
            case "green":  return h >= 52 && h <= 170 && s >= 0.12 && v >= 0.04;  // olive / drab greens, dark ones too
            case "blue":   return h > 185 && h <= 265 && s >= 0.12 && v >= 0.10;
        }
        throw new ArgumentException("unknown rule " + rule);
    }

    // new colour for a matched one: target hue / saturation, brightness mapped to keep the shading
    static void Tint(string tint, double s, double v, out double h2, out double s2, out double v2)
    {
        switch (tint)
        {
            case "desert": h2 = 36;  s2 = 0.42; v2 = 0.30 + 0.55 * v; break;
            case "sand":   h2 = 40;  s2 = 0.30; v2 = 0.35 + 0.55 * v; break;
            case "olive":  h2 = 72;  s2 = 0.45; v2 = 0.18 + 0.55 * v; break;
            case "night":  h2 = 215; s2 = 0.12; v2 = 0.06 + 0.30 * v; break;
            case "grey":   h2 = 210; s2 = 0.05; v2 = 0.28 + 0.50 * v; break;
            default: throw new ArgumentException("unknown tint " + tint);
        }
    }

    static int I32(byte[] d, int o) { return BitConverter.ToInt32(d, o); }

    // Returns the recoloured model, or null when the file is not a GoldSrc (v10) studio model.
    public static byte[] Recolor(byte[] src, string rule, string tint, string newName, out int changed)
    {
        changed = 0;
        if (src.Length < 244 || Encoding.ASCII.GetString(src, 0, 4) != "IDST" || I32(src, 4) != 10) return null;
        byte[] d = (byte[])src.Clone();
        int n = I32(d, 180), ti = I32(d, 184);
        for (int i = 0; i < n; i++)
        {
            int o = ti + 80 * i;
            string tex = Encoding.ASCII.GetString(d, o, 64).TrimEnd('\0').ToLowerInvariant();
            int flags = I32(d, o + 64), w = I32(d, o + 68), h = I32(d, o + 72), idx = I32(d, o + 76);
            if ((flags & 2) != 0 || tex.Contains("chrome") || tex.Contains("head") || tex.Contains("helmet")) continue;
            int pal = idx + w * h;
            if (pal + 768 > d.Length) return null;
            for (int p = 0; p < 256; p++)
            {
                int q = pal + 3 * p;
                double hh, ss, vv; ToHsv(d[q] / 255.0, d[q + 1] / 255.0, d[q + 2] / 255.0, out hh, out ss, out vv);
                if (!Match(rule, hh, ss, vv)) continue;
                double h2, s2, v2, r, g, b; Tint(tint, ss, vv, out h2, out s2, out v2);
                FromHsv(h2, s2, Math.Min(1, v2), out r, out g, out b);
                d[q] = (byte)Math.Round(r * 255); d[q + 1] = (byte)Math.Round(g * 255); d[q + 2] = (byte)Math.Round(b * 255);
                changed++;
            }
        }
        var nm = Encoding.ASCII.GetBytes(newName + ".mdl");   // the header's own name field (64 bytes at 8)
        for (int k = 0; k < 64; k++) d[8 + k] = k < nm.Length && k < 63 ? nm[k] : (byte)0;
        return d;
    }

    // Writes every outfit for one game folder (cstrike or czero); returns the files written.
    public static List<string> Generate(string hl, string mod, Action<string> log)
    {
        var written = new List<string>();
        foreach (var o in Outfits)
        {
            string baseName = mod == "czero" ? o.BaseCz : o.BaseCs;
            string src = Path.Combine(hl, mod, "models", "player", baseName, baseName + ".mdl");
            if (!File.Exists(src)) { log("  skipped " + o.Name + ": no " + baseName + ".mdl in " + mod); continue; }
            int changed;
            byte[] outData = Recolor(File.ReadAllBytes(src), o.Rule, o.Tint, o.Name, out changed);
            if (outData == null || changed == 0) { log("  skipped " + o.Name + ": " + baseName + ".mdl not recognised"); continue; }
            string rel = Path.Combine(mod, "models", "player", o.Name, o.Name + ".mdl");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(hl, rel)));
            File.WriteAllBytes(Path.Combine(hl, rel), outData);
            written.Add(rel);
        }
        return written;
    }

    static string Pawn(string s)
    {
        string v = ArabicShaper.ToEngineSafe(ArabicShaper.ToVisual(s));
        if (v.IndexOf('"') >= 0 || v.IndexOf('^') >= 0) throw new ArgumentException("menu text needs escaping: " + s);
        return "\"" + v + "\"";
    }

    // dubtool outfitinc <out.inc>: the outfit table and menu text as a Pawn include (UTF-8)
    public static int RunInc(string[] args)
    {
        if (args.Length < 2) { Console.Error.WriteLine("usage: outfitinc <out.inc>"); return 1; }
        var sb = new StringBuilder();
        sb.Append("// generated by dubtool outfitinc from tools/MdlColor.cs - do not edit\n");
        sb.Append("#define OUTFIT_COUNT " + Outfits.Length + "\n");
        sb.Append("new const OUTFIT_MODEL[][] = { " + string.Join(", ", Outfits.Select(o => "\"" + o.Name + "\"")) + " };\n");
        sb.Append("new const OUTFIT_TEAM[] = { " + string.Join(", ", Outfits.Select(o => o.Team == "T" ? "1" : "2")) + " };\n");
        sb.Append("new const OUTFIT_BASE_CS[][] = { " + string.Join(", ", Outfits.Select(o => "\"" + o.BaseCs + "\"")) + " };\n");
        sb.Append("new const OUTFIT_BASE_CZ[][] = { " + string.Join(", ", Outfits.Select(o => "\"" + o.BaseCz + "\"")) + " };\n");
        sb.Append("new const OUTFIT_NAME[][] = { " + string.Join(", ", Outfits.Select(o => Pawn(o.Arabic))) + " };\n");
        sb.Append("new const TXT_TITLE[] = " + Pawn(MenuTitle) + ";\n");
        sb.Append("new const TXT_TITLE_LATER[] = " + Pawn(MenuTitleLater) + ";\n");
        sb.Append("new const TXT_AUTO[] = " + Pawn(MenuAuto) + ";\n");
        sb.Append("new const TXT_EXIT[] = " + Pawn(MenuExit) + ";\n");
        sb.Append("new const TXT_HINT[] = " + Pawn(ChatHint) + ";\n");
        File.WriteAllText(args[1], sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine(Path.GetFileName(args[1]) + ": " + Outfits.Length + " outfits");
        return 0;
    }

    // dubtool mdlcolor <in.mdl> <out.mdl> <rule> <tint>
    public static int Run(string[] args)
    {
        if (args.Length < 5) { Console.Error.WriteLine("usage: mdlcolor <in.mdl> <out.mdl> <rule> <tint>"); return 1; }
        int changed;
        var o = Recolor(File.ReadAllBytes(args[1]), args[3], args[4], Path.GetFileNameWithoutExtension(args[2]), out changed);
        if (o == null) { Console.Error.WriteLine("not a GoldSrc studio model"); return 1; }
        File.WriteAllBytes(args[2], o);
        Console.WriteLine(Path.GetFileName(args[2]) + ": " + changed + " palette colours recoloured");
        return 0;
    }
}

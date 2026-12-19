// Arabic shaping for engines that draw text strictly left-to-right without joining (GoldSrc):
// letters -> Arabic Presentation Forms-B, harakat stripped, then reordered to visual order.
// Shared by tools/dubtool.cs (build) and installer/ArabicChat.cs (live chat typing).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public static class ArabicShaper
{
    // Many modern Arabic fonts (Tajawal, Dubai) have no glyphs for the isolated presentation
    // forms; the plain letter renders identically when drawn on its own, so use it instead.
    public static bool IsolatedAsBase = false;   // the build adds the missing glyphs to Tajawal (FontPatch)

    // isolated, final, initial, medial (0 = form does not exist)
    static readonly Dictionary<char, int[]> Forms = new Dictionary<char, int[]>
    {
        {'\u0621', new[]{0xFE80,0,0,0}},
        {'\u0622', new[]{0xFE81,0xFE82,0,0}},
        {'\u0623', new[]{0xFE83,0xFE84,0,0}},
        {'\u0624', new[]{0xFE85,0xFE86,0,0}},
        {'\u0625', new[]{0xFE87,0xFE88,0,0}},
        {'\u0626', new[]{0xFE89,0xFE8A,0xFE8B,0xFE8C}},
        {'\u0627', new[]{0xFE8D,0xFE8E,0,0}},
        {'\u0628', new[]{0xFE8F,0xFE90,0xFE91,0xFE92}},
        {'\u0629', new[]{0xFE93,0xFE94,0,0}},
        {'\u062A', new[]{0xFE95,0xFE96,0xFE97,0xFE98}},
        {'\u062B', new[]{0xFE99,0xFE9A,0xFE9B,0xFE9C}},
        {'\u062C', new[]{0xFE9D,0xFE9E,0xFE9F,0xFEA0}},
        {'\u062D', new[]{0xFEA1,0xFEA2,0xFEA3,0xFEA4}},
        {'\u062E', new[]{0xFEA5,0xFEA6,0xFEA7,0xFEA8}},
        {'\u062F', new[]{0xFEA9,0xFEAA,0,0}},
        {'\u0630', new[]{0xFEAB,0xFEAC,0,0}},
        {'\u0631', new[]{0xFEAD,0xFEAE,0,0}},
        {'\u0632', new[]{0xFEAF,0xFEB0,0,0}},
        {'\u0633', new[]{0xFEB1,0xFEB2,0xFEB3,0xFEB4}},
        {'\u0634', new[]{0xFEB5,0xFEB6,0xFEB7,0xFEB8}},
        {'\u0635', new[]{0xFEB9,0xFEBA,0xFEBB,0xFEBC}},
        {'\u0636', new[]{0xFEBD,0xFEBE,0xFEBF,0xFEC0}},
        {'\u0637', new[]{0xFEC1,0xFEC2,0xFEC3,0xFEC4}},
        {'\u0638', new[]{0xFEC5,0xFEC6,0xFEC7,0xFEC8}},
        {'\u0639', new[]{0xFEC9,0xFECA,0xFECB,0xFECC}},
        {'\u063A', new[]{0xFECD,0xFECE,0xFECF,0xFED0}},
        {'\u0641', new[]{0xFED1,0xFED2,0xFED3,0xFED4}},
        {'\u0642', new[]{0xFED5,0xFED6,0xFED7,0xFED8}},
        {'\u0643', new[]{0xFED9,0xFEDA,0xFEDB,0xFEDC}},
        {'\u0644', new[]{0xFEDD,0xFEDE,0xFEDF,0xFEE0}},
        {'\u0645', new[]{0xFEE1,0xFEE2,0xFEE3,0xFEE4}},
        {'\u0646', new[]{0xFEE5,0xFEE6,0xFEE7,0xFEE8}},
        {'\u0647', new[]{0xFEE9,0xFEEA,0xFEEB,0xFEEC}},
        {'\u0648', new[]{0xFEED,0xFEEE,0,0}},
        {'\u0649', new[]{0xFEEF,0xFEF0,0,0}},
        {'\u064A', new[]{0xFEF1,0xFEF2,0xFEF3,0xFEF4}},
    };

    // every presentation form the shaper can emit, with the code point a font can draw instead
    public static IEnumerable<KeyValuePair<int, int>> PresentationForms()
    {
        foreach (var kv in Forms)
            for (int k = 0; k < 4; k++)
                if (kv.Value[k] != 0) yield return new KeyValuePair<int, int>(kv.Value[k], kv.Key);
        for (int lig = 0xFEF5; lig <= 0xFEFB; lig += 2) yield return new KeyValuePair<int, int>(lig, lig + 1);
    }

    // The engine's chat/HUD text renderer (hw.dll) measures each character through the ANSI API, so
    // only its low byte counts, and it skips a character that measures zero-width. With an ANSI font that
    // is low bytes 81 8D 8F 90 9D (unassigned in cp1252) and the control range: isolated alef (FE8D), alef
    // madda (FE81), isolated/final beh (FE8F/FE90), isolated jeem (FE9D) and Arabic , ; ? (060C/061B/061F)
    // vanish. The mod's font runs as a symbol font (see FontPatch), where only 1C-1F stay zero-width, but
    // these aliases keep every case safe: look-alike characters the shaper never emits otherwise, which the
    // mod's font maps to the same glyphs, and which still read close to right where the game draws them
    // with Tahoma (players without the mod: ٱ ٻ چ ...). Not the Private Use Area: Windows draws E000-F8FF
    // from the system EUDC font when one is registered (CJK code pages), whatever font is selected.
    public static readonly int[][] EngineSafePairs =
    {
        new[]{0xFE81,0xFD3D},   // alef madda, isolated -> alef + fathatan ligature, isolated
        new[]{0xFE8D,0xFB50},   // alef, isolated -> alef wasla, isolated
        new[]{0xFE8F,0xFB52},   // beh, isolated -> beeh, isolated
        new[]{0xFE90,0xFB53},   // beh, final -> beeh, final
        new[]{0xFE9D,0xFB7A},   // jeem, isolated -> tcheh, isolated
        new[]{0x060C,0x02BB},   // Arabic comma -> modifier letter turned comma (newer look-alikes such as
                                //   U+2E41 are dropped by the game, which only draws characters it knows)
        new[]{0x061B,0x204F},   // Arabic semicolon -> reversed semicolon
        new[]{0x061F,0x2E2E},   // Arabic question mark -> reversed question mark
    };

    public static string ToEngineSafe(string s) { return SwapPairs(s, 0, 1); }
    public static string FromEngineSafe(string s) { return SwapPairs(s, 1, 0); }
    static string SwapPairs(string s, int from, int to)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            char r = c;
            foreach (var p in EngineSafePairs) if (c == p[from]) { r = (char)p[to]; break; }
            sb.Append(r);
        }
        return sb.ToString();
    }

    static bool IsHaraka(char c) { return (c >= '\u064B' && c <= '\u065F') || c == '\u0670'; }
    public static bool IsArabicLetter(char c) { return Forms.ContainsKey(c) || c == '\u0640'; }
    static bool IsArabicChar(char c) { return (c >= '\u0600' && c <= '\u06FF') || (c >= '\uFE70' && c <= '\uFEFF'); }
    public static bool HasArabic(string s) { foreach (char c in s) if (IsArabicChar(c)) return true; return false; }
    static bool JoinsNext(char c) { if (c == '\u0640') return true; int[] f; return Forms.TryGetValue(c, out f) && f[2] != 0; }
    static bool Joinable(char c) { return c == '\u0640' || (Forms.ContainsKey(c) && c != '\u0621'); }

    static bool IsAlef(char c) { return c == '\u0622' || c == '\u0623' || c == '\u0625' || c == '\u0627'; }

    // logical -> shaped (still logical order)
    public static string ShapeLogical(string s)
    {
        var t = new StringBuilder();
        foreach (char c in s) if (!IsHaraka(c)) t.Append(c);
        string u = t.ToString();
        var o = new StringBuilder();
        for (int i = 0; i < u.Length; i++)
        {
            char c = u[i];
            if (!Forms.ContainsKey(c)) { o.Append(c); continue; }
            bool prev = i > 0 && JoinsNext(u[i - 1]);
            if (c == '\u0644' && i + 1 < u.Length && IsAlef(u[i + 1]))
            {
                int baseLig = u[i + 1] == '\u0622' ? 0xFEF5 : u[i + 1] == '\u0623' ? 0xFEF7 : u[i + 1] == '\u0625' ? 0xFEF9 : 0xFEFB;
                o.Append((char)(prev ? baseLig + 1 : baseLig));
                i++;
                continue;
            }
            bool next = i + 1 < u.Length && Joinable(u[i + 1]);
            int[] f = Forms[c];
            int form;
            if (prev && next && f[3] != 0) form = f[3];
            else if (prev && f[1] != 0) form = f[1];
            else if (next && f[2] != 0) form = f[2];
            else form = IsolatedAsBase ? c : f[0];
            o.Append((char)form);
        }
        return o.ToString();
    }

    static char Mirror(char c)
    {
        switch (c)
        {
            case '(': return ')'; case ')': return '(';
            case '[': return ']'; case ']': return '[';
            case '<': return '>'; case '>': return '<';
            case '{': return '}'; case '}': return '{';
            default: return c;
        }
    }

    static bool IsStrongLtr(char c) { return char.IsLetterOrDigit(c) && !IsArabicChar(c); }

    // Visual order for an engine that draws strictly left-to-right.
    // Lines that start with an Arabic letter are treated as RTL paragraphs (whole line
    // reversed, Latin/digit runs kept intact); other lines (menu items like `1. "..."`,
    // colour codes like \y) keep their LTR layout and only the Arabic runs are reversed.
    public static string ToVisual(string logical) { return ToVisual(logical, false); }

    public static bool IsRtlParagraph(string s)
    {
        foreach (char c in s) { if (IsArabicChar(c)) return true; if (IsStrongLtr(c)) return false; }
        return false;
    }

    public static string ToVisual(string logical, bool forceLtr)
    {
        string s = ShapeLogical(logical);
        // keep leading/trailing colour codes (\y \w \r \d \R) and whitespace where they are
        int a = 0, b = s.Length;
        while (true)
        {
            if (a < b && char.IsWhiteSpace(s[a])) { a++; continue; }
            if (a + 1 < b && s[a] == '\\' && "ywrdR".IndexOf(s[a + 1]) >= 0) { a += 2; continue; }
            break;
        }
        while (true)
        {
            if (b > a && char.IsWhiteSpace(s[b - 1])) { b--; continue; }
            if (b - 2 >= a && s[b - 2] == '\\' && "ywrdR".IndexOf(s[b - 1]) >= 0) { b -= 2; continue; }
            break;
        }
        if (a > 0 || b < s.Length)
            return s.Substring(0, a) + ToVisualCore(s.Substring(a, b - a), forceLtr) + s.Substring(b);
        return ToVisualCore(s, forceLtr);
    }

    static string ToVisualCore(string s, bool forceLtr)
    {
        int firstStrong = -1;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length) { i++; continue; } // skip \y \w \r colour codes
            if (IsArabicChar(s[i]) || IsStrongLtr(s[i])) { firstStrong = i; break; }
        }
        bool rtl = !forceLtr && firstStrong >= 0 && IsArabicChar(s[firstStrong]);
        return rtl ? ReverseRtl(s) : ReverseArabicRuns(s);
    }

    static bool LtrLike(char c) { return IsStrongLtr(c) || c == '%' || c == '\\'; }

    // Whole-string RTL paragraph: reverse everything but keep LTR runs intact. Neutral characters
    // (spaces, : . , / - …) between two LTR characters belong to the LTR run, as in the Unicode
    // bidi algorithm, so "Schmidt Scout", "%s1:%s2", "5.56" and "$%s2" keep their order.
    static string ReverseRtl(string s)
    {
        var runs = new List<string>();
        int i = 0, n = s.Length;
        while (i < n)
        {
            bool dollar = s[i] == '$' && i + 1 < n && LtrLike(s[i + 1]);
            if (LtrLike(s[i]) || dollar)
            {
                int j = i + 1, last = i;
                while (j < n)
                {
                    if (LtrLike(s[j])) { last = j; j++; continue; }
                    if (IsArabicChar(s[j])) break;
                    int k = j;
                    while (k < n && !LtrLike(s[k]) && !IsArabicChar(s[k])) k++;
                    if (k < n && LtrLike(s[k])) { j = k; continue; }
                    break;
                }
                runs.Add(s.Substring(i, last - i + 1));
                i = last + 1;
            }
            else { runs.Add(Mirror(s[i]).ToString()); i++; }
        }
        runs.Reverse();
        return string.Concat(runs.ToArray());
    }

    // Visual form of a VGUI2 localisation value: handles literal \n line breaks, \" escapes,
    // leading control bytes (0x01-0x04 chat colours) and "&X " hotkey prefixes; optionally
    // word-wraps long RTL lines so the engine's own wrapping never reverses line order.
    public static string ToVisualVgui(string v, bool forceLtr, int wrap) { return ToVisualVgui(v, forceLtr, wrap, false, 0); }

    // hotkeyRight: "&1 نص" becomes "نص  &1" so menu numbers sit on the right like an Arabic list.
    // reflow > 0: join the source's hard line breaks into paragraphs and re-wrap at that width
    // (descriptions whose English line breaks don't fit the Arabic text).
    public static string ToVisualVgui(string v, bool forceLtr, int wrap, bool hotkeyRight, int reflow)
    {
        bool arabic = HasArabic(v);
        if (!arabic && !(hotkeyRight && !forceLtr && v.Contains("&"))) return v;
        const char Q = '\uE000';
        v = v.Replace("\\\"", Q.ToString());
        if (reflow > 0 && arabic) { v = Reflow(v); wrap = reflow; }
        var segs = v.Split(new[] { "\\n" }, StringSplitOptions.None);
        for (int si = 0; si < segs.Length; si++)
        {
            string seg = segs[si];
            int p = 0;
            while (p < seg.Length && (seg[p] >= '\x01' && seg[p] <= '\x04' || seg[p] == ' ')) p++;
            string lead = seg.Substring(0, p), hot = "";
            if (p + 1 < seg.Length && seg[p] == '&' && seg[p + 1] != ' ' && (p + 2 >= seg.Length || seg[p + 2] == ' '))
            {
                hot = seg.Substring(p, 2); p += 2;
                while (p < seg.Length && seg[p] == ' ') p++;
            }
            string prefix = seg.Substring(0, p), body = seg.Substring(p);
            bool moveHot = hot.Length > 0 && hotkeyRight && !forceLtr;
            if (!HasArabic(body)) { if (moveHot) segs[si] = lead + body + "  " + hot; continue; }
            bool rtl = !forceLtr && IsRtlParagraph(body);
            string shaped;
            if (rtl && wrap > 0 && body.Length > wrap)
            {
                var lines = new List<string>(); var cur = new StringBuilder();
                foreach (var w in body.Split(' '))
                {
                    if (cur.Length > 0 && cur.Length + 1 + w.Length > wrap) { lines.Add(cur.ToString()); cur.Clear(); }
                    if (cur.Length > 0) cur.Append(' ');
                    cur.Append(w);
                }
                if (cur.Length > 0) lines.Add(cur.ToString());
                var vis = lines.Select(l => ToVisual(l, false)).ToArray();
                if (moveHot && rtl) vis[0] = vis[0] + "  " + hot;
                shaped = string.Join("\\n", vis);
            }
            else
            {
                shaped = ToVisual(body, forceLtr);
                if (moveHot && rtl) shaped = shaped + "  " + hot;
            }
            segs[si] = (moveHot && rtl ? lead : prefix) + shaped;
        }
        return string.Join("\\n", segs).Replace(Q.ToString(), "\\\"");
    }

    static string Reflow(string v)
    {
        var outp = new List<string>(); var cur = new List<string>();
        foreach (var s in v.Split(new[] { "\\n" }, StringSplitOptions.None))
        {
            if (s.Trim().Length == 0) { if (cur.Count > 0) { outp.Add(string.Join(" ", cur.ToArray())); cur.Clear(); } outp.Add(""); }
            else cur.Add(s.Trim());
        }
        if (cur.Count > 0) outp.Add(string.Join(" ", cur.ToArray()));
        while (outp.Count > 1 && outp[outp.Count - 1] == "") outp.RemoveAt(outp.Count - 1);
        return string.Join("\\n", outp.ToArray());
    }

    // LTR paragraph: reverse each maximal run that starts and ends with an Arabic char
    static string ReverseArabicRuns(string s)
    {
        var o = new StringBuilder();
        int i = 0;
        while (i < s.Length)
        {
            if (!IsArabicChar(s[i])) { o.Append(s[i]); i++; continue; }
            int j = i, lastArabic = i;
            while (j < s.Length && !IsStrongLtr(s[j]) && s[j] != '"' && s[j] != '\\')
            {
                if (IsArabicChar(s[j])) lastArabic = j;
                j++;
            }
            // include trailing Arabic-context punctuation (! ? .) directly after the run
            int end = lastArabic + 1;
            while (end < s.Length && (s[end] == '!' || s[end] == '?' || s[end] == '.' || s[end] == '…')) end++;
            var seg = s.Substring(i, end - i).ToCharArray();
            Array.Reverse(seg);
            for (int k = 0; k < seg.Length; k++) seg[k] = Mirror(seg[k]);
            o.Append(seg);
            i = end;
        }
        return o.ToString();
    }
}

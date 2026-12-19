// Prepares the Arabic UI font for the game's per-glyph renderer:
//  - optionally merges the Latin glyphs of a companion font (--latin), for fonts with Arabic only;
//  - adds cmap entries for any Arabic Presentation Forms-B code point the font lacks, pointing at
//    the plain letter's glyph, so game text can stay entirely in presentation forms (the game's
//    chat re-orders lines that contain plain Arabic letters);
//  - adds the engine-safe aliases from ArabicShaper.EngineSafePairs (the engine skips
//    characters whose low byte measures zero-width as ANSI, e.g. U+FE8D isolated alef);
//  - declares the Latin-1 code page, so the game's ANSI_CHARSET font request selects the font;
//  - with --symbol, adds a Windows Symbol (3,0) cmap and name records (scheme fonts flagged "symbol"
//    are realized with SYMBOL_CHARSET); with --as <family> as well, writes a symbol-only copy under that
//    family name: GoldSrc's VGUI draws a scheme font only up to U+00FF and asks for everything above
//    (all of Arabic) from a font named Tahoma with the same flags - only this copy answers that request;
//  - with --fit, sets the line metrics to the glyphs actually used (tall Kufi line gaps waste space).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

public static class FontPatch
{
    static uint U32(byte[] b, int o) { return (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]); }
    static int U16(byte[] b, int o) { return b[o] << 8 | b[o + 1]; }
    static short S16(byte[] b, int o) { return (short)(b[o] << 8 | b[o + 1]); }
    static void P16(byte[] b, int o, int v) { b[o] = (byte)(v >> 8); b[o + 1] = (byte)v; }
    static void P32(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

    class Table { public string Tag; public byte[] Data; }

    static List<Table> ReadTables(string path, out uint sfnt)
    {
        byte[] f = File.ReadAllBytes(path);
        sfnt = U32(f, 0);
        int num = U16(f, 4);
        var tables = new List<Table>();
        for (int i = 0; i < num; i++)
        {
            int r = 12 + 16 * i;
            string tag = Encoding.ASCII.GetString(f, r, 4);
            int off = (int)U32(f, r + 8), len = (int)U32(f, r + 12);
            var d = new byte[len]; Array.Copy(f, off, d, 0, len);
            tables.Add(new Table { Tag = tag, Data = d });
        }
        return tables;
    }

    static Table T(List<Table> ts, string tag) { return ts.FirstOrDefault(t => t.Tag == tag); }

    public static int Run(string[] args)
    {
        if (args.Length < 3) { Console.Error.WriteLine("usage: fontpf <in.ttf> <out.ttf> [--latin <latin.ttf>] [--fit] [--symbol]"); return 1; }
        uint sfnt;
        var tables = ReadTables(args[1], out sfnt);
        var cmapT = T(tables, "cmap");
        bool hadF12;
        var map = ReadCmap(cmapT.Data, out hadF12);

        int li = Array.IndexOf(args, "--latin");
        if (li > 0 && li + 1 < args.Length)
        {
            uint s2;
            var latin = ReadTables(args[li + 1], out s2);
            int n = MergeLatin(tables, map, latin);
            Console.WriteLine("merged " + n + " Latin glyphs from " + Path.GetFileName(args[li + 1]));
        }

        int added = 0, missing = 0;
        foreach (var kv in ArabicShaper.PresentationForms())
        {
            if (map.ContainsKey(kv.Key)) continue;
            int g;
            if (map.TryGetValue(kv.Value, out g)) { map[kv.Key] = g; added++; }
            else missing++;
        }
        int safe = 0;
        foreach (var p in ArabicShaper.EngineSafePairs)
        {
            int g;
            if (map.TryGetValue(p[0], out g)) { map[p[1]] = g; safe++; }
            else Console.WriteLine("  warning: no glyph for U+" + p[0].ToString("X4") + " (engine-safe alias U+" + p[1].ToString("X4") + ")");
        }
        Console.WriteLine("cmap: " + map.Count + " code points, added " + added + " presentation forms, " + safe + " engine-safe aliases" + (missing > 0 ? ", " + missing + " without a fallback glyph" : ""));

        // --symbol: a scheme font flagged "symbol" is realized with SYMBOL_CHARSET (for the reason see
        // --as below), and GDI then reads a (3,0) table, which
        // addresses single bytes as U+F000+byte. Control and cp1252-undefined bytes get a width, so
        // the engine's byte-wise measuring (the low byte of each character) never skips a letter.
        Dictionary<int, int> sym = null;
        if (Array.IndexOf(args, "--symbol") > 0)
        {
            int space = map[0x20];
            var cp1252 = System.Text.Encoding.GetEncoding(1252);
            sym = map.Where(kv => kv.Key < 0x10000).ToDictionary(kv => kv.Key, kv => kv.Value);
            for (int b = 1; b < 0x100; b++)
            {
                int g;
                if (!map.TryGetValue(b, out g))
                {
                    if (b == 9 || b == 10 || b == 13) continue;
                    int u = b >= 0x80 && b < 0xA0 ? cp1252.GetString(new[] { (byte)b })[0] : b;
                    if (!map.TryGetValue(u, out g)) g = space;
                    sym[b] = g;
                }
                sym[0xF000 + b] = g;
            }
            Console.WriteLine("symbol cmap: " + sym.Count + " code points");
        }
        // --as <family> (with --symbol): a symbol-only copy named <family>. The engine draws every
        // character above U+00FF of a scheme font with a font it asks for as "Tahoma", created with the
        // same flags, so for a symbol scheme font it requests Tahoma with SYMBOL_CHARSET. The real
        // Tahoma has no symbol charset (Windows hands out Wingdings: boxes); a symbol-only font named
        // Tahoma answers exactly that request and nothing else - ANSI requests still get the real one.
        int ai = Array.IndexOf(args, "--as");
        string asFamily = sym != null && ai > 0 && ai + 1 < args.Length ? args[ai + 1] : null;
        if (sym != null)
        {
            var nameT = T(tables, "name");
            nameT.Data = asFamily == null ? SymbolNames(nameT.Data) : SymbolOnlyNames(nameT.Data, asFamily);
            if (asFamily != null) Console.WriteLine("symbol-only, family \"" + asFamily + "\"");
        }
        cmapT.Data = BuildCmap(asFamily == null ? map : null, hadF12, sym);

        var os2 = T(tables, "OS/2").Data;
        P32(os2, 42, U32(os2, 42) | 0x3);          // ulUnicodeRange1: Basic Latin, Latin-1 Supplement
        if (asFamily != null)
        {
            P32(os2, 78, 0x80000000u); P32(os2, 82, 0);   // ulCodePageRange: Symbol only
            // Windows waives the charset for a symbol font whose name matches, so a plain bold Tahoma
            // request could land here; weight class 600 lets the real Tahoma (400/700) win every
            // ordinary request, while symbol requests (the real one has no symbol charset) still come here
            os2[4] = 0x02; os2[5] = 0x58;
        }
        else P32(os2, 78, U32(os2, 78) | 0x1 | (sym != null ? 0x80000000u : 0));   // ulCodePageRange1: Latin 1 (ANSI_CHARSET), Symbol
        if (Array.IndexOf(args, "--fit") > 0) Fit(tables, map);
        tables.RemoveAll(t => t.Tag == "DSIG");     // a signature no longer matches a modified font
        File.WriteAllBytes(args[2], BuildFont(sfnt, tables));
        return 0;
    }

    // ---- glyph data helpers (TrueType 'glyf' with long or short 'loca')
    static int[] Loca(List<Table> ts)
    {
        bool lng = U16(T(ts, "head").Data, 50) == 1;
        int n = U16(T(ts, "maxp").Data, 4);
        var l = T(ts, "loca").Data; var r = new int[n + 1];
        for (int i = 0; i <= n; i++) r[i] = lng ? (int)U32(l, 4 * i) : 2 * U16(l, 2 * i);
        return r;
    }

    static byte[] GlyphBytes(byte[] glyf, int[] loca, int g)
    {
        var d = new byte[loca[g + 1] - loca[g]]; Array.Copy(glyf, loca[g], d, 0, d.Length); return d;
    }

    // components referenced by a composite glyph
    static IEnumerable<int> Components(byte[] g)
    {
        if (g.Length < 10 || S16(g, 0) >= 0) yield break;
        int p = 10;
        while (true)
        {
            int flags = U16(g, p), idx = U16(g, p + 2);
            yield return idx;
            p += 4 + ((flags & 1) != 0 ? 4 : 2);
            if ((flags & 8) != 0) p += 2; else if ((flags & 0x40) != 0) p += 4; else if ((flags & 0x80) != 0) p += 8;
            if ((flags & 0x20) == 0) break;
        }
    }

    // copy of a glyph without hinting instructions (they belong to the other font's fpgm/cvt),
    // with composite component indices remapped
    static byte[] Transplant(byte[] g, Dictionary<int, int> remap)
    {
        if (g.Length == 0) return g;
        int nc = S16(g, 0);
        if (nc >= 0)
        {
            int ilenAt = 10 + 2 * nc, ilen = U16(g, ilenAt);
            var o = new byte[g.Length - ilen];
            Array.Copy(g, 0, o, 0, ilenAt);
            Array.Copy(g, ilenAt + 2 + ilen, o, ilenAt + 2, g.Length - ilenAt - 2 - ilen);
            return o;
        }
        var c = (byte[])g.Clone();
        int p = 10, last = 0;
        while (true)
        {
            int flags = U16(c, p);
            P16(c, p + 2, remap[U16(c, p + 2)]);
            last = p;
            p += 4 + ((flags & 1) != 0 ? 4 : 2);
            if ((flags & 8) != 0) p += 2; else if ((flags & 0x40) != 0) p += 4; else if ((flags & 0x80) != 0) p += 8;
            if ((flags & 0x20) == 0) break;
        }
        P16(c, last, U16(c, last) & ~0x100);            // drop WE_HAVE_INSTRUCTIONS
        var r = new byte[p]; Array.Copy(c, r, p);
        return r;
    }

    static bool LatinWanted(int cp)
    {
        // Latin with Extended-A/-B, Greek and Cyrillic (player names: as a symbol font this font draws
        // every character, nothing falls back to Tahoma), Vietnamese, punctuation, currency signs
        return cp >= 0x20 && cp <= 0x7E || cp >= 0xA0 && cp <= 0x24F || cp >= 0x370 && cp <= 0x4FF || cp >= 0x1E00 && cp <= 0x1EFF
            || cp >= 0x2010 && cp <= 0x2027 || cp >= 0x2030 && cp <= 0x205E || cp >= 0x20A0 && cp <= 0x20C0 || cp == 0x2116 || cp == 0x2122;
    }

    static int MergeLatin(List<Table> baseT, Dictionary<int, int> map, List<Table> latT)
    {
        bool f12; var lmap = ReadCmap(T(latT, "cmap").Data, out f12);
        int[] bl = Loca(baseT), ll = Loca(latT);
        byte[] bg = T(baseT, "glyf").Data, lg = T(latT, "glyf").Data;
        int baseN = U16(T(baseT, "maxp").Data, 4), latN = U16(T(latT, "maxp").Data, 4);

        // glyphs to bring over, with their composite components
        var want = new List<int>(); var seen = new HashSet<int>();
        var stack = new Stack<int>(lmap.Where(kv => LatinWanted(kv.Key)).Select(kv => kv.Value).Distinct());
        while (stack.Count > 0)
        {
            int g = stack.Pop(); if (!seen.Add(g)) continue;
            want.Add(g);
            foreach (int c in Components(GlyphBytes(lg, ll, g))) stack.Push(c);
        }
        want.Sort();
        var remap = new Dictionary<int, int>();
        for (int i = 0; i < want.Count; i++) remap[want[i]] = baseN + i;

        // glyf + loca (long)
        var glyf = new List<byte>(bg.Take(bl[baseN]));
        var loca = new List<uint>();
        for (int i = 0; i <= baseN; i++) loca.Add((uint)bl[i]);
        while (glyf.Count % 4 != 0) glyf.Add(0);
        loca[baseN] = (uint)glyf.Count;
        foreach (int g in want)
        {
            glyf.AddRange(Transplant(GlyphBytes(lg, ll, g), remap));
            while (glyf.Count % 4 != 0) glyf.Add(0);
            loca.Add((uint)glyf.Count);
        }
        T(baseT, "glyf").Data = glyf.ToArray();
        var lb = new byte[4 * loca.Count]; for (int i = 0; i < loca.Count; i++) P32(lb, 4 * i, loca[i]);
        T(baseT, "loca").Data = lb;
        P16(T(baseT, "head").Data, 50, 1);

        // hmtx: full metrics for every glyph
        Func<List<Table>, int, int[][]> metrics = (ts, n) =>
        {
            int nh = U16(T(ts, "hhea").Data, 34); var h = T(ts, "hmtx").Data; var m = new int[n][];
            for (int i = 0; i < n; i++)
                m[i] = i < nh ? new[] { U16(h, 4 * i), S16(h, 4 * i + 2) } : new[] { U16(h, 4 * (nh - 1)), S16(h, 4 * nh + 2 * (i - nh)) };
            return m;
        };
        var bm = metrics(baseT, baseN).ToList(); var lm = metrics(latT, latN);
        foreach (int g in want) bm.Add(lm[g]);
        int total = bm.Count;
        var hm = new byte[4 * total];
        for (int i = 0; i < total; i++) { P16(hm, 4 * i, bm[i][0]); P16(hm, 4 * i + 2, bm[i][1]); }
        T(baseT, "hmtx").Data = hm;
        var hhea = T(baseT, "hhea").Data;
        P16(hhea, 34, total);
        P16(hhea, 10, Math.Max(U16(hhea, 10), U16(T(latT, "hhea").Data, 10)));   // advanceWidthMax

        // maxp: glyph count, and the larger of each limit
        var mp = T(baseT, "maxp").Data; var lmp = T(latT, "maxp").Data;
        P16(mp, 4, total);
        if (mp.Length >= 32 && lmp.Length >= 32)
            for (int o = 6; o < 32; o += 2) P16(mp, o, Math.Max(U16(mp, o), U16(lmp, o)));

        // post: drop glyph names (format 3), they no longer match the glyph order
        var post = T(baseT, "post");
        var np = new byte[32]; Array.Copy(post.Data, np, 32); P32(np, 0, 0x00030000); post.Data = np;
        baseT.RemoveAll(t => t.Tag == "hdmx" || t.Tag == "LTSH" || t.Tag == "VDMX" || t.Tag == "DSIG");

        // font bounding box covers both glyph sets
        var hd = T(baseT, "head").Data; var lh = T(latT, "head").Data;
        P16(hd, 36, Math.Min(S16(hd, 36), S16(lh, 36))); P16(hd, 38, Math.Min(S16(hd, 38), S16(lh, 38)));
        P16(hd, 40, Math.Max(S16(hd, 40), S16(lh, 40))); P16(hd, 42, Math.Max(S16(hd, 42), S16(lh, 42)));
        foreach (var kv in lmap) if (LatinWanted(kv.Key)) map[kv.Key] = remap[kv.Value];
        return want.Count;
    }

    // line metrics = extent of the glyphs the game draws (Arabic forms used by the shaper + Latin)
    static void Fit(List<Table> ts, Dictionary<int, int> map)
    {
        int[] loca = Loca(ts); var glyf = T(ts, "glyf").Data;
        int yMax = 0, yMin = 0;
        foreach (var kv in map)
        {
            int cp = kv.Key;
            bool used = cp >= 0x20 && cp <= 0x7E || cp >= 0xA0 && cp <= 0xFF || cp >= 0xFE80 && cp <= 0xFEFC || ArabicShaper.EngineSafePairs.Any(p => p[1] == cp);
            if (!used || loca[kv.Value + 1] - loca[kv.Value] < 10) continue;
            yMin = Math.Min(yMin, S16(glyf, loca[kv.Value] + 4));
            yMax = Math.Max(yMax, S16(glyf, loca[kv.Value] + 8));
        }
        var os2 = T(ts, "OS/2").Data; var hhea = T(ts, "hhea").Data;
        P16(os2, 74, yMax); P16(os2, 76, -yMin);                   // usWinAscent / usWinDescent
        P16(os2, 68, yMax); P16(os2, 70, yMin); P16(os2, 72, 0);   // typo ascender / descender / line gap
        P16(hhea, 4, yMax); P16(hhea, 6, yMin); P16(hhea, 8, 0);
        Console.WriteLine("fit line metrics: ascent " + yMax + ", descent " + (-yMin));
    }

    static Dictionary<int, int> ReadCmap(byte[] c, out bool hadF12)
    {
        var map = new Dictionary<int, int>();
        hadF12 = false;
        int n = U16(c, 2);
        int best4 = -1, best12 = -1;
        for (int i = 0; i < n; i++)
        {
            int p = U16(c, 4 + 8 * i), e = U16(c, 6 + 8 * i), off = (int)U32(c, 8 + 8 * i);
            int fmt = U16(c, off);
            if (fmt == 4 && (p == 3 && e == 1 || p == 0)) best4 = off;
            if (fmt == 12 && (p == 3 && e == 10 || p == 0)) best12 = off;
        }
        if (best12 >= 0)
        {
            hadF12 = true;
            int groups = (int)U32(c, best12 + 12);
            for (int g = 0; g < groups; g++)
            {
                int o = best12 + 16 + 12 * g;
                uint s = U32(c, o), e = U32(c, o + 4), gid = U32(c, o + 8);
                for (uint cp = s; cp <= e; cp++) map[(int)cp] = (int)(gid + cp - s);
            }
        }
        if (best4 >= 0)
        {
            int o = best4, segX2 = U16(c, o + 6), seg = segX2 / 2;
            int endO = o + 14, startO = endO + segX2 + 2, deltaO = startO + segX2, rangeO = deltaO + segX2;
            for (int s = 0; s < seg; s++)
            {
                int end = U16(c, endO + 2 * s), start = U16(c, startO + 2 * s);
                short delta = S16(c, deltaO + 2 * s); int ro = U16(c, rangeO + 2 * s);
                for (int cp = start; cp <= end && cp != 0xFFFF; cp++)
                {
                    int gid;
                    if (ro == 0) gid = (cp + delta) & 0xFFFF;
                    else
                    {
                        int gi = rangeO + 2 * s + ro + 2 * (cp - start);
                        gid = U16(c, gi); if (gid != 0) gid = (gid + delta) & 0xFFFF;
                    }
                    if (gid != 0 && !map.ContainsKey(cp)) map[cp] = gid;
                }
            }
        }
        return map;
    }

    static void W16(List<byte> b, int v) { b.Add((byte)(v >> 8)); b.Add((byte)v); }
    static void W32(List<byte> b, uint v) { b.Add((byte)(v >> 24)); b.Add((byte)(v >> 16)); b.Add((byte)(v >> 8)); b.Add((byte)v); }

    static byte[] Format4(Dictionary<int, int> map)
    {
        var cps = map.Keys.Where(k => k < 0xFFFF).OrderBy(k => k).ToList();
        var segs = new List<int[]>();   // start, end, delta
        foreach (int cp in cps)
        {
            int d = (map[cp] - cp) & 0xFFFF;
            var last = segs.Count > 0 ? segs[segs.Count - 1] : null;
            if (last != null && last[1] == cp - 1 && last[2] == d) last[1] = cp;
            else segs.Add(new[] { cp, cp, d });
        }
        segs.Add(new[] { 0xFFFF, 0xFFFF, 1 });
        int segCount = segs.Count, segX2 = segCount * 2;
        int pow = 1, log = 0; while (pow * 2 <= segCount) { pow *= 2; log++; }
        var b = new List<byte>();
        W16(b, 4); W16(b, 16 + 8 * segCount); W16(b, 0);
        W16(b, segX2); W16(b, 2 * pow); W16(b, log); W16(b, segX2 - 2 * pow);
        foreach (var s in segs) W16(b, s[1]);
        W16(b, 0);
        foreach (var s in segs) W16(b, s[0]);
        foreach (var s in segs) W16(b, s[2]);
        foreach (var s in segs) W16(b, 0);
        return b.ToArray();
    }

    static byte[] Format12(Dictionary<int, int> map)
    {
        var groups = new List<uint[]>();
        foreach (int cp in map.Keys.OrderBy(k => k))
        {
            var last = groups.Count > 0 ? groups[groups.Count - 1] : null;
            if (last != null && last[1] == cp - 1 && last[2] + (cp - last[0]) == map[cp]) last[1] = (uint)cp;
            else groups.Add(new[] { (uint)cp, (uint)cp, (uint)map[cp] });
        }
        var b = new List<byte>();
        W16(b, 12); W16(b, 0); W32(b, (uint)(16 + 12 * groups.Count)); W32(b, 0); W32(b, (uint)groups.Count);
        foreach (var g in groups) { W32(b, g[0]); W32(b, g[1]); W32(b, g[2]); }
        return b.ToArray();
    }

    // A symbol font is named through Windows/Symbol (3,0) name records: copy every (3,1) record.
    static byte[] SymbolNames(byte[] d)
    {
        int count = U16(d, 2), strOff = U16(d, 4);
        var recs = new List<int[]>();   // platform, encoding, language, nameID, length, offset
        for (int i = 0; i < count; i++)
        {
            int p = 6 + 12 * i;
            var r = new[] { U16(d, p), U16(d, p + 2), U16(d, p + 4), U16(d, p + 6), U16(d, p + 8), U16(d, p + 10) };
            recs.Add(r);
            if (r[0] == 3 && r[1] == 1) recs.Add(new[] { 3, 0, r[2], r[3], r[4], r[5] });
        }
        recs = recs.GroupBy(r => r[0] + "," + r[1] + "," + r[2] + "," + r[3]).Select(g => g.First())
                   .OrderBy(r => r[0]).ThenBy(r => r[1]).ThenBy(r => r[2]).ThenBy(r => r[3]).ToList();
        var b = new List<byte>();
        W16(b, 0); W16(b, recs.Count); W16(b, 6 + 12 * recs.Count);
        foreach (var r in recs) foreach (int v in r) W16(b, v);
        for (int i = strOff; i < d.Length; i++) b.Add(d[i]);
        return b.ToArray();
    }

    // Only Windows/Symbol (3,0) records, the family renamed: for the --as symbol-only copy.
    static byte[] SymbolOnlyNames(byte[] d, string family)
    {
        int count = U16(d, 2), strOff = U16(d, 4);
        var be = Encoding.BigEndianUnicode;
        var names = new SortedDictionary<int, string>();
        for (int i = 0; i < count; i++)
        {
            int p = 6 + 12 * i;
            if (U16(d, p) != 3 || U16(d, p + 2) != 1 || U16(d, p + 4) != 0x409) continue;
            names[U16(d, p + 6)] = be.GetString(d, strOff + U16(d, p + 10), U16(d, p + 8));
        }
        string sub; if (!names.TryGetValue(2, out sub)) sub = "Regular";
        names.Remove(16); names.Remove(17); names.Remove(21); names.Remove(22);
        names[1] = family;
        names[4] = family + " " + sub;
        names[6] = "NotoKufiArabicAs" + family.Replace(" ", "") + "-" + sub.Replace(" ", "");
        string uid; names[3] = "CS-Arabic-Dub " + family + " slot;" + (names.TryGetValue(3, out uid) ? uid : "");
        var b = new List<byte>(); var store = new List<byte>();
        W16(b, 0); W16(b, names.Count); W16(b, 6 + 12 * names.Count);
        foreach (var kv in names)
        {
            byte[] s = be.GetBytes(kv.Value);
            W16(b, 3); W16(b, 0); W16(b, 0x409); W16(b, kv.Key); W16(b, s.Length); W16(b, store.Count);
            store.AddRange(s);
        }
        b.AddRange(store);
        return b.ToArray();
    }

    static byte[] BuildCmap(Dictionary<int, int> map, bool f12, Dictionary<int, int> sym)
    {
        if (map == null)   // symbol-only
        {
            byte[] so = Format4(sym);
            var bo = new List<byte>();
            W16(bo, 0); W16(bo, 1); W16(bo, 3); W16(bo, 0); W32(bo, 12);
            bo.AddRange(so);
            return bo.ToArray();
        }
        byte[] s4 = Format4(map), s12 = f12 ? Format12(map) : null, s0 = sym != null ? Format4(sym) : null;
        // record: platform, encoding, subtable (4 = format 4, 12 = format 12, 0 = symbol format 4)
        var recs = new List<int[]> { new[] { 0, 3, 4 }, new[] { 3, 1, 4 } };
        if (f12) { recs.Add(new[] { 0, 4, 12 }); recs.Add(new[] { 3, 10, 12 }); }
        if (sym != null) recs.Add(new[] { 3, 0, 0 });
        recs = recs.OrderBy(r => r[0]).ThenBy(r => r[1]).ToList();
        int header = 4 + 8 * recs.Count, off4 = header, off12 = off4 + s4.Length, off0 = off12 + (f12 ? s12.Length : 0);
        var b = new List<byte>();
        W16(b, 0); W16(b, recs.Count);
        foreach (var r in recs) { W16(b, r[0]); W16(b, r[1]); W32(b, (uint)(r[2] == 4 ? off4 : r[2] == 12 ? off12 : off0)); }
        b.AddRange(s4);
        if (f12) b.AddRange(s12);
        if (sym != null) b.AddRange(s0);
        return b.ToArray();
    }

    static uint Checksum(byte[] d)
    {
        uint sum = 0;
        for (int i = 0; i < d.Length; i += 4)
        {
            uint v = 0;
            for (int k = 0; k < 4; k++) v = (v << 8) | (uint)(i + k < d.Length ? d[i + k] : 0);
            sum += v;
        }
        return sum;
    }

    static byte[] BuildFont(uint sfnt, List<Table> tables)
    {
        tables = tables.OrderBy(t => t.Tag, StringComparer.Ordinal).ToList();
        var head = tables.First(t => t.Tag == "head");
        head.Data[8] = head.Data[9] = head.Data[10] = head.Data[11] = 0;   // checkSumAdjustment
        int n = tables.Count, pow = 1, log = 0; while (pow * 2 <= n) { pow *= 2; log++; }
        var b = new List<byte>();
        W32(b, sfnt); W16(b, n); W16(b, pow * 16); W16(b, log); W16(b, n * 16 - pow * 16);
        int offset = 12 + 16 * n;
        foreach (var t in tables)
        {
            b.AddRange(Encoding.ASCII.GetBytes(t.Tag)); W32(b, Checksum(t.Data)); W32(b, (uint)offset); W32(b, (uint)t.Data.Length);
            offset += (t.Data.Length + 3) & ~3;
        }
        int headOffset = 0;
        foreach (var t in tables)
        {
            if (t.Tag == "head") headOffset = b.Count;
            b.AddRange(t.Data);
            while (b.Count % 4 != 0) b.Add(0);
        }
        var bytes = b.ToArray();
        uint adj = 0xB1B0AFBA - Checksum(bytes);
        bytes[headOffset + 8] = (byte)(adj >> 24); bytes[headOffset + 9] = (byte)(adj >> 16);
        bytes[headOffset + 10] = (byte)(adj >> 8); bytes[headOffset + 11] = (byte)adj;
        return bytes;
    }
}

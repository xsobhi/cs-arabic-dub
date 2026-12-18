// Adds cmap entries for the Arabic Presentation Forms-B code points a font lacks
// (Tajawal has no isolated forms): each one points at the glyph the font already draws
// for the plain letter. With every form available, game text can stay entirely in
// presentation forms, which the game's chat never reorders.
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

    class Table { public string Tag; public byte[] Data; }

    public static int Run(string[] args)
    {
        if (args.Length < 3) { Console.Error.WriteLine("usage: fontpf <in.ttf> <out.ttf>"); return 1; }
        byte[] f = File.ReadAllBytes(args[1]);
        uint sfnt = U32(f, 0);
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
        var cmapT = tables.First(t => t.Tag == "cmap");
        bool hadF12;
        var map = ReadCmap(cmapT.Data, out hadF12);

        int added = 0, missing = 0;
        foreach (var kv in ArabicShaper.PresentationForms())
        {
            if (map.ContainsKey(kv.Key)) continue;
            int g;
            if (map.TryGetValue(kv.Value, out g)) { map[kv.Key] = g; added++; }
            else missing++;
        }
        Console.WriteLine("cmap: " + map.Count + " code points, added " + added + " presentation forms" + (missing > 0 ? ", " + missing + " without a fallback glyph" : ""));
        cmapT.Data = BuildCmap(map, hadF12);
        File.WriteAllBytes(args[2], BuildFont(sfnt, tables));
        return 0;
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

    static byte[] BuildCmap(Dictionary<int, int> map, bool f12)
    {
        byte[] s4 = Format4(map), s12 = f12 ? Format12(map) : null;
        var recs = new List<int[]> { new[] { 0, 3, 4 }, new[] { 3, 1, 4 } };
        if (f12) { recs.Add(new[] { 0, 4, 12 }); recs.Add(new[] { 3, 10, 12 }); }
        recs = recs.OrderBy(r => r[0]).ThenBy(r => r[1]).ToList();
        int header = 4 + 8 * recs.Count, off4 = header, off12 = header + s4.Length;
        var b = new List<byte>();
        W16(b, 0); W16(b, recs.Count);
        foreach (var r in recs) { W16(b, r[0]); W16(b, r[1]); W32(b, (uint)(r[2] == 4 ? off4 : off12)); }
        b.AddRange(s4);
        if (f12) b.AddRange(s12);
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

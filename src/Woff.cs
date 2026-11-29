// Hallow Fonts 1.2 - WOFF (web fonts) read and installed as the plain .ttf / .otf inside them. WOFF 1.0 is an sfnt whose tables are
// each zlib-compressed: System.IO.Compression's DeflateStream unpacks them, nothing else is needed. WOFF2 is NOT read: its tables are
// compressed with Brotli (and transformed), and .NET Framework 4.8 has no Brotli decoder - Hallow Fonts adds no libraries, so a .woff2
// file is refused with a note saying why. Previews of a .woff that isn't installed yet use an unpacked copy in a local cache folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;

namespace HallowFonts
{
    public static class Woff
    {
        public const string Woff2Note = "WOFF2 can't be read: it's compressed with Brotli, which .NET Framework 4.8 doesn't include (Hallow Fonts adds no libraries). Convert it to .ttf, .otf or .woff first.";
        const long MaxSfnt = 64L * 1024 * 1024;
        public static bool IsWoff(string path) { return string.Equals(Path.GetExtension(path ?? ""), ".woff", StringComparison.OrdinalIgnoreCase); }
        public static bool IsWoff2(string path) { return string.Equals(Path.GetExtension(path ?? ""), ".woff2", StringComparison.OrdinalIgnoreCase); }
        public static bool HasSignature(byte[] b) { return b != null && b.Length >= 4 && b[0] == 'w' && b[1] == 'O' && b[2] == 'F' && b[3] == 'F'; }

        static uint U32(byte[] b, int at) { return ((uint)b[at] << 24) | ((uint)b[at + 1] << 16) | ((uint)b[at + 2] << 8) | b[at + 3]; }
        static int U16(byte[] b, int at) { return (b[at] << 8) | b[at + 1]; }
        static void P32(Stream s, uint v) { s.WriteByte((byte)(v >> 24)); s.WriteByte((byte)(v >> 16)); s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }
        static void P16(Stream s, int v) { s.WriteByte((byte)(v >> 8)); s.WriteByte((byte)v); }

        // the sfnt (.ttf / .otf bytes) inside a WOFF 1.0 file; InvalidDataException when it isn't one or it's damaged
        public static byte[] ToSfnt(byte[] w)
        {
            if (w == null || w.Length < 44) throw new InvalidDataException("too small for WOFF");
            if (w[0] == 'w' && w[1] == 'O' && w[2] == 'F' && w[3] == '2') throw new InvalidDataException(Woff2Note);
            if (!HasSignature(w)) throw new InvalidDataException("not a WOFF file");
            uint flavor = U32(w, 4); int n = U16(w, 12);
            if (U32(w, 8) != w.Length) throw new InvalidDataException("WOFF length doesn't match");
            if (n == 0 || n > 200 || 44 + 20 * n > w.Length) throw new InvalidDataException("bad WOFF table count");
            var tables = new List<Tuple<uint, byte[], uint>>();   // tag, data, checksum
            long total = 12 + 16L * n;
            for (int i = 0; i < n; i++)
            {
                int e = 44 + 20 * i;
                uint tag = U32(w, e), off = U32(w, e + 4), comp = U32(w, e + 8), orig = U32(w, e + 12), sum = U32(w, e + 16);
                if ((long)off + comp > w.Length || orig > MaxSfnt || comp > orig) throw new InvalidDataException("bad WOFF table");
                byte[] data;
                if (comp == orig) { data = new byte[orig]; Array.Copy(w, off, data, 0, orig); }
                else
                {
                    // zlib: a 2-byte header, raw deflate, an Adler-32 at the end
                    if (comp < 6) throw new InvalidDataException("bad WOFF table");
                    data = new byte[orig]; int got = 0;
                    using (var ds = new DeflateStream(new MemoryStream(w, (int)off + 2, (int)comp - 2), CompressionMode.Decompress))
                        while (got < data.Length) { int k = ds.Read(data, got, data.Length - got); if (k <= 0) break; got += k; }
                    if (got != orig) throw new InvalidDataException("a WOFF table didn't unpack to its size");
                }
                tables.Add(Tuple.Create(tag, data, sum));
                total += (orig + 3) & ~3u; if (total > MaxSfnt) throw new InvalidDataException("too big");
            }
            tables = tables.OrderBy(t => t.Item1).ToList();
            var ms = new MemoryStream((int)total);
            int pow = 1, log = 0; while (pow * 2 <= n) { pow *= 2; log++; }
            P32(ms, flavor); P16(ms, n); P16(ms, pow * 16); P16(ms, log); P16(ms, n * 16 - pow * 16);
            long offset = 12 + 16L * n;
            foreach (var t in tables) { P32(ms, t.Item1); P32(ms, t.Item3); P32(ms, (uint)offset); P32(ms, (uint)t.Item2.Length); offset += (t.Item2.Length + 3) & ~3; }
            foreach (var t in tables) { ms.Write(t.Item2, 0, t.Item2.Length); for (int pad = t.Item2.Length; (pad & 3) != 0; pad++) ms.WriteByte(0); }
            return ms.ToArray();
        }
        // the other way (tests and --snap make their WOFF inputs with it): every table zlib-compressed when that's smaller
        public static byte[] FromSfnt(byte[] s)
        {
            int n = U16(s, 4); var entries = new List<Tuple<uint, byte[], uint, uint>>();   // tag, stored bytes, orig length, checksum
            for (int i = 0; i < n; i++)
            {
                int rec = 12 + 16 * i; uint tag = U32(s, rec), sum = U32(s, rec + 4), off = U32(s, rec + 8), len = U32(s, rec + 12);
                var raw = new byte[len]; Array.Copy(s, off, raw, 0, len);
                var z = new MemoryStream(); z.WriteByte(0x78); z.WriteByte(0x9C);
                using (var ds = new DeflateStream(z, CompressionLevel.Optimal, true)) ds.Write(raw, 0, raw.Length);
                uint a = 1, bb = 0; foreach (var x in raw) { a = (a + x) % 65521; bb = (bb + a) % 65521; } P32(z, (bb << 16) | a);
                var comp = z.ToArray();
                entries.Add(Tuple.Create(tag, comp.Length < raw.Length ? comp : raw, len, sum));
            }
            int off2 = 44 + 20 * n; var body = new MemoryStream(); var dir = new MemoryStream();
            foreach (var e in entries)
            {
                P32(dir, e.Item1); P32(dir, (uint)(off2 + body.Length)); P32(dir, (uint)e.Item2.Length); P32(dir, e.Item3); P32(dir, e.Item4);
                body.Write(e.Item2, 0, e.Item2.Length); while ((body.Length & 3) != 0) body.WriteByte(0);
            }
            var w = new MemoryStream();
            w.Write(new byte[] { (byte)'w', (byte)'O', (byte)'F', (byte)'F' }, 0, 4); P32(w, U32(s, 0)); P32(w, (uint)(off2 + body.Length)); P16(w, n); P16(w, 0);
            P32(w, (uint)s.Length); P16(w, 1); P16(w, 0); for (int i = 0; i < 5; i++) P32(w, 0);
            dir.WriteTo(w); body.WriteTo(w);
            return w.ToArray();
        }
        // .otf for PostScript outlines ("OTTO"), .ttf otherwise
        public static string SfntExt(byte[] sfnt) { return sfnt != null && sfnt.Length >= 4 && sfnt[0] == 'O' && sfnt[1] == 'T' && sfnt[2] == 'T' && sfnt[3] == 'O' ? ".otf" : ".ttf"; }
        // the name a .woff gets when it's installed: same name, the sfnt's own extension
        public static string InstalledName(string woffPath)
        {
            string ext = ".ttf";
            try { using (var f = File.OpenRead(woffPath)) { var b = new byte[8]; if (f.Read(b, 0, 8) == 8 && b[4] == 'O' && b[5] == 'T' && b[6] == 'T' && b[7] == 'O') ext = ".otf"; } } catch { }
            return Path.GetFileNameWithoutExtension(woffPath) + ext;
        }
        // writes the unpacked font (used by the stores' install step)
        public static void Unpack(string from, string to)
        {
            var sfnt = ToSfnt(File.ReadAllBytes(from));
            using (var f = new FileStream(to, FileMode.CreateNew, FileAccess.Write)) f.Write(sfnt, 0, sfnt.Length);
        }

        // WPF can't draw a .woff: previews use an unpacked copy in <local>\woff-cache (named by the file's hash, so it's made once)
        public static string CacheDir;   // --snap: inside its own temp folder (removed afterwards)
        public static string PreviewPath(string path)
        {
            if (!IsWoff(path)) return path;
            try
            {
                var bytes = File.ReadAllBytes(path);
                string hash; using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").Substring(0, 24).ToLowerInvariant();
                var sfnt = ToSfnt(bytes);
                var dir = CacheDir ?? Path.Combine(Paths.LocalDir, "woff-cache"); Directory.CreateDirectory(dir);
                var p = Path.Combine(dir, hash + SfntExt(sfnt));
                if (!File.Exists(p)) { var tmp = p + ".tmp"; File.WriteAllBytes(tmp, sfnt); File.Move(tmp, p); }
                return p;
            }
            catch { return path; }
        }
    }
}

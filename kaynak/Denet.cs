using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace MusallatSilici
{
    enum Durum
    {
        Saglam,
        Denetlenemedi,
        Kismi,
        Bozuk,
    }

    /// Bir dosyanın denetim sonucu. Dogal: biçimin kendi söylediği boy (bilinmiyorsa 0). Ozetli: içeriğin tamamı sağlama toplamından geçti.
    /// BaskaTur: içerik tanınıyor ama uzantısına uymuyor.
    struct Hukum
    {
        public Durum D;
        public long Dogal;
        public bool Ozetli,
            BaskaTur;

        public Hukum(Durum d, long n = 0, bool o = false)
        {
            D = d;
            Dogal = n;
            BaskaTur = false;
            Ozetli = o;
        }
    }

    /// Başka bir akışın "bas" konumundan başlayan "boy" baytı.
    class Kesit : Stream
    {
        readonly Stream s;
        readonly long bas,
            boy;
        long yer;

        public Kesit(Stream s, long bas, long boy)
        {
            this.s = s;
            this.bas = bas;
            this.boy = boy;
        }

        public override int Read(byte[] b, int i, int n)
        {
            n = (int)Math.Min(n, boy - yer);
            if (n <= 0)
                return 0;
            s.Position = bas + yer;
            int r = s.Read(b, i, n);
            yer += r;
            return r;
        }

        public override bool CanRead
        {
            get { return true; }
        }
        public override bool CanSeek
        {
            get { return true; }
        }
        public override bool CanWrite
        {
            get { return false; }
        }
        public override long Length
        {
            get { return boy; }
        }
        public override long Position
        {
            get { return yer; }
            set { yer = value; }
        }

        public override long Seek(long o, SeekOrigin c)
        {
            return yer =
                c == SeekOrigin.Begin ? o
                : c == SeekOrigin.Current ? yer + o
                : boy + o;
        }

        public override void Flush() { }

        public override void SetLength(long v)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] b, int i, int n)
        {
            throw new NotSupportedException();
        }
    }

    /// Dosyayı uzantısına değil içeriğine göre tanır ve gerçekten açarak denetler.
    static class Denet
    {
        static readonly HashSet<string> Zipli = new HashSet<string>
        {
            ".docx",
            ".xlsx",
            ".pptx",
            ".docm",
            ".xlsm",
            ".pptm",
            ".dotx",
            ".ppsx",
            ".zip",
            ".odt",
            ".ods",
            ".odp",
            ".epub",
            ".udf",
        };
        static readonly HashSet<string> Oleli = new HashSet<string> { ".doc", ".xls", ".ppt", ".pps", ".msg", ".pub" };
        static readonly HashSet<string> Gorsel = new HashSet<string> { ".jpg", ".jpeg", ".jfif", ".png", ".gif", ".bmp", ".webp" };
        static readonly HashSet<string> Metin = new HashSet<string>
        {
            ".txt",
            ".csv",
            ".md",
            ".srt",
            ".json",
            ".xml",
            ".html",
            ".htm",
            ".rtf",
            ".css",
            ".js",
            ".ini",
            ".log",
        };
        static readonly HashSet<string> Filmli = new HashSet<string> { ".mp4", ".mov", ".m4a", ".m4v", ".3gp", ".heic" };

        static int U16(byte[] b, int o)
        {
            return b[o] | b[o + 1] << 8;
        }

        static uint U32(byte[] b, int o)
        {
            return BitConverter.ToUInt32(b, o);
        }

        static byte[] Al(Stream s, long o, int n)
        {
            if (o < 0 || o >= s.Length)
                return new byte[0];
            s.Position = o;
            n = (int)Math.Min(n, s.Length - o);
            var b = new byte[n];
            int i = 0;
            while (i < n)
            {
                int r = s.Read(b, i, n - i);
                if (r <= 0)
                    break;
                i += r;
            }
            return b;
        }

        static bool Es(byte[] b, int o, string m)
        {
            if (o + m.Length > b.Length)
                return false;
            for (int i = 0; i < m.Length; i++)
                if (b[o + i] != (byte)m[i])
                    return false;
            return true;
        }

        static readonly uint[] CrcTablo = Enumerable
            .Range(0, 256)
            .Select(i =>
            {
                uint c = (uint)i;
                for (int j = 0; j < 8; j++)
                    c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
                return c;
            })
            .ToArray();

        static uint Crc(uint c, byte[] b, int o, int n)
        {
            for (int i = o; i < o + n; i++)
                c = CrcTablo[(c ^ b[i]) & 255] ^ (c >> 8);
            return c;
        }

        public static Hukum Bak(Stream s, string uz)
        {
            try
            {
                if (s.Length == 0)
                    return new Hukum(Durum.Bozuk);
                byte[] b = Al(s, 0, 1040);
                if (Es(b, 0, "PK\x03\x04") || Es(b, 0, "PK\x05\x06"))
                    return Zipli.Contains(uz) || Oleli.Contains(uz) || !Belli(uz) ? Zip(s) : Uymuyor;
                if (b.Length > 512 && b[0] == 0xD0 && b[1] == 0xCF && b[2] == 0x11 && b[3] == 0xE0)
                    return Oleli.Contains(uz) || Zipli.Contains(uz) || !Belli(uz) ? Boydan(OleBoyu(s, true), s, false, 4096) : Uymuyor; // parolalı Office belgesi de bu kaptadır
                if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)
                    return Gorsel.Contains(uz) || !Belli(uz) ? Boydan(JpegBoyu(s), s, false, 0) : Uymuyor;
                if (Es(b, 0, "\x89PNG"))
                    return Gorsel.Contains(uz) || !Belli(uz) ? Boydan(PngBoyu(s, true), s, true, 0) : Uymuyor;
                if (Es(b, 0, "GIF8"))
                    return Gorsel.Contains(uz) || !Belli(uz) ? Boydan(GifBoyu(s), s, false, 0) : Uymuyor;
                if (Es(b, 0, "RIFF"))
                    return Boydan(RiffBoyu(s), s, false, 0);
                if (Es(b, 0, "BM") && uz == ".bmp")
                    return Boydan(U32(b, 2), s, false, 0);
                if (Es(b, 0, "7z\xBC\xAF\x27\x1C"))
                    return Yedili(s, b);
                if (Es(b, 0, "Rar!\x1A\x07"))
                    return new Hukum(Durum.Denetlenemedi);
                if (uz == ".pdf" || Es(b, 0, "%PDF-"))
                    return Pdf(s, b);
                if (Filmli.Contains(uz))
                    return Boydan(FilmBoyu(s), s, false, 0);
                if (
                    Metin.Contains(uz)
                    || Oleli.Contains(uz)
                        && b.Length > 1
                        && (b[0] == '<' || b[0] == '{' || b[0] == 0xEF || b[0] == 0xFF || b[0] >= 32 && b[0] < 127)
                )
                    return Yazi(s);
                if (Belli(uz))
                    return Taninan(b) ? Uymuyor : new Hukum(Durum.Bozuk);
                return b.All(x => x == b[0]) && s.Length > 64 ? new Hukum(Durum.Bozuk) : new Hukum(Durum.Denetlenemedi);
            }
            catch (BellekKoptu)
            {
                throw;
            }
            catch (Exception)
            {
                return new Hukum(Durum.Bozuk);
            }
        }

        /// Ya dosyaya yanlış uzantı verilmiş (telefonun .jpg diye kaydettiği HEIC gibi) ya da yerine başka bir dosya yazılmış. Ayırt edilemediği için verilir ama sağlam denmez.
        static readonly Hukum Uymuyor = new Hukum(Durum.Kismi) { BaskaTur = true };
        static readonly string[] Baslar =
        {
            "PK\x03\x04",
            "\xD0\xCF\x11\xE0",
            "\xFF\xD8\xFF",
            "\x89PNG",
            "GIF8",
            "RIFF",
            "BM",
            "7z\xBC\xAF",
            "Rar!",
            "%PDF",
            "\0\0\x01\0",
            "II*\0",
            "MM\0*",
            "8BPS",
            "ID3",
            "OggS",
            "fLaC",
            "\x1A\x45\xDF\xA3",
            "{\\rt",
            "<?xm",
            "<htm",
            "<!DO",
            "<svg",
            "\x1F\x8B",
        };

        /// İçerik, bilinen bir dosya türünün başlangıcı mı?
        public static bool Taninan(byte[] b)
        {
            return Baslar.Any(x => Es(b, 0, x)) || Es(b, 4, "ftyp");
        }

        /// Bu uzantının içeriği tanınabilir bir başlıkla başlamak zorunda mı?
        static bool Belli(string uz)
        {
            return Zipli.Contains(uz)
                || Oleli.Contains(uz)
                || Gorsel.Contains(uz)
                || Filmli.Contains(uz)
                || uz == ".pdf"
                || uz == ".rar"
                || uz == ".7z";
        }

        static Hukum Boydan(long n, Stream s, bool ozetli, long pay)
        {
            return n <= 0 ? new Hukum(Durum.Kismi)
                : n <= s.Length + pay ? new Hukum(Durum.Saglam, n, ozetli)
                : new Hukum(Durum.Kismi, n);
        }

        // ============================================================ yazı
        /// Başında, ortasında ve sonunda yazıya benzemeyen baytlar aranır. Silinmiş flaş alanı baştan sona FF okunur; o da yazı değildir.
        static Hukum Yazi(Stream s)
        {
            byte[] b = Al(s, 0, 4096);
            int tekSifir = 0;
            for (int i = 1; i < b.Length; i += 2)
                if (b[i] == 0)
                    tekSifir++;
            bool buyuk = b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF,
                iki = buyuk || b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE || b.Length > 7 && tekSifir > b.Length / 5; // iki baytlı yazı
            foreach (long o0 in new[] { 0, s.Length / 2, Math.Max(0, s.Length - 65536) }.Distinct())
            {
                long o = iki ? o0 & ~1L : o0;
                byte[] t = Al(s, o, 65536);
                if (t.Length == 0)
                    continue;
                int kotu = 0,
                    birim = t.Length;
                if (iki)
                {
                    birim = Math.Max(1, t.Length / 2);
                    for (int i = 0; i + 1 < t.Length; i += 2)
                    {
                        int c = buyuk ? t[i] << 8 | t[i + 1] : t[i + 1] << 8 | t[i];
                        if (c < 9 || c > 13 && c < 32 || c >= 0xFFFE || c >= 0xE000 && c < 0xF900)
                            kotu++;
                    }
                }
                else
                    foreach (byte x in t)
                        if (x < 9 || x > 13 && x < 32 || x == 0xFF)
                            kotu++;
                if (kotu > birim / 200)
                    return new Hukum(o == 0 ? Durum.Bozuk : Durum.Kismi);
            }
            return new Hukum(Durum.Saglam);
        }

        // ============================================================ ZIP ve Office
        /// Merkez dizindeki her girdiyi açıp sağlama toplamını doğrular.
        static Hukum Zip(Stream s)
        {
            int kn = (int)Math.Min(s.Length, 66000);
            byte[] k = Al(s, s.Length - kn, kn);
            int e = -1;
            for (int i = k.Length - 22; i >= 0; i--)
                if (Es(k, i, "PK\x05\x06"))
                {
                    e = i;
                    break;
                }
            if (e < 0)
                return new Hukum(Durum.Kismi);
            int adet = U16(k, e + 10);
            long mb = U32(k, e + 12),
                mo = U32(k, e + 16),
                dogal = s.Length - kn + e + 22 + U16(k, e + 20);
            if (mo == 0xFFFFFFFF || adet == 0xFFFF)
                return new Hukum(Durum.Denetlenemedi, dogal); // 4 GB üstü arşiv düzeni
            if (mo + mb > s.Length || mb > 64 * 1024 * 1024)
                return new Hukum(Durum.Kismi);
            byte[] m = Al(s, mo, (int)mb);
            int p = 0,
                saglam = 0,
                toplam = 0;
            bool parolali = false;
            var t = new byte[65536];
            for (int i = 0; i < adet; i++)
            {
                if (p + 46 > m.Length || !Es(m, p, "PK\x01\x02"))
                    return new Hukum(Durum.Kismi);
                int bayrak = U16(m, p + 8),
                    yon = U16(m, p + 10);
                uint crc = U32(m, p + 16);
                long cb = U32(m, p + 20),
                    lo = U32(m, p + 42);
                toplam++;
                try
                {
                    byte[] l = Al(s, lo, 30);
                    if (l.Length == 30 && Es(l, 0, "PK\x03\x04"))
                    {
                        if ((bayrak & 1) != 0 || yon != 0 && yon != 8)
                        {
                            parolali = true;
                            saglam++;
                        }
                        else
                        {
                            Stream d = new Kesit(s, lo + 30 + U16(l, 26) + U16(l, 28), cb);
                            if (yon == 8)
                                d = new DeflateStream(d, CompressionMode.Decompress);
                            uint c = 0xFFFFFFFF;
                            int n;
                            while ((n = d.Read(t, 0, t.Length)) > 0)
                                c = Crc(c, t, 0, n);
                            if (~c == crc)
                                saglam++;
                        }
                    }
                }
                catch (InvalidDataException) { }
                p += 46 + U16(m, p + 28) + U16(m, p + 30) + U16(m, p + 32);
            }
            if (saglam != toplam)
                return new Hukum(Durum.Kismi, dogal);
            return new Hukum(parolali ? Durum.Denetlenemedi : Durum.Saglam, dogal, !parolali);
        }

        /// Sıkıştırılmış belgenin gerçek türü.
        public static string ZipTuru(byte[] b)
        {
            string t = Encoding.ASCII.GetString(b);
            Func<string, bool> v = x => t.IndexOf(x, StringComparison.Ordinal) >= 0;
            return v("word/") ? ".docx"
                : v("xl/") ? ".xlsx"
                : v("ppt/") ? ".pptx"
                : v("opendocument.text") ? ".odt"
                : v("opendocument.spreadsheet") ? ".ods"
                : ".zip";
        }

        /// Girdiden girdiye atlayarak arşivin sonunu bulur; bozuk arşivde hemen durur, yüzlerce megabaytı boşuna okumaz.
        public static long ZipBoyu(Stream s, Func<bool> dur)
        {
            long o = 0;
            const long Butce = 64L << 20;
            for (int i = 0; i < 200000 && !dur(); i++)
            {
                byte[] h = Al(s, o, 46);
                if (h.Length < 22)
                    return -1;
                if (Es(h, 0, "PK\x05\x06"))
                    return o + 22 + U16(h, 20);
                if (h.Length < 46)
                    return -1;
                if (Es(h, 0, "PK\x01\x02"))
                {
                    o += 46 + U16(h, 28) + U16(h, 30) + U16(h, 32);
                    continue;
                }
                if (!Es(h, 0, "PK\x03\x04"))
                    return -1;
                long veri = o + 30 + U16(h, 26) + U16(h, 28),
                    cb = U32(h, 18);
                if ((U16(h, 6) & 8) == 0 || cb > 0)
                {
                    o = veri + cb;
                    if ((U16(h, 6) & 8) != 0)
                    {
                        byte[] a = Al(s, o, 4);
                        if (Es(a, 0, "PK\x07\x08"))
                            o += 16;
                        else if (!Es(a, 0, "PK"))
                            o += 12;
                    }
                    continue;
                }
                // Boyu yazılmamış girdi: hemen ardındaki imzaya kadar aranır.
                long bulunan = -1;
                for (long q = veri; q < veri + Butce && bulunan < 0 && !dur(); q += (1 << 20) - 4)
                {
                    byte[] t = Al(s, q, 1 << 20);
                    if (t.Length < 4)
                        break;
                    for (int j = 0; j + 4 <= t.Length; j++)
                        if (
                            t[j] == 'P'
                            && t[j + 1] == 'K'
                            && (t[j + 2] == 7 && t[j + 3] == 8 || t[j + 2] == 3 && t[j + 3] == 4 || t[j + 2] == 1 && t[j + 3] == 2)
                        )
                        {
                            bulunan = q + j;
                            break;
                        }
                }
                if (bulunan < 0)
                    return -1;
                o = bulunan;
                if (Es(Al(s, o, 4), 0, "PK\x07\x08"))
                    o += 16;
            }
            return -1;
        }

        // ============================================================ PDF
        /// Baş ve son düzgün olsa da ortası ezilmiş olabilir. Dizindeki her nesnenin gerçekten yazıldığı yerde durduğuna ve sıkıştırılmış akışların açıldığına bakılır.
        static Hukum Pdf(Stream s, byte[] bas)
        {
            if (Imza.Ara(bas, Encoding.ASCII.GetBytes("%PDF-"), 0) < 0)
                return new Hukum(Durum.Bozuk);
            long dogal,
                dizin = PdfDizinYeri(s, s.Length, out dogal);
            if (dizin < 0)
                return new Hukum(Durum.Kismi);
            var yer = new Dictionary<int, long>();
            bool sifreli;
            return new Hukum(PdfDizin(s, dizin, yer, out sifreli) && PdfNesneleri(s, yer, sifreli) ? Durum.Saglam : Durum.Kismi, dogal);
        }

        /// Dosyanın "son" baytında bitmiş olabilir mi? Bakılan yerdeki "%%EOF"tan geriye gidip dizinin gösterdiği konumu denetler; dizinin yerini, tutmuyorsa -1 döndürür.
        public static long PdfDizinYeri(Stream s, long son, out long dogal)
        {
            dogal = 0;
            long ko = Math.Max(0, son - 8192);
            string k = Temizleyici.HostsKod.GetString(Al(s, ko, (int)(son - ko)));
            int e = k.LastIndexOf("%%EOF", StringComparison.Ordinal),
                x = e < 0 ? -1 : k.LastIndexOf("startxref", e, StringComparison.Ordinal);
            if (x < 0)
                return -1;
            var sayi = new string(k.Substring(x + 9).SkipWhile(c => c < '0' || c > '9').TakeWhile(c => c >= '0' && c <= '9').ToArray());
            long o;
            if (!long.TryParse(sayi, NumberStyles.None, CultureInfo.InvariantCulture, out o) || o >= son)
                return -1;
            dogal = ko + e + 5;
            string y = Temizleyici.HostsKod.GetString(Al(s, o, 64)).TrimStart('\r', '\n', ' ', '\t', '\0');
            return
                y.StartsWith("xref", StringComparison.Ordinal)
                || y.Length > 0 && y[0] >= '0' && y[0] <= '9' && y.IndexOf("obj", StringComparison.Ordinal) > 0
                ? o
                : -1;
        }

        /// PDF sözdizimini baştan sona okuyan küçük okuyucu.
        class PdfOkur
        {
            readonly Stream s;
            byte[] b = new byte[0];
            long bas;
            int i;

            public PdfOkur(Stream s, long o)
            {
                this.s = s;
                bas = o;
            }

            public long Yer
            {
                get { return bas + i; }
            }

            int Bak()
            {
                if (i >= b.Length)
                {
                    bas += b.Length;
                    b = Al(s, bas, 16384);
                    i = 0;
                    if (b.Length == 0)
                        return -1;
                }
                return b[i];
            }

            static bool Bosluk(int c)
            {
                return c == 0 || c == 9 || c == 10 || c == 12 || c == 13 || c == 32;
            }

            public string Sozcuk()
            {
                int c;
                while (Bosluk(c = Bak()))
                    i++;
                var t = new StringBuilder();
                while (c >= 0 && !Bosluk(c) && "<>[]()/%".IndexOf((char)c) < 0 && t.Length < 64)
                {
                    t.Append((char)c);
                    i++;
                    c = Bak();
                }
                return t.ToString();
            }

            /// "&lt;&lt; … &gt;&gt;" sözlüğünü iç içe olanlarıyla birlikte alır; yoksa null.
            public string Sozluk()
            {
                int c,
                    derin = 0,
                    onceki = 0;
                while (Bosluk(c = Bak()))
                    i++;
                if (c != '<')
                    return null;
                var t = new StringBuilder();
                while ((c = Bak()) >= 0 && t.Length < 1 << 20)
                {
                    i++;
                    t.Append((char)c);
                    if (c == '(')
                    {
                        int d = 1;
                        bool kacis = false;
                        while (d > 0 && (c = Bak()) >= 0)
                        {
                            i++;
                            if (kacis)
                                kacis = false;
                            else if (c == '\\')
                                kacis = true;
                            else if (c == '(')
                                d++;
                            else if (c == ')')
                                d--;
                        }
                        onceki = 0;
                        continue;
                    }
                    if (c == '<' && onceki == '<')
                    {
                        derin++;
                        onceki = 0;
                    }
                    else if (c == '>' && onceki == '>')
                    {
                        if (--derin == 0)
                            return t.ToString();
                        onceki = 0;
                    }
                    else
                        onceki = c;
                }
                return null;
            }
        }

        static bool Sayi(string sozluk, string ad, out long n)
        {
            n = 0;
            for (int i = sozluk.IndexOf(ad, StringComparison.Ordinal); i >= 0; i = sozluk.IndexOf(ad, i + 1, StringComparison.Ordinal))
            {
                int j = i + ad.Length;
                if (j < sozluk.Length && char.IsLetterOrDigit(sozluk[j]))
                    continue;
                while (j < sozluk.Length && sozluk[j] <= ' ')
                    j++;
                int k = j;
                while (k < sozluk.Length && sozluk[k] >= '0' && sozluk[k] <= '9')
                    k++;
                return k > j && long.TryParse(sozluk.Substring(j, k - j), NumberStyles.None, CultureInfo.InvariantCulture, out n);
            }
            return false;
        }

        static List<long> Dizi(string sozluk, string ad)
        {
            int i = sozluk.IndexOf(ad, StringComparison.Ordinal),
                a = i < 0 ? -1 : sozluk.IndexOf('[', i),
                b = a < 0 ? -1 : sozluk.IndexOf(']', a);
            if (b < 0)
                return null;
            var l = new List<long>();
            long n;
            foreach (
                string x in sozluk
                    .Substring(a + 1, b - a - 1)
                    .Split(new[] { ' ', '\r', '\n', '\t', '\0' }, StringSplitOptions.RemoveEmptyEntries)
            )
            {
                if (!long.TryParse(x, NumberStyles.None, CultureInfo.InvariantCulture, out n))
                    return null;
                l.Add(n);
            }
            return l;
        }

        /// Dizin zincirini izler, her nesnenin dosyadaki yerini toplar. En yeni bölüm önce gelir; bir nesne için ilk görülen geçerlidir.
        static bool PdfDizin(Stream s, long ilk, Dictionary<int, long> yer, out bool sifreli)
        {
            sifreli = false;
            var sira = new Queue<long>();
            sira.Enqueue(ilk);
            var g = new HashSet<long>();
            while (sira.Count > 0 && g.Count < 500)
            {
                long o = sira.Dequeue(),
                    n;
                if (!g.Add(o))
                    continue;
                if (o < 0 || o >= s.Length)
                    return false;
                var r = new PdfOkur(s, o);
                string t = r.Sozcuk(),
                    d = t == "xref" ? EskiDizin(r, yer) : YeniDizin(s, r, yer);
                if (d == null)
                    return false;
                if (d.IndexOf("/Encrypt", StringComparison.Ordinal) >= 0)
                    sifreli = true;
                if (Sayi(d, "/XRefStm", out n))
                    sira.Enqueue(n);
                if (Sayi(d, "/Prev", out n))
                    sira.Enqueue(n);
            }
            return yer.Count > 0;
        }

        static string EskiDizin(PdfOkur r, Dictionary<int, long> yer)
        {
            for (string t = r.Sozcuk(); t != "trailer"; t = r.Sozcuk())
            {
                int bas,
                    adet;
                if (
                    !int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out bas)
                    || !int.TryParse(r.Sozcuk(), NumberStyles.None, CultureInfo.InvariantCulture, out adet)
                    || adet > 10000000
                )
                    return null;
                for (int i = 0; i < adet; i++)
                {
                    long k;
                    string a = r.Sozcuk();
                    r.Sozcuk();
                    string f = r.Sozcuk();
                    if (f != "n" && f != "f" || !long.TryParse(a, NumberStyles.None, CultureInfo.InvariantCulture, out k))
                        return null;
                    if (!yer.ContainsKey(bas + i))
                        yer[bas + i] = f == "n" ? k : -1;
                }
            }
            return r.Sozluk();
        }

        static string YeniDizin(Stream s, PdfOkur r, Dictionary<int, long> yer)
        {
            r.Sozcuk();
            if (r.Sozcuk() != "obj")
                return null;
            string d = r.Sozluk();
            if (d == null || d.IndexOf("/XRef", StringComparison.Ordinal) < 0)
                return null;
            var w = Dizi(d, "/W");
            if (w == null || w.Count < 3 || w.Any(x => x > 8))
                return null;
            long boy,
                on,
                sutun,
                adet;
            if (!Sayi(d, "/Length", out boy))
                return null;
            byte[] v = Akis(s, r, boy, d.IndexOf("/FlateDecode", StringComparison.Ordinal) >= 0);
            if (v == null)
                return null;
            if (Sayi(d, "/Predictor", out on) && on >= 10)
            {
                if (!Sayi(d, "/Columns", out sutun))
                    sutun = 1;
                v = OnceliGeriAl(v, (int)sutun);
            }
            var ix = Dizi(d, "/Index");
            if (ix == null)
            {
                if (!Sayi(d, "/Size", out adet))
                    return null;
                ix = new List<long> { 0, adet };
            }
            int en = (int)(w[0] + w[1] + w[2]),
                p = 0;
            if (en == 0)
                return null;
            for (int q = 0; q + 1 < ix.Count; q += 2)
            for (long i = 0; i < ix[q + 1] && p + en <= v.Length; i++, p += en)
            {
                long tur = w[0] == 0 ? 1 : 0,
                    k = 0;
                for (int j = 0; j < w[0]; j++)
                    tur = tur << 8 | v[p + j];
                for (int j = 0; j < w[1]; j++)
                    k = k << 8 | v[p + (int)w[0] + j];
                int no = (int)(ix[q] + i);
                if (!yer.ContainsKey(no))
                    yer[no] = tur == 1 ? k : -1;
            }
            return d;
        }

        /// Okuyucunun durduğu yerdeki "stream" verisi; sıkıştırılmışsa açılmış hâli. Açılamıyorsa null.
        static byte[] Akis(Stream s, PdfOkur r, long boy, bool sikisik)
        {
            if (r.Sozcuk() != "stream")
                return null;
            long o = r.Yer;
            byte[] e = Al(s, o, 2);
            if (e.Length < 2)
                return null;
            if (e[0] == '\r')
                o++;
            if (e[0] == '\n' || e[0] == '\r' && e[1] == '\n')
                o++;
            if (boy < 0 || boy > 64 << 20 || o + boy > s.Length)
                return null;
            if (!sikisik)
                return Al(s, o, (int)boy);
            try
            {
                using (var d = new DeflateStream(new Kesit(s, o + 2, boy - 2), CompressionMode.Decompress))
                using (var m = new MemoryStream())
                {
                    var t = new byte[65536];
                    int n;
                    while ((n = d.Read(t, 0, t.Length)) > 0 && m.Length < 256 << 20)
                        m.Write(t, 0, n);
                    return m.ToArray();
                }
            }
            catch (BellekKoptu)
            {
                throw;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// PNG tarzı satır öncesi farkları toplar (PDF dizinleri bununla küçültülür).
        static byte[] OnceliGeriAl(byte[] v, int sutun)
        {
            if (sutun <= 0)
                return v;
            int satir = v.Length / (sutun + 1);
            var c = new byte[satir * sutun];
            for (int y = 0; y < satir; y++)
            for (int x = 0; x < sutun; x++)
            {
                int f = v[y * (sutun + 1)],
                    h = v[y * (sutun + 1) + 1 + x],
                    sol = x > 0 ? c[y * sutun + x - 1] : 0,
                    ust = y > 0 ? c[(y - 1) * sutun + x] : 0,
                    capraz = x > 0 && y > 0 ? c[(y - 1) * sutun + x - 1] : 0,
                    p = sol + ust - capraz,
                    a = Math.Abs(p - sol),
                    b = Math.Abs(p - ust),
                    d = Math.Abs(p - capraz);
                c[y * sutun + x] = (byte)(
                    h
                    + (
                        f == 1 ? sol
                        : f == 2 ? ust
                        : f == 3 ? (sol + ust) / 2
                        : f == 4
                            ? a <= b && a <= d ? sol
                                : b <= d ? ust
                                : capraz
                        : 0
                    )
                );
            }
            return c;
        }

        static bool PdfNesneleri(Stream s, Dictionary<int, long> yer, bool sifreli)
        {
            var l = yer.Where(x => x.Value > 0).OrderBy(x => x.Value).ToList();
            int adim = Math.Max(1, l.Count / 20000),
                iyi = 0,
                kotu = 0;
            long okunan = 0;
            for (int i = 0; i < l.Count; i += adim)
            {
                var r = new PdfOkur(s, l[i].Value);
                long no;
                // Numarasına bakılmaz: birçok belge tarayıcısı dizini 0 yerine 1'den başlatır, dosya yine de sağlamdır.
                if (
                    !long.TryParse(r.Sozcuk(), NumberStyles.None, CultureInfo.InvariantCulture, out no)
                    || r.Sozcuk().Length == 0
                    || r.Sozcuk() != "obj"
                )
                {
                    kotu++;
                    continue;
                }
                iyi++;
                if (sifreli || okunan > 64 << 20)
                    continue;
                string d = r.Sozluk();
                long boy;
                // Yalnız tek süzgeçli ve boyu doğrudan yazılmış akış açılır; ötekiler için yerinin doğru olması yeter.
                if (
                    d == null
                    || d.IndexOf("/FlateDecode", StringComparison.Ordinal) < 0
                    || d.IndexOf("Decode", d.IndexOf("/FlateDecode", StringComparison.Ordinal) + 12, StringComparison.Ordinal) >= 0
                        && d.IndexOf("/DecodeParms", StringComparison.Ordinal) < 0
                    || d.IndexOf("/ASCII", StringComparison.Ordinal) >= 0
                    || d.IndexOf("/DCTDecode", StringComparison.Ordinal) >= 0
                    || DolayliBoy(d)
                    || !Sayi(d, "/Length", out boy)
                    || boy < 8
                    || boy > 16 << 20
                )
                    continue;
                okunan += boy;
                if (Akis(s, r, boy, true) == null)
                    return false;
            }
            return iyi > 0 && (kotu == 0 || kotu <= 2 && kotu * 100 <= iyi); // bazı programlar kullanılmayan nesneyi dizinde yanlış bırakır
        }

        /// "/Length 12 0 R": boy başka bir nesnede yazılı.
        static bool DolayliBoy(string d)
        {
            int i = d.IndexOf("/Length", StringComparison.Ordinal);
            if (i < 0)
                return false;
            var p = d.Substring(i + 7, Math.Min(40, d.Length - i - 7))
                .Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            return p.Length > 2 && p[2].StartsWith("R", StringComparison.Ordinal);
        }

        // ============================================================ görsel, film, eski Office
        const long EnBuyukFoto = 256L << 20;

        public static long JpegBoyu(Stream s)
        {
            byte[] b = Al(s, 0, 4);
            if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8 || b[2] != 0xFF)
                return -1;
            long o = 2;
            bool sof = false;
            var t = new byte[65536];
            while (o + 2 <= s.Length && o < EnBuyukFoto)
            {
                byte[] m = Al(s, o, 4);
                if (m.Length < 2 || m[0] != 0xFF)
                    return -1;
                if (m[1] == 0xFF)
                {
                    o++;
                    if (o > 65536 + 65536)
                        return -1;
                    continue;
                }
                if (m[1] == 0xD9)
                    return sof ? o + 2 : -1;
                if (m.Length < 4 || m[1] < 2 || m[1] >= 0xD0 && m[1] <= 0xD8)
                    return -1; // burada başka bir fotoğraf başlıyorsa bu dosya yarımdır
                if (m[1] >= 0xC0 && m[1] <= 0xCF && m[1] != 0xC4 && m[1] != 0xC8 && m[1] != 0xCC)
                    sof = true;
                int n = m[2] << 8 | m[3];
                if (n < 2)
                    return -1;
                o += 2 + n;
                if (m[1] != 0xDA)
                    continue;
                if (!sof)
                    return -1;
                // Sıkıştırılmış veri: bir sonraki gerçek işaretçiye kadar. Uzun FF dizisi verinin bittiğini gösterir (silinmiş flaş alanı FF okunur).
                // Uzun sıfır dizisi tek renkli büyük alanlarda olağandır; ama tam sektör sınırında başlayıp sektör sınırında bitiyorsa dosyanın ortasında boşluk vardır.
                bool ff = false,
                    bulundu = false;
                int ayni = 0;
                byte son = 0;
                long dizi = 0;
                while (!bulundu && o < s.Length && o < EnBuyukFoto)
                {
                    s.Position = o;
                    int r = s.Read(t, 0, t.Length);
                    if (r <= 0)
                        return -1;
                    for (int i = 0; i < r; i++)
                    {
                        byte c = t[i];
                        if (c == son && (c == 0 || c == 0xFF))
                        {
                            if (ayni++ == 0)
                                dizi = o + i - 1;
                            if (ayni > (c == 0 ? 8 << 20 : 2048))
                                return -1;
                        }
                        else
                        {
                            if (ayni > 2048 && (dizi + 8 & 511) <= 8 && (o + i & 511) <= 8)
                                return -1;
                            ayni = 0;
                        }
                        son = c;
                        if (ff)
                        {
                            if (c == 0 || c >= 0xD0 && c <= 0xD7)
                                ff = false;
                            else if (c != 0xFF)
                            {
                                o += i - 1;
                                bulundu = true;
                                break;
                            }
                        }
                        else if (c == 0xFF)
                            ff = true;
                    }
                    if (!bulundu)
                        o += r;
                }
                if (!bulundu)
                    return -1;
            }
            return -1;
        }

        public static long PngBoyu(Stream s, bool crc)
        {
            byte[] b = Al(s, 0, 16);
            if (b.Length < 16 || !Es(b, 0, "\x89PNG") || !Es(b, 12, "IHDR"))
                return -1;
            long o = 8;
            while (o + 12 <= s.Length)
            {
                byte[] h = Al(s, o, 8);
                long n = (long)h[0] << 24 | (long)h[1] << 16 | (long)h[2] << 8 | h[3];
                if (n > 128 << 20 || o + 12 + n > s.Length)
                    return -1;
                for (int i = 4; i < 8; i++)
                    if (h[i] < 65 || h[i] > 122)
                        return -1;
                if (crc)
                {
                    byte[] v = Al(s, o + 4, (int)n + 8);
                    if (v.Length < n + 8)
                        return -1;
                    uint c = ~Crc(0xFFFFFFFF, v, 0, (int)n + 4),
                        d = (uint)(v[n + 4] << 24 | v[n + 5] << 16 | v[n + 6] << 8 | v[n + 7]);
                    if (c != d)
                        return -1;
                }
                o += 12 + n;
                if (Es(h, 4, "IEND"))
                    return o;
            }
            return -1;
        }

        static long GifBoyu(Stream s)
        {
            byte[] b = Al(s, 0, 13);
            if (b.Length < 13)
                return -1;
            long o = 13 + ((b[10] & 0x80) != 0 ? 3L << ((b[10] & 7) + 1) : 0);
            for (int i = 0; i < 100000; i++)
            {
                byte[] h = Al(s, o, 10);
                if (h.Length == 0)
                    return -1;
                if (h[0] == 0x3B)
                    return o + 1;
                if (h[0] == 0x21)
                    o += 2;
                else if (h[0] == 0x2C && h.Length == 10)
                    o += 11 + ((h[9] & 0x80) != 0 ? 3L << ((h[9] & 7) + 1) : 0);
                else
                    return -1;
                while (true)
                {
                    byte[] n = Al(s, o, 1);
                    if (n.Length == 0)
                        return -1;
                    o += 1 + n[0];
                    if (n[0] == 0)
                        break;
                }
            }
            return -1;
        }

        static long RiffBoyu(Stream s)
        {
            long o = 0;
            while (true)
            {
                byte[] h = Al(s, o, 8);
                if (h.Length < 8 || !Es(h, 0, "RIFF"))
                    break;
                long n = U32(h, 4);
                if (n < 4)
                    return -1;
                o += 8 + n + (n & 1);
                if (o > s.Length)
                    return o - (n & 1);
            }
            return o > 0 ? o : -1;
        }

        static Hukum Yedili(Stream s, byte[] b)
        {
            if (b.Length < 32 || ~Crc(0xFFFFFFFF, b, 12, 20) != U32(b, 8))
                return new Hukum(Durum.Bozuk);
            long o = 32 + BitConverter.ToInt64(b, 12),
                n = BitConverter.ToInt64(b, 20);
            if (o < 32 || n < 0 || o + n > s.Length)
                return new Hukum(Durum.Kismi);
            if (n > 64 << 20)
                return new Hukum(Durum.Denetlenemedi, o + n);
            // Yalnız baş ve dizin sağlama toplamı taşır; ortadaki veri açılmadan bilinemez.
            byte[] h = Al(s, o, (int)n);
            return ~Crc(0xFFFFFFFF, h, 0, h.Length) == U32(b, 28) ? new Hukum(Durum.Denetlenemedi, o + n) : new Hukum(Durum.Kismi, o + n);
        }

        /// Sektör tablosundaki son dolu sektöre göre dosya boyu.
        public static long OleBoyu(Stream s, bool denetle)
        {
            byte[] h = Al(s, 0, 512);
            if (h.Length < 512)
                return -1;
            int us = U16(h, 30);
            if (us != 9 && us != 12)
                return -1;
            int ss = 1 << us,
                fs = BitConverter.ToInt32(h, 44);
            if (fs <= 0 || fs > 65536)
                return -1;
            var fat = new List<int>();
            for (int i = 0; i < 109 && fat.Count < fs; i++)
            {
                int x = BitConverter.ToInt32(h, 76 + i * 4);
                if (x >= 0)
                    fat.Add(x);
            }
            int dif = BitConverter.ToInt32(h, 68);
            for (int k = 0; k < 4096 && dif >= 0 && fat.Count < fs; k++)
            {
                byte[] d = Al(s, (dif + 1L) * ss, ss);
                if (d.Length < ss)
                    return -1;
                for (int i = 0; i < ss / 4 - 1 && fat.Count < fs; i++)
                {
                    int x = BitConverter.ToInt32(d, i * 4);
                    if (x >= 0)
                        fat.Add(x);
                }
                dif = BitConverter.ToInt32(d, ss - 4);
            }
            long son = -1;
            int no = 0;
            foreach (int f in fat)
            {
                byte[] d = Al(s, (f + 1L) * ss, ss);
                if (d.Length < ss)
                    return -1;
                for (int i = 0; i < ss / 4; i++, no++)
                {
                    int x = BitConverter.ToInt32(d, i * 4);
                    if (x != -1)
                        son = no;
                    if (x < -4 || x > 1 << 26)
                        return -1;
                }
            }
            if (son < 0)
                return -1;
            if (denetle)
            {
                byte[] k = Al(s, (BitConverter.ToInt32(h, 48) + 1L) * ss, 64);
                if (k.Length < 22 || k[0] != 'R' || k[2] != 'o')
                    return -1;
            }
            return (son + 2) * ss;
        }

        /// MP4, MOV, 3GP ve HEIC: kutu zinciri. Eski QuickTime dosyalarında "ftyp" kutusu olmaz.
        public static long FilmBoyu(Stream s)
        {
            const string iyi = "ftyp moov mdat free skip wide uuid moof mfra sidx styp meta pnot udta PICT ";
            long o = 0;
            bool ftyp = false,
                moov = false,
                mdat = false,
                meta = false;
            while (o + 8 <= s.Length)
            {
                byte[] h = Al(s, o, 16);
                if (h.Length < 8)
                    break;
                long n = (long)h[0] << 24 | (long)h[1] << 16 | (long)h[2] << 8 | h[3];
                string t = Encoding.ASCII.GetString(h, 4, 4);
                // Üreticiler kendi kutularını da koyar (iPhone "beam", Windows Ses Kaydedici "pdin"). Dosya tamamlandıktan sonra ise yalnız bilinen kutular sürdürür; yoksa arkasındaki artık veri de dosya sanılırdı.
                if (
                    iyi.IndexOf(t + " ", StringComparison.Ordinal) < 0 && (moov && mdat || o == 0 || !t.All(x => x > 32 && x < 127))
                    || t.IndexOf(' ') >= 0
                )
                    break;
                if (n == 1 && h.Length == 16)
                {
                    n = 0;
                    for (int i = 8; i < 16; i++)
                        n = n << 8 | h[i];
                }
                else if (n == 0 && t == "mdat")
                    n = s.Length - o;
                if (n < 8 || n > 1L << 42)
                    break;
                if (t == "ftyp")
                    ftyp = true;
                if (t == "moov")
                    moov = true;
                if (t == "mdat")
                    mdat = true;
                if (t == "meta")
                    meta = true;
                o += n;
            }
            return moov && mdat || ftyp && meta && mdat || ftyp && moov ? o : -1;
        }
    }
}

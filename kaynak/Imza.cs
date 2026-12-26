using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace MusallatSilici
{
    /// Çalıştırılabilir dosyanın çalıştırılmadan okunan kimliği.
    class PeBilgi
    {
        public bool Pe,
            Dll,
            Vb6,
            Rmnet,
            ImzaAlani;
        public string Sha256,
            Sha1,
            Md5;
        public Dictionary<string, string> Surum = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    static class Imza
    {
        // Yayımlanmış laboratuvar raporlarındaki örnekler (ANY.RUN, Hybrid Analysis, herdProtect, Reason, Greatis).
        static readonly HashSet<string> BilinenOzet = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "d98ca9de107c1f0c55d62a48d2af195269d3bf2a164595e2e33d57b4ff975a2b",
            "c965c7308ea7659180465a2746a984f03ccc6588421eb53c5e19b9b8e6eb303c",
            "49a619149b838bad5286d4a23083117cbe042109e91db19bfdb8d142096b98e8",
            "d4d391181df52ea7fd8d6785b2333545cf70512c9e9b6f53413cda0263da90fe",
            "a7dda864a22419f96d036806a1f4d1445f3af731",
            "85f64eb64165592cab1ee1dfa09a06da47790fe2",
            "55c38db4b199f52bd5fe466746852a6c",
            "7d7ffedf21f5f2dd6c1e905247ca690b",
            "18bfe9fe280f30b47743f7583bb640f2",
            "bdc66c80909513a53bf2cec2104e079a",
        };

        // Yazarın dosyaya bıraktığı imza. Kendi silicisi de kopyaları bununla tanıyordu. Ters yazılı: program kendini işaretlemesin.
        static readonly string Damga = Ters("x_0r3z");
        public static readonly string VirusAdi = Ters("TaLLasuM");

        static string Ters(string s)
        {
            return new string(s.Reverse().ToArray());
        }

        /// Virüsün ve yakın akrabalarının kullandığı sabit adlar (uzantısız).
        public static readonly HashSet<string> BilinenAdlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            VirusAdi,
            VirusAdi + "mgr",
            "Özel Dosyalar",
            "Ozel Dosyalar",
            "Yeni Klasör",
            "Yeni Klasor",
            "yeniklasör",
            "yeniklasörr",
            "New Folder",
            "NewFolder",
            "Gulkiz",
            "Gülkız",
            "Gülkızı",
            "Gulkizi",
            "autorun.inf",
            "SystemVolumeInformation",
            "System Volume Information",
            "bdsanitize2.dir",
        };

        public static readonly HashSet<string> CalisanUzanti = new HashSet<string> { ".exe", ".scr", ".com", ".pif" };
        public static readonly HashSet<string> BetikUzanti = new HashSet<string>
        {
            ".vbs",
            ".vbe",
            ".js",
            ".jse",
            ".wsf",
            ".wsh",
            ".hta",
            ".ps1",
            ".cmd",
            ".bat",
        };

        // Windows ve başka sistemlerin kendi gizli ögeleri: gizliliği kaldırılmaz.
        static readonly HashSet<string> SistemAdlari = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System Volume Information",
            "$RECYCLE.BIN",
            "RECYCLER",
            "RECYCLED",
            "desktop.ini",
            "Thumbs.db",
            "ehthumbs.db",
            "autorun.inf",
            "IndexerVolumeGuid",
            "WPSettings.dat",
            "Recovery",
            "Config.Msi",
            "MSOCache",
            "ProgramData",
            "Boot",
            "bootmgr",
            "BOOTNXT",
            "BOOTSECT.BAK",
            "EFI",
            "pagefile.sys",
            "hiberfil.sys",
            "swapfile.sys",
            "DumpStack.log",
            "DumpStack.log.tmp",
            "Documents and Settings",
            "Program Files",
            "Windows",
            "PerfLogs",
            "LOST.DIR",
            "WindowsApps",
            "WpSystem",
            "WUDownloadCache",
            "AppData",
            "MSDOS.SYS",
            "IO.SYS",
            "ntldr",
            "NTDETECT.COM",
            "boot.ini",
            "found.000",
            "OneDriveTemp",
        };

        // Bellekte gerçekten sisteme ait olan ögeler. Liste bilerek kısa: virüsün gizlediği "Boot" ya da "Windows" adlı klasör de kullanıcınındır.
        static readonly HashSet<string> BellekAdlari = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "System Volume Information",
            "$RECYCLE.BIN",
            "RECYCLER",
            "RECYCLED",
            "desktop.ini",
            "Thumbs.db",
            "ehthumbs.db",
            "autorun.inf",
            "IndexerVolumeGuid",
            "WPSettings.dat",
            "LOST.DIR",
            "WindowsApps",
            "WpSystem",
            "WUDownloadCache",
            "MSOCache",
            "autorun.ico",
            ".Trashes",
            ".Spotlight-V100",
            ".fseventsd",
            ".TemporaryItems",
            ".DS_Store",
            ".apdisk",
            ".metadata_never_index",
            "Folder.jpg",
        };

        public static bool SistemOgesi(string ad, bool bellek)
        {
            if (
                ad.StartsWith("AlbumArt", StringComparison.OrdinalIgnoreCase) && ad.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
                || ad.Equals("Folder.jpg", StringComparison.OrdinalIgnoreCase)
            )
                return true; // Media Player bunları kendisi gizler
            if (!bellek)
                return SistemOgesi(ad);
            return BellekAdlari.Contains(ad)
                || ad.StartsWith("~$", StringComparison.Ordinal)
                || ad.StartsWith("._", StringComparison.Ordinal)
                || ad.StartsWith(".Trash-", StringComparison.Ordinal)
                || ad.StartsWith("found.", StringComparison.OrdinalIgnoreCase);
        }

        /// Bir programın yanında duran, onunla aynı adı taşıyan ayar ve veri dosyaları. Kendini çoğaltan virüsün böyle eşlikçisi olmaz.
        static readonly HashSet<string> EslikciDegil = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".exe",
            ".scr",
            ".com",
            ".pif",
            ".lnk",
            ".url",
        };

        /// yalnizAdas: klasördeki herhangi bir kitaplık yetmez, eşlikçi programın kendi adını taşımalı.
        public static bool UygulamaKlasoru(string govde, IEnumerable<Giris> icerik, bool yalnizAdas = false)
        {
            foreach (var g in icerik)
            {
                if (g.Klasor)
                {
                    if (g.Ad.Equals(govde + "_Data", StringComparison.OrdinalIgnoreCase))
                        return true;
                    continue;
                }
                string uz = Dosya.Uzanti(g.Ad);
                if (uz == ".dll" && !yalnizAdas)
                    return true;
                if (
                    g.Ad.Length > govde.Length + 1
                    && g.Ad[govde.Length] == '.'
                    && g.Ad.StartsWith(govde, StringComparison.OrdinalIgnoreCase)
                    && !EslikciDegil.Contains(uz)
                    && !Kurtarici.Belgeler.Contains(uz)
                )
                    return true;
            }
            return false;
        }

        /// Klasörün adına eklenen {…} kimliği onu Çöp Kutusu ya da Denetim Masası gibi açtırır, içindekiler görünmez.
        public static readonly Regex KimlikEki = new Regex(@"\.\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\}$");
        public static readonly Regex CopAdi = new Regex(
            @"^(\$?RECYCLE[RD]?(\.BIN)?|\$RECYCLE\.BIN|Recycled)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

        public static bool SistemOgesi(string ad)
        {
            return SistemAdlari.Contains(ad)
                || ad.StartsWith(".", StringComparison.Ordinal)
                || ad.StartsWith("$", StringComparison.Ordinal)
                || ad.StartsWith("~$", StringComparison.Ordinal)
                || ad.StartsWith("ntuser", StringComparison.OrdinalIgnoreCase)
                || ad.StartsWith("found.", StringComparison.OrdinalIgnoreCase)
                || ad.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase);
        }

        /// Büyük programlarda ve kitaplıklarda yalnız bölüm tablosuna bakar: Ramnit kendini ".rmnet" adlı bölümle ekler.
        public static bool RamnitBolumu(byte[] b)
        {
            if (b.Length < 512 || b[0] != 'M' || b[1] != 'Z')
                return false;
            int pe = BitConverter.ToInt32(b, 0x3C);
            if (pe < 0x40 || pe > b.Length - 24 || b[pe] != 'P')
                return false;
            int n = BitConverter.ToUInt16(b, pe + 6),
                o = pe + 24 + BitConverter.ToUInt16(b, pe + 20);
            for (int i = 0; i < n && o + 8 <= b.Length; i++, o += 40)
                if (Encoding.ASCII.GetString(b, o, 8).TrimEnd('\0') == ".rmnet")
                    return true;
            return false;
        }

        public static PeBilgi Incele(byte[] b)
        {
            var r = new PeBilgi();
            if (b.Length < 256 || b[0] != 'M' || b[1] != 'Z')
                return r;
            int pe = BitConverter.ToInt32(b, 0x3C);
            if (pe < 0x40 || pe > b.Length - 120 || b[pe] != 'P' || b[pe + 1] != 'E')
                return r;
            r.Pe = true;
            r.Dll = (BitConverter.ToUInt16(b, pe + 22) & 0x2000) != 0;
            int bolum = BitConverter.ToUInt16(b, pe + 6),
                opt = BitConverter.ToUInt16(b, pe + 20),
                oh = pe + 24;
            bool p64 = BitConverter.ToUInt16(b, oh) == 0x20B;
            int guv = oh + (p64 ? 112 : 96) + 4 * 8;
            if (guv + 8 <= b.Length && opt > guv - oh)
                r.ImzaAlani = BitConverter.ToInt32(b, guv) != 0 && BitConverter.ToInt32(b, guv + 4) != 0;
            for (int i = 0; i < bolum; i++)
            {
                int o = oh + opt + i * 40;
                if (o + 8 > b.Length)
                    break;
                if (Encoding.ASCII.GetString(b, o, 8).TrimEnd('\0') == ".rmnet")
                    r.Rmnet = true;
            }
            r.Vb6 = Ara(b, Encoding.ASCII.GetBytes("MSVBVM60"), 0) >= 0 || Ara(b, Encoding.ASCII.GetBytes("msvbvm60"), 0) >= 0;
            foreach (
                string k in new[]
                {
                    "CompanyName",
                    "FileDescription",
                    "InternalName",
                    "OriginalFilename",
                    "ProductName",
                    "LegalCopyright",
                    "Comments",
                }
            )
            {
                string v = SurumDegeri(b, k);
                if (v != null)
                    r.Surum[k] = v;
            }
            using (var h = Dosya.Ozetci())
                r.Sha256 = Dosya.Onalti(h.ComputeHash(b));
            try
            {
                using (var h = new SHA1CryptoServiceProvider())
                    r.Sha1 = Dosya.Onalti(h.ComputeHash(b));
            }
            catch (Exception)
            {
                r.Sha1 = "";
            }
            try
            {
                using (var h = new MD5CryptoServiceProvider())
                    r.Md5 = Dosya.Onalti(h.ComputeHash(b));
            }
            catch (Exception)
            {
                r.Md5 = "";
            } // FIPS açık bilgisayarda MD5 yasaktır
            return r;
        }

        static string SurumDegeri(byte[] b, string anahtar)
        {
            byte[] a = Encoding.Unicode.GetBytes(anahtar + "\0");
            int i = Ara(b, a, 0);
            if (i < 0)
                return null;
            i += a.Length;
            int sifir = 0;
            while (i + 1 < b.Length && b[i] == 0 && b[i + 1] == 0 && sifir++ < 3)
                i += 2;
            var s = new StringBuilder();
            while (i + 1 < b.Length && s.Length < 200)
            {
                char c = (char)(b[i] | b[i + 1] << 8);
                if (c == 0)
                    break;
                s.Append(c);
                i += 2;
            }
            return s.ToString();
        }

        public static int Ara(byte[] b, byte[] a, int bas)
        {
            int son = b.Length - a.Length;
            byte ilk = a[0];
            for (int i = bas; i <= son; i++)
            {
                i = Array.IndexOf(b, ilk, i, son - i + 1);
                if (i < 0)
                    return -1;
                int j = 1;
                while (j < a.Length && b[i + j] == a[j])
                    j++;
                if (j == a.Length)
                    return i;
            }
            return -1;
        }

        /// Tek başına yeten kanıt varsa gerekçesini döndürür; yoksa null.
        public static string KesinKanit(PeBilgi p)
        {
            if (!p.Pe)
                return null;
            if (BilinenOzet.Contains(p.Sha256) || BilinenOzet.Contains(p.Sha1) || BilinenOzet.Contains(p.Md5))
                return "Laboratuvarda incelenmiş MusaLLaT örneğiyle bayt bayt aynı";
            foreach (var kv in p.Surum)
                if (kv.Value.Replace(" ", "").Equals(Damga, StringComparison.OrdinalIgnoreCase))
                    return "Virüsü yazan kişinin dosyaya bıraktığı imza bulundu";
            string v;
            if (p.Vb6)
                foreach (string k in new[] { "InternalName", "OriginalFilename", "ProductName" })
                    if (p.Surum.TryGetValue(k, out v) && Dosya.Govde(v).Equals(VirusAdi, StringComparison.OrdinalIgnoreCase))
                        return "Dosyanın iç kimliği MusaLLaT";
            return null;
        }

        // ---- autorun.inf ----
        public static List<string> AutorunHedefleri(string metin)
        {
            var l = new List<string>();
            foreach (string satir in metin.Split('\r', '\n'))
            {
                int e = satir.IndexOf('=');
                if (e < 1)
                    continue;
                string k = satir.Substring(0, e).Trim().ToLowerInvariant(),
                    v = satir.Substring(e + 1).Trim();
                if (
                    k == "open"
                    || k == "shellexecute"
                    || k.StartsWith("shell", StringComparison.Ordinal) && k.EndsWith("command", StringComparison.Ordinal)
                )
                    if (v.Length > 0)
                        l.Add(v);
            }
            return l;
        }

        /// Komutta geçen bütün dosyalar: "rundll32.exe .\RECYCLER\x.vmx,işlev" ya da "wscript.exe gizli.vbs" kalıbında asıl yük ilk sözcük değildir.
        public static IEnumerable<string> KomutYollari(string komut)
        {
            yield return IlkSozcuk(komut).TrimStart('.', '\\', '/');
            foreach (string p in komut.Split(new[] { '"', ',', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string y = p.Replace('/', '\\').TrimStart('.', '\\');
                if (y.IndexOf('.') > 0)
                    yield return y;
            }
        }

        /// Baştaki işarete göre çözer; Windows iki baytlı yazılmış autorun.inf dosyasını da okur.
        public static string Metin(byte[] b)
        {
            return b.Length > 1 && b[0] == 0xFF && b[1] == 0xFE ? Encoding.Unicode.GetString(b, 2, b.Length - 2)
                : b.Length > 1 && b[0] == 0xFE && b[1] == 0xFF ? Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2)
                : b.Length > 2 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF ? Encoding.UTF8.GetString(b, 3, b.Length - 3)
                : Encoding.Default.GetString(b);
        }

        public static string IlkSozcuk(string komut)
        {
            komut = komut.Trim();
            if (komut.StartsWith("\"", StringComparison.Ordinal))
            {
                int i = komut.IndexOf('"', 1);
                return i > 0 ? komut.Substring(1, i - 1) : komut.Trim('"');
            }
            var m = Regex.Match(
                komut,
                @"^(.+?\.(exe|com|scr|pif|bat|cmd|vbs|vbe|js|jse|wsf|hta|dll))(\s|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
            );
            return m.Success ? m.Groups[1].Value : komut.Split(' ')[0];
        }

        // ---- kısayol (.lnk) ----
        public class Kisayol
        {
            public string Metin,
                Simge = "";
            public int SimgeNo;
        }

        public static Kisayol KisayolCoz(byte[] b)
        {
            string simge = "";
            string m = KisayolMetni(b, ref simge);
            return m == null
                ? null
                : new Kisayol
                {
                    Metin = m,
                    Simge = simge,
                    SimgeNo = BitConverter.ToInt32(b, 0x38),
                };
        }

        /// Windows'un klasör ve sürücü simgeleri: virüs kısayolu bunlarla klasör kılığına girer.
        static readonly HashSet<int> KlasorSimgesi = new HashSet<int>
        {
            3,
            4,
            5,
            7,
            8,
            9,
            30,
            31,
            32,
            35,
            -3,
            -4,
            -5,
            -6,
            -8,
            -9,
            -30,
            -31,
            -32,
            -36,
        };

        public static bool KlasorKilikli(Kisayol k)
        {
            string s = k.Simge.ToLowerInvariant();
            return (s.Contains("shell32") || s.Contains("imageres")) && KlasorSimgesi.Contains(k.SimgeNo) || s.Contains("folder");
        }

        static string KisayolMetni(byte[] b, ref string simge)
        {
            if (b.Length < 0x4C || BitConverter.ToInt32(b, 0) != 0x4C || BitConverter.ToInt32(b, 4) != 0x00021401)
                return null;
            uint f = BitConverter.ToUInt32(b, 0x14);
            int o = 0x4C;
            var s = new StringBuilder();
            try
            {
                if ((f & 1) != 0)
                {
                    int n = BitConverter.ToUInt16(b, o);
                    s.Append(Yazilar(b, o + 2, n)).Append(" | ");
                    o += 2 + n;
                }
                if ((f & 2) != 0)
                {
                    int n = BitConverter.ToInt32(b, o),
                        bay = BitConverter.ToInt32(b, o + 8);
                    if ((bay & 1) != 0)
                    {
                        int y = o + BitConverter.ToInt32(b, o + 16),
                            z = y;
                        while (z < b.Length && b[z] != 0)
                            z++;
                        s.Append(Encoding.Default.GetString(b, y, z - y)).Append(" | ");
                    }
                    o += n;
                }
                bool uni = (f & 0x80) != 0;
                for (int bit = 2; bit <= 6; bit++)
                {
                    if ((f & (1u << bit)) == 0)
                        continue;
                    int n = BitConverter.ToUInt16(b, o);
                    o += 2;
                    int bayt = uni ? n * 2 : n;
                    string t = uni ? Encoding.Unicode.GetString(b, o, bayt) : Encoding.Default.GetString(b, o, bayt);
                    o += bayt;
                    if (bit != 6)
                        s.Append(t).Append(" | ");
                    else
                        simge = t;
                }
                while (o + 8 <= b.Length)
                {
                    int n = BitConverter.ToInt32(b, o);
                    if (n < 8 || o + n > b.Length)
                        break;
                    if (BitConverter.ToUInt32(b, o + 4) == 0xA0000001 && n >= 788)
                        s.Append(Encoding.Unicode.GetString(b, o + 268, 520).Split('\0')[0]).Append(" | ");
                    o += n;
                }
            }
            catch (ArgumentException) { }
            catch (IndexOutOfRangeException) { }
            return s.ToString();
        }

        static string Yazilar(byte[] b, int o, int n)
        {
            var s = new StringBuilder();
            int bas = -1,
                son = Math.Min(b.Length, o + n);
            for (int i = o; i <= son; i++)
            {
                bool y = i < son && b[i] >= 32 && b[i] < 127;
                if (y && bas < 0)
                    bas = i;
                if (!y && bas >= 0)
                {
                    if (i - bas > 3)
                        s.Append(Encoding.ASCII.GetString(b, bas, i - bas)).Append(' ');
                    bas = -1;
                }
            }
            return s.ToString();
        }

        static readonly Regex Yorumlayici = new Regex(
            @"\b(cmd|wscript|cscript|mshta|powershell|rundll32|regsvr32|msiexec)(\.exe)?\b|%comspec%",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );
        static readonly char[] Ayrac = "\\/:*?\"<>|&;=, \t\r\n\u00A0\u3000".ToCharArray();
        static readonly HashSet<string> YukUzanti = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vbs",
            "vbe",
            "js",
            "jse",
            "wsf",
            "hta",
            "exe",
            "scr",
            "com",
            "pif",
            "dll",
            "ini",
            "cmd",
            "bat",
            "ps1",
            "db",
            "dat",
            "chk",
            "tmp",
            "lnk",
        };

        public static bool KomutKisayolu(string m)
        {
            return Yorumlayici.IsMatch(m);
        }

        public static IEnumerable<string> GecenDosyalar(string m)
        {
            return m.Split(Ayrac, StringSplitOptions.RemoveEmptyEntries)
                .Select(DosyaAdi)
                .Where(x => x != null)
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        /// Sözcüğün, bilinen bir uzantıyla biten en uzun başı ("sürücü.vbs)" → "sürücü.vbs"); yoksa null.
        static string DosyaAdi(string s)
        {
            for (int i = s.LastIndexOf('.'); i > 0; i = s.LastIndexOf('.', i - 1))
            {
                int j = i + 1;
                while (j < s.Length && j - i < 5 && (char.IsLetterOrDigit(s[j]) || s[j] == '_'))
                    j++;
                if ((j == s.Length || !char.IsLetterOrDigit(s[j]) && s[j] != '_') && YukUzanti.Contains(s.Substring(i + 1, j - i - 1)))
                    return s.Substring(0, j);
            }
            return null;
        }

        // ---- Ramnit'in HTML dosyalarına eklediği parça ----
        /// Eklenen her VBScript parçasını ayrı ayrı çıkarır; aradaki ve sonrasındaki içerik olduğu gibi kalır. Sayfada böyle bir parça yoksa null.
        /// Kullanıcı bulaşmış sayfayı düzenlediyse ya da sayfa iki kez bulaştıysa parçanın arkasında kendi yazdıkları durur.
        public static byte[] RamnitAyikla(byte[] b)
        {
            byte[] im = Encoding.ASCII.GetBytes(Ters("\"exe.tsohcvs\" = emaNeliFporD")),
                yuk = Encoding.ASCII.GetBytes(Ters("A5D4\" = ataDetirW"));
            var c = new MemoryStream();
            int bas = 0,
                ara = 0;
            bool bulundu = false;
            for (int i; (i = Ara(b, im, ara)) >= 0; )
            {
                int o = Math.Max(bas, i - 400),
                    s = Encoding.ASCII.GetString(b, o, i - o).LastIndexOf("<SCRIPT", StringComparison.OrdinalIgnoreCase),
                    y = Ara(b, yuk, i),
                    son = EtiketSonu(b, i);
                if (s < 0 || y < 0 || son >= 0 && y > son)
                {
                    ara = i + im.Length;
                    continue;
                }
                int k = o + s;
                if (k > bas && b[k - 1] == '\n')
                    k--;
                if (k > bas && b[k - 1] == '\r')
                    k--;
                c.Write(b, bas, k - bas);
                bulundu = true;
                bas = ara = son < 0 ? b.Length : son; // kapanışı olmayan parça dosyanın sonuna kadar sürer
            }
            if (!bulundu)
                return null;
            c.Write(b, bas, b.Length - bas);
            return c.ToArray();
        }

        static int EtiketSonu(byte[] b, int i)
        {
            const string e = "</script>";
            for (; i + e.Length <= b.Length; i++)
            {
                if (b[i] != '<' || b[i + 1] != '/')
                    continue;
                int j = 2;
                while (j < e.Length && (b[i + j] | 0x20) == e[j] || j == e.Length - 1 && b[i + j] == '>')
                {
                    if (++j == e.Length)
                        return i + j;
                }
            }
            return -1;
        }

        // ---- hosts ----
        static readonly string[] Guvenlik =
        {
            "threatsense.net",
            "zma.com.ar",
            "antivir.com",
            "antiir.com.tr",
            "antivir.com.tr",
            "avg.com",
            "scanwith.com",
            "avast.com",
            "avast.gen.tr",
            "nod32.com",
            "nod32.com.tr",
            "nod32.gen.tr",
            "nod32-es.com",
            "nod32-a.com",
            "novirusthanks.org",
            "virustotal-uploader.en.softonic.com",
            "virscan.org",
            "pandasecurity.com",
            "pandasoftware.com",
            "arcabit.com",
            "arcabit.pl",
            "freedrweb.com",
            "drweb.com",
            "drweb-online.com",
            "eset.com",
            "eset.es",
            "eset.eu",
            "eset.co.uk",
            "eset.com.tr",
            "avp.com",
            "kaspersky.com",
            "kaspersky.com.mx",
            "kaspersky.com.tr",
            "kaspersky-labs.com",
            "my-etrust.com",
            "bitdefender.com",
            "bitdefender.es",
            "bitdefender.com.tr",
            "pctools.com",
            "symantec.com",
            "symnec.com",
            "symantecstore.com",
            "symantecliveupdate.com",
            "sarc.com",
            "mcafee.com",
            "networkassociates.com",
            "avira.com",
            "antivir.de",
            "antivir.net",
            "antivir-pe.com",
            "free-av.com",
            "freeav.netgate.net",
            "trendmicro.com",
            "trendsecure.com",
            "grisoft.com",
            "grisoft.cz",
            "clamav.net",
            "cert.org",
            "ca.com",
            "sophos.com",
            "viruslist.com",
            "f-secure.com",
            "f-prot.com",
            "virustotal.com",
            "jotti.org",
            "malwarebytes.com",
            "norton.com",
        };
        static readonly HashSet<string> TamEslesen = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "update.microsoft.com",
            "windowsupdate.microsoft.com",
            "www.microsoft.com",
            "microsoft.com",
            "89.202.157.226",
            "93.184.71.27",
            "188.240.47.45",
            "89.202.157.135",
            "89.202.157.136",
            "89.202.157.137",
            "89.202.157.138",
            "89.202.157.139",
        };

        // Virüs antivirüslerin ana, indirme ve destek adreslerini kapatır. Reklam engelleme listeleri ise "metrics", "stats" gibi ölçüm adreslerini kapatır; onlara dokunulmaz.
        static readonly HashSet<string> AnaAdres = new HashSet<string>
        {
            "www",
            "update",
            "updates",
            "updae",
            "download",
            "downloads",
            "liveupdate",
            "dl1",
            "dl2",
            "dl3",
            "dlpro",
            "dispatch",
            "rads",
            "mast",
            "support",
            "forum",
            "free",
            "guru",
            "us",
            "la",
            "es",
            "latam",
            "usa",
            "home",
            "customer",
            "security",
            "securityresponse",
            "service1",
            "shop",
            "store",
            "ftp",
            "backup",
            "akamai",
            "housecall",
            "scanner",
            "virusscan",
            "vscan",
            "w32",
        };

        public static bool VirusunHostsSatiri(string satir)
        {
            int d = satir.IndexOf('#');
            if (d >= 0)
                satir = satir.Substring(0, d);
            string[] p = satir.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (p.Length < 2 || (p[0] != "127.0.0.1" && p[0] != "0.0.0.0" && p[0] != "::1"))
                return false;
            for (int i = 1; i < p.Length; i++)
            {
                string h = p[i].ToLowerInvariant();
                if (TamEslesen.Contains(h))
                    return true;
                foreach (string g in Guvenlik)
                    if (h == g || h.EndsWith("." + g, StringComparison.Ordinal) && AnaAdres.Contains(h.Substring(0, h.IndexOf('.'))))
                        return true;
            }
            return false;
        }

        // ---- gerçek fidye yazılımı ayrımı ----
        static readonly Dictionary<string, byte[][]> Baslik = new Dictionary<string, byte[][]>
        {
            { ".docx", Bs("504B") },
            { ".xlsx", Bs("504B") },
            { ".pptx", Bs("504B") },
            { ".zip", Bs("504B") },
            { ".odt", Bs("504B") },
            { ".pdf", Bs("25504446") },
            { ".jpg", Bs("FFD8") },
            { ".jpeg", Bs("FFD8") },
            { ".png", Bs("89504E47") },
            { ".doc", Bs("D0CF11E0") },
            { ".xls", Bs("D0CF11E0") },
            { ".ppt", Bs("D0CF11E0") },
        };

        static byte[][] Bs(params string[] h)
        {
            return h.Select(x => Enumerable.Range(0, x.Length / 2).Select(i => Convert.ToByte(x.Substring(i * 2, 2), 16)).ToArray())
                .ToArray();
        }

        public static bool DenetlenirBelge(string uz, long boy)
        {
            return boy >= 4096 && Baslik.ContainsKey(uz);
        }

        /// Belge başlığı yok ve içerik rastgele gürültü gibiyse gerçekten şifrelenmiştir.
        public static bool SifreliGorunuyor(string yol, string uz, long boy)
        {
            byte[][] bas;
            if (!Baslik.TryGetValue(uz, out bas) || boy < 4096)
                return false;
            byte[] b = Dosya.Oku(yol, 16384);
            foreach (var x in Baslik.Values.SelectMany(q => q))
                if (b.Length >= x.Length && x.SequenceEqual(b.Take(x.Length)))
                    return false;
            return Entropi(b) > 7.9;
        }

        public static double Entropi(byte[] b)
        {
            var c = new int[256];
            foreach (byte x in b)
                c[x]++;
            double e = 0;
            foreach (int n in c)
                if (n > 0)
                {
                    double p = (double)n / b.Length;
                    e -= p * Math.Log(p, 2);
                }
            return e;
        }
    }
}

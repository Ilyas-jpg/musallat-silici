using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace MusallatSilici
{
    /// Dizin girişi: ad, tam yol, öznitelik, boyut.
    class Giris
    {
        public string Ad,
            Yol;
        public Kok Kok;
        public uint Oz,
            Etiket;
        public long Boyut;
        public DateTime Yazildi;
        public bool Klasor
        {
            get { return (Oz & 0x10) != 0; }
        }
        public bool Gizli
        {
            get { return (Oz & 0x2) != 0; }
        }
        public bool Sistem
        {
            get { return (Oz & 0x4) != 0; }
        }

        // Bulutta duran (OneDrive) dosyayı açmak indirmeyi başlatır; içeriğine dokunulmaz.
        public bool Bulutta
        {
            get { return (Oz & 0x00441000) != 0; }
        }
        public bool Baglanti
        {
            get { return (Oz & 0x400) != 0 && (Etiket == 0xA0000003 || Etiket == 0xA000000C); }
        }
    }

    /// Uzun yol, sondaki boşluk/nokta ve U+00A0 adlarıyla çalışan dosya işlemleri.
    static class Dosya
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FindData
        {
            public uint Oz;
            public uint c1,
                c2,
                a1,
                a2,
                w1,
                w2;
            public uint BoyUst,
                BoyAlt;
            public uint R0,
                R1;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string Ad;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)]
            public string Kisa;
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr FindFirstFileExW(string f, int bilgi, out FindData d, int ara, IntPtr z, int bayrak);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool FindNextFileW(IntPtr h, out FindData d);

        [DllImport("kernel32")]
        static extern bool FindClose(IntPtr h);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool DeleteFileW(string f);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool RemoveDirectoryW(string f);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateDirectoryW(string f, IntPtr s);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool MoveFileExW(string a, string b, int bayrak);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetFileAttributesW(string f, uint oz);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern uint GetFileAttributesW(string f);

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern SafeFileHandle CreateFileW(string f, uint erisim, uint paylas, IntPtr s, uint ac, uint bayrak, IntPtr t);

        [DllImport("kernel32", SetLastError = true)]
        internal static extern bool DeviceIoControl(
            SafeFileHandle h,
            uint kod,
            byte[] gir,
            int gn,
            byte[] cik,
            int cn,
            out int donen,
            IntPtr o
        );

        public const uint Yok = 0xFFFFFFFF;

        public static string U(string p)
        {
            if (p.IndexOf('/') >= 0)
                p = p.Replace('/', '\\'); // "\\?\" ile başlayan yolda eğik çizgi ayırıcı sayılmaz
            if (p.StartsWith(@"\\?\", StringComparison.Ordinal) || p.StartsWith(@"\\.\", StringComparison.Ordinal))
                return p;
            if (p.StartsWith(@"\\", StringComparison.Ordinal))
                return @"\\?\UNC\" + p.Substring(2);
            return @"\\?\" + p;
        }

        // Karakter karşılaştırması bilerek: "EndsWith" adı görünmez harflerden oluşan klasörlerde yanlış sonuç verir.
        public static string Birlestir(string k, string a)
        {
            return k.Length > 0 && k[k.Length - 1] == '\\' ? k + a : k + "\\" + a;
        }

        public static string Ust(string p)
        {
            int i = p.TrimEnd('\\').LastIndexOf('\\');
            if (i < 0)
                return "";
            string u = p.Substring(0, i);
            return u.Length > 0 && u[u.Length - 1] == ':' ? u + "\\" : u;
        }

        public static string AdAl(string p)
        {
            p = p.TrimEnd('\\');
            return p.Substring(p.LastIndexOf('\\') + 1);
        }

        public static string Govde(string ad)
        {
            int i = ad.LastIndexOf('.');
            return i > 0 ? ad.Substring(0, i) : ad;
        }

        public static string Uzanti(string ad)
        {
            int i = ad.LastIndexOf('.');
            return i < 0 ? "" : ad.Substring(i).ToLowerInvariant();
        }

        /// Klasörün içi. Hiç açılamazsa ya da yarıda okunamaz olursa hata fırlatır; boş liste yalnız gerçekten boş klasör demektir.
        public static List<Giris> Listele(string klasor)
        {
            Exception h;
            var l = Listele(klasor, out h);
            if (h != null)
                throw h;
            return l;
        }

        /// Yarıda kesilirse okunabilen kısmı ve hatayı birlikte verir.
        public static List<Giris> Listele(string klasor, out Exception hata)
        {
            var l = new List<Giris>();
            FindData d;
            hata = null;
            IntPtr h = FindFirstFileExW(U(Birlestir(klasor, "*")), 1, out d, 0, IntPtr.Zero, 2);
            if (h == new IntPtr(-1))
            {
                int k = Marshal.GetLastWin32Error();
                if (k != 2 && k != 18)
                    hata = Hata(k, klasor);
                return l;
            }
            try
            {
                do
                {
                    if (d.Ad == "." || d.Ad == "..")
                        continue;
                    var g = new Giris
                    {
                        Ad = d.Ad,
                        Yol = Birlestir(klasor, d.Ad),
                        Oz = d.Oz,
                        Etiket = d.R0,
                        Boyut = ((long)d.BoyUst << 32) | d.BoyAlt,
                    };
                    try
                    {
                        g.Yazildi = DateTime.FromFileTime(((long)d.w2 << 32) | d.w1);
                    }
                    catch { }
                    l.Add(g);
                } while (FindNextFileW(h, out d));
                int son = Marshal.GetLastWin32Error();
                if (son != 18)
                    hata = Hata(son, klasor);
            }
            finally
            {
                FindClose(h);
            }
            return l;
        }

        /// Tek bir ögenin kaydı (bağlantı etiketiyle); yoksa null.
        public static Giris Bak(string p)
        {
            FindData d;
            IntPtr h = FindFirstFileExW(U(p.TrimEnd('\\')), 1, out d, 0, IntPtr.Zero, 0);
            if (h == new IntPtr(-1))
                return null;
            FindClose(h);
            return new Giris
            {
                Ad = d.Ad,
                Yol = p,
                Oz = d.Oz,
                Etiket = d.R0,
                Boyut = ((long)d.BoyUst << 32) | d.BoyAlt,
            };
        }

        public static uint Oznitelik(string p)
        {
            return GetFileAttributesW(U(p));
        }

        public static bool Var(string p)
        {
            return Oznitelik(p) != Yok;
        }

        public static bool DosyaVar(string p)
        {
            uint o = Oznitelik(p);
            return o != Yok && (o & 0x10) == 0;
        }

        public static bool KlasorVar(string p)
        {
            uint o = Oznitelik(p);
            return o != Yok && (o & 0x10) != 0;
        }

        public static void OzYaz(string p, uint o)
        {
            if (!SetFileAttributesW(U(p), o == 0 ? 0x80 : o))
                throw Hata(p);
        }

        public static void Sil(string p)
        {
            if (!DeleteFileW(U(p)))
                throw Hata(p);
        }

        public static void KlasorSil(string p)
        {
            if (!RemoveDirectoryW(U(p)))
                throw Hata(p);
        }

        public static void Tasi(string a, string b)
        {
            if (!MoveFileExW(U(a), U(b), 0))
                throw Hata(a);
        }

        public static bool AcilistaSil(string p)
        {
            return MoveFileExW(U(p), null, 4);
        }

        public static void KlasorAc(string p)
        {
            if (KlasorVar(p))
                return;
            string u = Ust(p);
            if (u.Length > 0 && !KlasorVar(u))
                KlasorAc(u);
            if (!CreateDirectoryW(U(p), IntPtr.Zero) && !KlasorVar(p))
                throw Hata(p);
        }

        public static FileStream OkuAc(string p)
        {
            var h = CreateFileW(U(p), 0x80000000, 7, IntPtr.Zero, 3, 0x08000000, IntPtr.Zero);
            if (h.IsInvalid)
                throw Hata(p);
            return new FileStream(h, FileAccess.Read, 65536);
        }

        public static FileStream YazAc(string p)
        {
            var h = CreateFileW(U(p), 0x40000000, 1, IntPtr.Zero, 2, 0x80, IntPtr.Zero);
            if (h.IsInvalid)
                throw Hata(p);
            return new FileStream(h, FileAccess.Write, 65536);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct TemelBilgi
        {
            public long a,
                b,
                c,
                d;
            public uint Oz;
        }

        [DllImport("kernel32", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle h, int sinif, ref TemelBilgi b, int n);

        [DllImport("kernel32", SetLastError = true)]
        static extern bool SetFileInformationByHandle(SafeFileHandle h, int sinif, ref byte sil, int n);

        /// Karantina için açar. Okuma ve silme aynı tutamaçtan yapılır: özeti alınan dosya ile silinen dosya kesinlikle aynıdır, arada değiştirilemez.
        public static SafeFileHandle SilmekIcinAc(string p)
        {
            var h = CreateFileW(U(p), 0x80010100, 1, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
            if (h.IsInvalid && Marshal.GetLastWin32Error() == 32)
                h = CreateFileW(U(p), 0x80010100, 7, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
            if (h.IsInvalid)
                throw Hata(p);
            return h;
        }

        public static void TutamactanSil(SafeFileHandle h, string p, uint oz)
        {
            int n = Marshal.SizeOf(typeof(TemelBilgi));
            var b = new TemelBilgi { Oz = 0x80 };
            if ((oz & 1) != 0 && !SetFileInformationByHandle(h, 0, ref b, n))
                throw Hata(p);
            byte s = 1;
            if (SetFileInformationByHandle(h, 4, ref s, 1))
                return;
            var e = Hata(p);
            if ((oz & 1) != 0)
            {
                b.Oz = oz & 0x31A7;
                SetFileInformationByHandle(h, 0, ref b, n);
            }
            throw e;
        }

        public static byte[] Oku(string p, int enCok)
        {
            using (var f = OkuAc(p))
            {
                int n = (int)Math.Min(f.Length, enCok);
                var b = new byte[n];
                int i = 0;
                while (i < n)
                {
                    int r = f.Read(b, i, n - i);
                    if (r <= 0)
                        break;
                    i += r;
                }
                if (i < n)
                    Array.Resize(ref b, i);
                return b;
            }
        }

        public static byte[] SondanOku(string p, int n)
        {
            using (var f = OkuAc(p))
            {
                long bas = Math.Max(0, f.Length - n);
                f.Position = bas;
                var b = new byte[f.Length - bas];
                int i = 0;
                while (i < b.Length)
                {
                    int r = f.Read(b, i, b.Length - i);
                    if (r <= 0)
                        break;
                    i += r;
                }
                return b;
            }
        }

        public static void Yaz(string p, byte[] b)
        {
            using (var f = YazAc(p))
            {
                f.Write(b, 0, b.Length);
                f.Flush(true);
            }
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool ReplaceFileW(string eski, string yeni, string yedek, int bayrak, IntPtr a, IntPtr b);

        /// Aynı klasöre, daha önce var olmayan bir adla yazar ve o adı döndürür.
        static string GeciciYaz(string p, byte[] b)
        {
            for (int i = 0; ; i++)
            {
                string g = Birlestir(Ust(p), "~" + Guid.NewGuid().ToString("N").Substring(0, 10) + ".gecici");
                var h = CreateFileW(U(g), 0x40000000, 0, IntPtr.Zero, 1, 0x80, IntPtr.Zero);
                if (h.IsInvalid)
                {
                    int k = Marshal.GetLastWin32Error();
                    if (k == 80 && i < 5)
                        continue;
                    throw Hata(k, p);
                }
                try
                {
                    using (var f = new FileStream(h, FileAccess.Write, 65536))
                    {
                        f.Write(b, 0, b.Length);
                        f.Flush(true);
                    }
                    return g;
                }
                catch (IOException)
                {
                    try
                    {
                        Sil(g);
                    }
                    catch (IOException) { }
                    throw;
                }
            }
        }

        /// Dosyanın içeriğini değiştirir ve özniteliğini "oz" yapar. Var olan dosyanın içine hiç yazılmaz; yenisi yanına yazılıp tek adımda yerine geçer.
        /// Elektrik kesilse bile dosya ya eski ya yeni hâliyle tam kalır, yola önceden konmuş bir bağlantı da başka bir dosyayı ezdiremez.
        public static void GuvenliYaz(string p, byte[] b, uint oz)
        {
            uint eski = Oznitelik(p);
            if (eski == Yok)
            {
                YeniYaz(p, b, oz);
                return;
            }
            string g = GeciciYaz(p, b);
            bool tamam = false;
            if ((eski & 7) != 0)
                OzYaz(p, 0x80);
            try
            {
                if (!ReplaceFileW(U(p), U(g), null, 3, IntPtr.Zero, IntPtr.Zero) && !MoveFileExW(U(g), U(p), 9))
                    throw Hata(p);
                tamam = true;
            }
            finally
            {
                if (!tamam)
                    try
                    {
                        Sil(g);
                    }
                    catch (IOException) { }
                try
                {
                    OzYaz(p, (tamam ? oz : eski) & 0x31A7);
                }
                catch (IOException) { }
            }
        }

        /// Olmayan bir dosyayı oluşturur. Yarıda kalırsa geride asıl adla eksik bir dosya bırakmaz; o adda bir şey varsa üzerine yazmaz.
        public static void YeniYaz(string p, byte[] b, uint oz)
        {
            KlasorAc(Ust(p));
            string g = GeciciYaz(p, b);
            try
            {
                Tasi(g, p);
            }
            catch (IOException)
            {
                try
                {
                    Sil(g);
                }
                catch (IOException) { }
                throw;
            }
            OzYaz(p, oz & 0x31A7);
        }

        public static string Sha256(string p)
        {
            using (var f = OkuAc(p))
            using (var s = Ozetci())
                return Onalti(s.ComputeHash(f));
        }

        public static string Onalti(byte[] b)
        {
            var s = new StringBuilder(b.Length * 2);
            foreach (byte x in b)
                s.Append(x.ToString("x2"));
            return s.ToString();
        }

        public static string OzetSha256(byte[] b)
        {
            using (var s = Ozetci())
                return Onalti(s.ComputeHash(b));
        }

        /// SHA256.Create(), kurumlarda açık olabilen FIPS ilkesinde hata verir; bu sağlayıcı her bilgisayarda çalışır.
        public static SHA256 Ozetci()
        {
            return new SHA256CryptoServiceProvider();
        }

        public static Exception Hata(string p)
        {
            return Hata(Marshal.GetLastWin32Error(), p);
        }

        public static Exception Hata(int k, string p)
        {
            string m;
            switch (k)
            {
                case 2:
                case 3:
                    m = "Bulunamadı; bellek çıkarılmış ya da dosya taşınmış olabilir";
                    break;
                case 5:
                    m = "Erişim engellendi";
                    break;
                case 19:
                    m = "Bellek yazmaya karşı korumalı (kilit anahtarı açık olabilir)";
                    break;
                case 32:
                    m = "Dosya başka bir program tarafından kullanılıyor";
                    break;
                case 112:
                    m = "Diskte yer kalmadı";
                    break;
                case 225:
                case 226:
                    m = "Antivirüs bu dosyayı zaten tutuyor";
                    break;
                case 1392:
                    m = "Dosya sistemi bozuk";
                    break;
                case 21:
                case 31:
                case 55:
                case 433:
                case 1006:
                case 1110:
                case 1112:
                case 1167:
                case 1617:
                    m = "Bellek çıkarılmış ya da bağlantısı kopmuş";
                    break;
                case 23:
                case 1117:
                    m = "Bellek bu noktada okunamıyor (donanım arızası)";
                    break;
                case 4312:
                case 6:
                    m = "Sürücüye ulaşılamıyor";
                    break;
                default:
                    m = new Win32Exception(k).Message;
                    break;
            }
            return new DosyaHatasi(k, m, p);
        }
    }

    class DosyaHatasi : IOException
    {
        public readonly int Kod;
        public readonly string Yol;

        public DosyaHatasi(int k, string m, string p)
            : base(m)
        {
            Kod = k;
            Yol = p;
        }
    }

    /// Windows'un güvendiği geçerli dijital imza var mı? Sezgisel kurallar imzalı dosyaya dokunmaz.
    static class DijitalImza
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Fi
        {
            public int cb;
            public string yol;
            public IntPtr h,
                g;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Wd
        {
            public int cb;
            public IntPtr p,
                s;
            public int ui,
                iptal,
                tur;
            public IntPtr fi;
            public int durum;
            public IntPtr hs,
                url;
            public int bayrak,
                baglam;
            public IntPtr ek;
        }

        [DllImport("wintrust", CharSet = CharSet.Unicode)]
        static extern int WinVerifyTrust(IntPtr w, [MarshalAs(UnmanagedType.LPStruct)] Guid g, ref Wd d);

        [DllImport("wintrust", SetLastError = true)]
        static extern bool CryptCATAdminAcquireContext(out IntPtr a, IntPtr g, int b);

        [DllImport("wintrust", SetLastError = true)]
        static extern bool CryptCATAdminAcquireContext2(
            out IntPtr a,
            IntPtr g,
            [MarshalAs(UnmanagedType.LPWStr)] string ozet,
            IntPtr s,
            int b
        );

        [DllImport("wintrust", SetLastError = true)]
        static extern bool CryptCATAdminCalcHashFromFileHandle(SafeFileHandle f, ref int n, byte[] h, int b);

        [DllImport("wintrust", SetLastError = true)]
        static extern bool CryptCATAdminCalcHashFromFileHandle2(IntPtr a, SafeFileHandle f, ref int n, byte[] h, int b);

        [DllImport("wintrust", SetLastError = true)]
        static extern IntPtr CryptCATAdminEnumCatalogFromHash(IntPtr a, byte[] h, int n, int b, IntPtr o);

        [DllImport("wintrust")]
        static extern bool CryptCATAdminReleaseCatalogContext(IntPtr a, IntPtr c, int b);

        [DllImport("wintrust")]
        static extern bool CryptCATAdminReleaseContext(IntPtr a, int b);

        /// Windows'un kendi programları imzayı dosyada değil, yalnız sistemin yazabildiği katalogda taşır.
        static bool Katalogda(string yol)
        {
            for (int tur = 0; tur < 2; tur++)
            {
                IntPtr a = IntPtr.Zero;
                try
                {
                    if (
                        tur == 0
                            ? !CryptCATAdminAcquireContext2(out a, IntPtr.Zero, "SHA256", IntPtr.Zero, 0)
                            : !CryptCATAdminAcquireContext(out a, IntPtr.Zero, 0)
                    )
                        continue;
                    using (var f = Dosya.CreateFileW(Dosya.U(yol), 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero))
                    {
                        if (f.IsInvalid)
                            return false;
                        int n = 64;
                        var h = new byte[64];
                        if (
                            tur == 0
                                ? !CryptCATAdminCalcHashFromFileHandle2(a, f, ref n, h, 0)
                                : !CryptCATAdminCalcHashFromFileHandle(f, ref n, h, 0)
                        )
                            continue;
                        IntPtr c = CryptCATAdminEnumCatalogFromHash(a, h, n, 0, IntPtr.Zero);
                        if (c != IntPtr.Zero)
                        {
                            CryptCATAdminReleaseCatalogContext(a, c, 0);
                            return true;
                        }
                    }
                }
                catch (EntryPointNotFoundException) { }
                finally
                {
                    if (a != IntPtr.Zero)
                        CryptCATAdminReleaseContext(a, 0);
                }
            }
            return false;
        }

        public static bool Gecerli(string yol)
        {
            return Gomulu(yol) || Katalogda(yol);
        }

        static bool Gomulu(string yol)
        {
            // Dosya tutamacıyla verilir: 260 karakteri aşan yollarda yalnız ad verilince Windows dosyayı bulamıyor ve imzalı program imzasız sanılıyordu.
            var dosya = Dosya.CreateFileW(Dosya.U(yol), 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (dosya.IsInvalid)
                return false;
            var fi = new Fi
            {
                cb = Marshal.SizeOf(typeof(Fi)),
                yol = yol,
                h = dosya.DangerousGetHandle(),
            };
            IntPtr p = Marshal.AllocHGlobal(fi.cb);
            try
            {
                Marshal.StructureToPtr((object)fi, p, false);
                var g = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
                var d = new Wd
                {
                    cb = Marshal.SizeOf(typeof(Wd)),
                    ui = 2,
                    iptal = 0,
                    tur = 1,
                    fi = p,
                    durum = 1,
                    bayrak = 0x1010,
                };
                int r = WinVerifyTrust(new IntPtr(-1), g, ref d);
                d.durum = 2;
                WinVerifyTrust(new IntPtr(-1), g, ref d);
                return r == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                Marshal.DestroyStructure(p, typeof(Fi));
                Marshal.FreeHGlobal(p);
                dosya.Dispose();
            }
        }
    }

    static class Surucu
    {
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetVolumeInformationW(
            string kok,
            StringBuilder ad,
            int an,
            out uint seri,
            IntPtr e,
            IntPtr b,
            StringBuilder ds,
            int dn
        );

        /// Belleğin kimliği. Sürücü harfi başka belleğe geçebilir, bu numara geçmez.
        public static string Seri(string yol)
        {
            if (yol == null || yol.Length < 3 || yol[1] != ':')
                return "";
            uint s;
            return GetVolumeInformationW(yol.Substring(0, 3), null, 0, out s, IntPtr.Zero, IntPtr.Zero, null, 0)
                ? s.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)
                : null;
        }

        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool GetVolumeInformationByHandleW(
            SafeFileHandle h,
            StringBuilder ad,
            int an,
            out uint seri,
            IntPtr e,
            IntPtr b,
            StringBuilder ds,
            int dn
        );

        /// Klasörün gerçekten durduğu birimin kimliği. Yol başka diske giden bir bağlantı, "subst" harfi ya da kendi kendine ağ paylaşımı olsa da asıl birimi verir. Klasör henüz yoksa en yakın üstüne bakılır.
        public static string GercekSeri(string klasor)
        {
            for (string u = klasor.Length > 3 ? klasor.TrimEnd('\\') : klasor; u.Length > 2; u = Dosya.Ust(u))
                using (var h = Dosya.CreateFileW(Dosya.U(u), 0, 7, IntPtr.Zero, 3, 0x02000000, IntPtr.Zero))
                {
                    uint s;
                    if (h.IsInvalid)
                        continue;
                    return GetVolumeInformationByHandleW(h, null, 0, out s, IntPtr.Zero, IntPtr.Zero, null, 0)
                        ? s.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)
                        : null;
                }
            return null;
        }

        /// Sürücünün hâli: 0 açılıyor, değilse Windows'un hata kodu. Boş kart yuvası, bozuk dosya sistemi ve BitLocker kilidi böyle ayrılır.
        public static int Hal(string kok)
        {
            uint s;
            return GetVolumeInformationW(kok, null, 0, out s, IntPtr.Zero, IntPtr.Zero, null, 0) ? 0 : Marshal.GetLastWin32Error();
        }

        public const int BitLockerKilidi = unchecked((int)0x80310000);

        static byte[] Sor(string kok, uint kod, byte[] gir, int cikBoy, out int hata)
        {
            hata = 0;
            using (var h = Dosya.CreateFileW(@"\\.\" + kok.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
            {
                if (h.IsInvalid)
                {
                    hata = Marshal.GetLastWin32Error();
                    return null;
                }
                var c = new byte[Math.Max(1, cikBoy)];
                int n;
                if (!Dosya.DeviceIoControl(h, kod, gir, gir == null ? 0 : gir.Length, cikBoy == 0 ? null : c, cikBoy, out n, IntPtr.Zero))
                {
                    hata = Marshal.GetLastWin32Error();
                    return null;
                }
                return c;
            }
        }

        /// Belleğin yandaki kilit anahtarı açık mı ya da Windows yazmayı yasaklamış mı?
        public static bool YazmaKilitli(string kok)
        {
            try
            {
                int e;
                Sor(kok, 0x70024, null, 0, out e);
                return e == 19;
            }
            catch
            {
                return false;
            }
        }

        /// Dönen disk mi? Eski disklerde aynı anda çok yere bakmak taramayı yavaşlatır.
        public static bool Doner(string kok)
        {
            try
            {
                int e;
                var g = new byte[12];
                g[0] = 7;
                var c = Sor(kok, 0x2D1400, g, 12, out e);
                return c != null && c[8] != 0;
            }
            catch
            {
                return false;
            }
        }

        /// Takılıp çıkarılan bellek mi? USB kutudaki sabit diskler de USB veri yolundan tanınır.
        public static bool Harici(string kok)
        {
            try
            {
                if (kok.Length < 3 || kok[1] != ':')
                    return false;
                kok = kok.Substring(0, 3);
                var d = new DriveInfo(kok);
                if (d.DriveType == DriveType.Removable)
                    return true;
                if (d.DriveType != DriveType.Fixed)
                    return false;
                using (var h = Dosya.CreateFileW(@"\\.\" + kok.Substring(0, 2), 0, 3, IntPtr.Zero, 3, 0, IntPtr.Zero))
                {
                    if (h.IsInvalid)
                        return false;
                    var c = new byte[1024];
                    int n;
                    if (!Dosya.DeviceIoControl(h, 0x2D1400, new byte[12], 12, c, c.Length, out n, IntPtr.Zero) || n < 32)
                        return false;
                    return BitConverter.ToInt32(c, 28) == 7;
                }
            }
            catch
            {
                return false;
            }
        }
    }

    /// Yönetici olarak açıldıysa, başka bilgisayarda izinleri kısıtlanmış klasörlere de bakabilmek için yedekleme ayrıcalıklarını açar.
    static class Ayricalik
    {
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        struct Tp
        {
            public int Say;
            public long Luid;
            public int Oz;
        }

        [DllImport("advapi32", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr p, int e, out IntPtr t);

        [DllImport("advapi32", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool LookupPrivilegeValueW(string s, string ad, out long luid);

        [DllImport("advapi32", SetLastError = true)]
        static extern bool AdjustTokenPrivileges(IntPtr t, bool hepsi, ref Tp y, int n, IntPtr e, IntPtr d);

        [DllImport("kernel32")]
        static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32")]
        static extern bool CloseHandle(IntPtr h);

        public static void Ac(params string[] adlar)
        {
            IntPtr t;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out t))
                return;
            try
            {
                foreach (string a in adlar)
                {
                    var y = new Tp { Say = 1, Oz = 2 };
                    if (LookupPrivilegeValueW(null, a, out y.Luid))
                        AdjustTokenPrivileges(t, false, ref y, 0, IntPtr.Zero, IntPtr.Zero);
                }
            }
            finally
            {
                CloseHandle(t);
            }
        }
    }
}

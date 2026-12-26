using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MusallatSilici
{
    class KilitliBellek : IOException
    {
        public KilitliBellek()
            : base("Bellek BitLocker ile kilitli. Önce Gezgin'den açıp parolasını girin, sonra yeniden deneyin.") { }
    }

    class BellekKoptu : IOException
    {
        public BellekKoptu()
            : base("Bellek çıkarıldı ya da bağlantısı koptu. Yeniden takıp baştan başlayın.") { }
    }

    /// Windows'un klasör koruması açıksa tanımadığı programların Masaüstü'ne yazmasını engeller, üstelik "bulunamadı" hatası verir; bu yüzden asıl neden burada söylenir.
    class HedefKapali : IOException
    {
        public HedefKapali(string m)
            : base("Kurtarılanların konacağı klasöre yazılamıyor: " + m) { }
    }

    /// Birimi ya da disk imajını yalnız okuma amacıyla açar. Yazma yolu yoktur.
    class HamKaynak : IDisposable
    {
        const int S = 4096,
            Dilim = 65536;
        readonly FileStream f;
        readonly bool basOkunur;
        public readonly long Boy;

        /// Okuma hatası sayacı. Bir dosya okunurken artarsa o dosya sağlam sayılmaz.
        public long Ariza;
        public volatile bool Koptu;
        readonly HashSet<long> arizali = new HashSet<long>();
        readonly Stopwatch arizaSuresi = new Stopwatch();

        /// Donanım arızası yüzünden okunamayan yer (aynı yer iki kez okunsa da bir kez sayılır).
        public long ArizaliBayt
        {
            get
            {
                lock (f)
                    return arizali.Count * (long)S;
            }
        }

        public HamKaynak(string yol)
        {
            bool birim = yol.StartsWith(@"\\.\", StringComparison.Ordinal);
            SafeFileHandle h = Dosya.CreateFileW(birim ? yol : Dosya.U(yol), 0x80000000, 7, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h.IsInvalid)
                throw Dosya.Hata(yol);
            if (birim)
            {
                var c = new byte[8];
                int n;
                if (!Dosya.DeviceIoControl(h, 0x7405C, null, 0, c, 8, out n, IntPtr.Zero))
                {
                    var e = Dosya.Hata(yol);
                    h.Dispose();
                    throw e;
                }
                Boy = BitConverter.ToInt64(c, 0);
            }
            f = new FileStream(h, FileAccess.Read, 1);
            if (!birim)
                Boy = f.Length;
            try
            {
                basOkunur = Tam(0, new byte[S], 0, (int)Math.Min(S, Boy)) > 0;
            }
            catch (IOException)
            {
                basOkunur = false;
            }
        }

        int Tam(long ofs, byte[] b, int bi, int n)
        {
            f.Position = ofs;
            int i = 0;
            while (i < n)
            {
                int r = f.Read(b, bi + i, n - i);
                if (r <= 0)
                    break;
                i += r;
            }
            return i;
        }

        bool BasDuruyor()
        {
            if (!basOkunur)
                return true;
            try
            {
                return Tam(0, new byte[S], 0, S) > 0;
            }
            catch (IOException)
            {
                return false;
            }
        }

        public byte[] Oku(long ofs, int n, bool hizli = false)
        {
            var b = new byte[n];
            Oku(ofs, b, 0, n, hizli);
            return b;
        }

        /// Gerçekten okunan bayt sayısını döndürür. Arızalı yer sıfır kabul edilir ve sayılır; bellek çekildiyse okuma biter.
        public int Oku(long ofs, byte[] h, int hi, int n, bool hizli = false)
        {
            lock (f)
            {
                if (Koptu || ofs < 0 || ofs >= Boy || n <= 0)
                    return 0;
                long a = ofs / S * S,
                    son = Math.Min(Boy, (ofs + n + S - 1) / S * S);
                var t = new byte[son - a];
                int ok;
                try
                {
                    ok = Tam(a, t, 0, t.Length);
                }
                catch (IOException)
                {
                    ok = ParcaParca(a, t, hizli);
                }
                int kac = (int)Math.Min(n, Math.Max(0, ok - (ofs - a)));
                if (kac > 0)
                    Buffer.BlockCopy(t, (int)(ofs - a), h, hi, kac);
                return kac;
            }
        }

        /// Bir dosya okunurken arızalı dilimin her 4 KB'ı ayrı denenir; tek bozuk sektör çevresindeki sağlam veriyi götürmez.
        /// Boş alan taranırken (hizli) ya da arızalar toplam üç dakikayı bulunca oyalanılmaz: ölmekte olan belleği zorlamak kalan dosyaları da tehlikeye atar.
        int ParcaParca(long a, byte[] t, bool hizli)
        {
            if (!BasDuruyor())
            {
                Koptu = true;
                return 0;
            }
            arizaSuresi.Start();
            int ustuste = 0;
            try
            {
                for (int i = 0; i < t.Length; i += Dilim)
                {
                    int n = Math.Min(Dilim, t.Length - i);
                    bool acele = hizli || arizaSuresi.Elapsed.TotalMinutes > 3;
                    if (acele && ustuste >= 4)
                    {
                        Say(a + i, n);
                        continue;
                    }
                    try
                    {
                        Tam(a + i, t, i, n);
                        ustuste = 0;
                        continue;
                    }
                    catch (IOException)
                    {
                        Array.Clear(t, i, n);
                        ustuste++;
                    }
                    if (acele)
                        Say(a + i, n);
                    else
                        for (int j = i; j < i + n; j += S)
                        {
                            int m = Math.Min(S, i + n - j);
                            try
                            {
                                Tam(a + j, t, j, m);
                            }
                            catch (IOException)
                            {
                                Array.Clear(t, j, m);
                                Say(a + j, m);
                            }
                        }
                    if (!BasDuruyor())
                    {
                        Koptu = true;
                        return 0;
                    }
                }
            }
            finally
            {
                arizaSuresi.Stop();
            }
            return t.Length;
        }

        void Say(long a, int n)
        {
            Ariza++;
            for (long y = a / S; y * S < a + n; y++)
                arizali.Add(y);
        }

        public void Dispose()
        {
            f.Dispose();
        }
    }

    /// Dosyanın diskteki bir parçası. Ofs -1 ise diskte yeri yoktur, sıfır okunur.
    struct Parca
    {
        public long Ofs,
            Boy;

        public Parca(long o, long b)
        {
            Ofs = o;
            Boy = b;
        }
    }

    /// Dağınık parçaları tek dosya gibi okutan akış.
    class ParcaAkisi : Stream
    {
        readonly HamKaynak k;
        readonly Parca[] p;
        readonly long[] bas;
        readonly long boy;
        long yer;
        int son;

        public ParcaAkisi(HamKaynak k, List<Parca> l, long boy)
        {
            this.k = k;
            p = l.Where(x => x.Boy > 0).ToArray();
            bas = new long[p.Length + 1];
            for (int i = 0; i < p.Length; i++)
                bas[i + 1] = bas[i] + p[i].Boy;
            this.boy = Math.Min(boy, bas[p.Length]);
        }

        public override int Read(byte[] b, int o, int n)
        {
            if (k.Koptu)
                throw new BellekKoptu();
            n = (int)Math.Min(n, boy - yer);
            if (n <= 0)
                return 0;
            if (yer < bas[son] || yer >= bas[son + 1])
            {
                int i = Array.BinarySearch(bas, yer);
                son = i >= 0 ? i : ~i - 1;
            }
            var x = p[son];
            long ic = yer - bas[son];
            int m = (int)Math.Min(n, x.Boy - ic);
            if (x.Ofs < 0)
                Array.Clear(b, o, m);
            else
            {
                int okunan = k.Oku(x.Ofs + ic, b, o, m);
                if (k.Koptu)
                    throw new BellekKoptu();
                if (okunan < m)
                    Array.Clear(b, o + okunan, m - okunan);
            }
            yer += m;
            return m;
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

        public override long Seek(long o, SeekOrigin s)
        {
            return yer =
                s == SeekOrigin.Begin ? o
                : s == SeekOrigin.Current ? yer + o
                : boy + o;
        }

        public override void Flush() { }

        public override void SetLength(long v)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] b, int o, int n)
        {
            throw new NotSupportedException();
        }
    }

    class Kayip
    {
        public string Ad,
            Klasor,
            Kaynak,
            Not;
        public long Boyut,
            Dogal;
        public List<Parca> Parcalar = new List<Parca>();
        public byte[] Yerlesik;
        public DateTime? Tarih;
        public Durum Durum = Durum.Bozuk;
        public bool Silinmis = true;

        /// Yerinin bir bölümünü (ya da başını) şu anda başka dosya kullanıyor. Ozetli: içeriğin tamamı sağlama toplamından geçti.
        public bool UzerineYazilmis,
            BasiDolu,
            Ozetli;
        public string Uz
        {
            get { return Dosya.Uzanti(Ad); }
        }

        public Stream Ac(HamKaynak k)
        {
            return Yerlesik != null ? (Stream)new MemoryStream(Yerlesik, false) : new ParcaAkisi(k, Parcalar, Boyut);
        }

        /// Biçimin kendi söylediği boy, klasör kaydındaki boyla uyuşuyor mu?
        public bool BoyuTutuyor(long pay)
        {
            return Dogal > 0 && Math.Abs(Dogal - Boyut) < pay;
        }
    }

    class KurtarmaSonucu
    {
        public string DosyaSistemi,
            Hedef;
        public int Bulunan,
            Yazilan,
            Tekrar,
            Bozuk,
            Yazilamayan,
            YerYok;
        public long OkunamayanBayt;

        /// Alınmayanlar: programlar ve kısayollar; silinmiş betik, sistem ve geçici dosyaları; bilgisayar diskinde belge sayılmayan türler; sıkıştırılmış ya da şifreli olanlar.
        public int ProgramAtlanan,
            GereksizAtlanan,
            TurAtlanan,
            SikisikAtlanan;
        public Dictionary<string, int> Turler = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<Durum, int> Durumlar = new Dictionary<Durum, int>();
        public List<string> Notlar = new List<string>();
        public bool Iptal,
            YazmaIptal,
            SsdSilmis,
            Koptu;
    }

    class Kurtarici
    {
        public static readonly HashSet<string> Belgeler = new HashSet<string>
        {
            ".doc",
            ".docx",
            ".docm",
            ".dotx",
            ".xls",
            ".xlsx",
            ".xlsm",
            ".ppt",
            ".pptx",
            ".pptm",
            ".pps",
            ".ppsx",
            ".pdf",
            ".odt",
            ".ods",
            ".odp",
            ".rtf",
            ".txt",
            ".csv",
            ".md",
            ".udf",
            ".epub",
            ".msg",
            ".eml",
            ".pub",
            ".accdb",
            ".mdb",
            ".jpg",
            ".jpeg",
            ".jfif",
            ".png",
            ".gif",
            ".bmp",
            ".heic",
            ".webp",
            ".tif",
            ".tiff",
            ".psd",
            ".ai",
            ".cdr",
            ".svg",
            ".dwg",
            ".dxf",
            ".raw",
            ".cr2",
            ".nef",
            ".arw",
            ".dng",
            ".mp4",
            ".mov",
            ".avi",
            ".mkv",
            ".m4v",
            ".3gp",
            ".wmv",
            ".mts",
            ".mp3",
            ".wav",
            ".m4a",
            ".ogg",
            ".flac",
            ".aac",
            ".zip",
            ".rar",
            ".7z",
        };

        /// Bilgisayarın kendi diskinde aranan öteki kullanıcı dosyaları.
        static readonly HashSet<string> Digerleri = new HashSet<string>
        {
            ".pst",
            ".one",
            ".vsd",
            ".vsdx",
            ".mpp",
            ".indd",
            ".eps",
            ".psb",
            ".kml",
            ".kmz",
            ".gpx",
            ".sav",
            ".srt",
            ".pages",
            ".numbers",
            ".key",
            ".sql",
            ".skp",
            ".max",
            ".blend",
            ".3ds",
            ".obj",
            ".stl",
            ".step",
            ".stp",
            ".ipt",
            ".iam",
            ".sldprt",
            ".sldasm",
            ".rvt",
            ".aep",
            ".prproj",
            ".mid",
            ".amr",
            ".opus",
            ".webm",
            ".flv",
            ".mpg",
            ".mpeg",
            ".m2ts",
            ".vob",
            ".orf",
            ".rw2",
            ".raf",
            ".xps",
            ".djvu",
            ".mobi",
            ".tex",
            ".bib",
        };

        // Virüs taşıyabilecek türler kurtarılmaz. Silinmemiş dosyalar alınırken yalnız çalıştırılabilir olanlar dışarıda kalır. Hepsi sayılır ve söylenir.
        static readonly HashSet<string> Tehlikeli = new HashSet<string>
        {
            ".exe",
            ".scr",
            ".com",
            ".pif",
            ".lnk",
            ".vbs",
            ".vbe",
            ".jse",
            ".wsf",
            ".hta",
        };
        static readonly HashSet<string> SilinmisteGereksiz = new HashSet<string>
        {
            ".js",
            ".inf",
            ".dll",
            ".sys",
            ".tmp",
            ".bat",
            ".cmd",
            ".ps1",
        };

        readonly HamKaynak k;
        readonly string kaynakYol;
        public CancellationToken Iptal,
            YazmaIptal;
        public Action<string, double, int> Ilerledi = delegate { };

        /// Flaşta uzantısı tanınmayan dosyalar da alınır; bilgisayar diskinde yalnız belge, görsel, ses, video ve arşiv.
        public bool HerTur = true,
            DerinTarama = true,
            SaglamlarDa;
        readonly List<Kayip> bulunan = new List<Kayip>();
        Func<long, bool> dolu;
        long veriOfs,
            kumeBoy,
            kumeSay;
        string fs = "Bilinmiyor";
        readonly KurtarmaSonucu r = new KurtarmaSonucu();
        Fat fat;
        bool hasarli;
        readonly Dictionary<long, long> yetim = new Dictionary<long, long>();
        readonly HashSet<long> gezilen = new HashSet<long>();

        /// İlk "Durdur" yalnız diski okumayı keser; o ana kadar görülen dosyalar yine denetlenip kaydedilir. İkincisi her şeyi durdurur.
        bool okumaBitti;
        bool Dur
        {
            get { return YazmaIptal.IsCancellationRequested || !okumaBitti && Iptal.IsCancellationRequested; }
        }
        const string Kayittan = "Klasör kaydı",
            Imzadan = "İçerik imzası",
            KarisikNot = "yerini başka bir dosya da kullanmış; içeriği karışmış olabilir";

        public Kurtarici(string kaynak)
        {
            // Kilitli bir BitLocker belleğinin her sektörü okuma hatası verir; donanım arızasıyla karışmasın diye önce Windows'a sorulur.
            if (Birim(kaynak) && Surucu.Hal(kaynak.Substring(4, 2) + "\\") == Surucu.BitLockerKilidi)
                throw new KilitliBellek();
            kaynakYol = kaynak;
            k = new HamKaynak(kaynak);
        }

        /// Windows "tara ve onar" deyince sahipsiz kalan içeriği FOUND.000 klasörüne FILE0000.CHK adıyla koyar. İçinde kullanıcının belgesi durur; türü içeriğinden bulunup öyle verilir.
        static readonly Regex OnarimArtigi = new Regex(@"^FILE\d{4}\.CHK$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        static bool Birim(string kaynak)
        {
            return kaynak.StartsWith(@"\\.\", StringComparison.Ordinal) && kaynak.Length >= 6;
        }

        public KurtarmaSonucu Calistir(string hedef)
        {
            using (k)
            {
                HedefiDene(hedef);
                r.Hedef = hedef;
                try
                {
                    DosyaSistemi();
                }
                catch (BellekKoptu)
                {
                    throw;
                }
                catch (KilitliBellek)
                {
                    throw;
                }
                catch (Exception e)
                {
                    r.Notlar.Add("Dosya sistemi okunamadı (" + e.Message + "), içerik imzalarıyla devam edildi");
                    if (kumeBoy <= 0 || kumeSay <= 0)
                    {
                        dolu = null;
                        kumeBoy = veriOfs = kumeSay = 0;
                    }
                }
                r.DosyaSistemi = fs;
                okumaBitti = false;
                Kopuk();
                SsdMi();
                var aday = DerinTarama && !Iptal.IsCancellationRequested ? IzAra() : new List<long>();
                okumaBitti = true;
                Kopuk();
                if (fat != null)
                    fat.YetimleriGez();
                foreach (var z in bulunan)
                    KutudanAdla(z);
                Cakisanlar();
                AdsizlariAl(aday);
                r.Iptal = Iptal.IsCancellationRequested;
                Kopuk();
                Yazdir(hedef);
                r.OkunamayanBayt = k.ArizaliBayt;
                if (r.OkunamayanBayt > 0)
                    r.Notlar.Add(
                        "Belleğin "
                            + (
                                r.OkunamayanBayt < 1048576
                                    ? r.OkunamayanBayt / 1024 + " KB"
                                    : (r.OkunamayanBayt / 1048576.0).ToString("0.#", new CultureInfo("tr-TR")) + " MB"
                            )
                            + "'ı donanım arızası yüzünden okunamadı. Bu belleği artık kullanmayın."
                    );
                return r;
            }
        }

        void Kopuk()
        {
            if (k.Koptu)
                throw new BellekKoptu();
        }

        /// Saatler süren aramadan sonra değil, başlamadan önce anlaşılmalı: hedefe yazılabiliyor mu, hedef kaynağın kendisi mi?
        void HedefiDene(string hedef)
        {
            if (hedef.Length < 3 || hedef[1] != ':' && !hedef.StartsWith(@"\\", StringComparison.Ordinal))
                throw new IOException("Hedef klasörün tam yolu gerekli: " + hedef);
            if (Birim(kaynakYol))
            {
                // Harfe bakmak yetmez: Masaüstü başka diske giden bir bağlantı olabilir. Klasörün gerçekten durduğu birim karşılaştırılır.
                string seri = Surucu.Seri(kaynakYol.Substring(4, 2) + "\\");
                if (
                    char.ToUpperInvariant(kaynakYol[4]) == char.ToUpperInvariant(hedef[0])
                    || !string.IsNullOrEmpty(seri) && Surucu.GercekSeri(hedef) == seri
                )
                    throw new IOException("Kurtarılan dosyalar aranan sürücünün üstüne yazılamaz; başka bir disk seçin");
            }
            try
            {
                Dosya.KlasorAc(hedef);
                string d = Dosya.Birlestir(hedef, "~yazma denemesi.gecici");
                Dosya.Yaz(d, new byte[] { 1 });
                Dosya.Sil(d);
            }
            catch (IOException e)
            {
                try
                {
                    Dosya.KlasorSil(hedef);
                }
                catch (IOException) { }
                throw new HedefKapali(e.Message);
            }
        }

        /// Kilitli BitLocker biriminin ilk sektöründe her zaman bulunan kimlik. Taşınabilir belleklerde baş taraf FAT32 gibi görünür, bu yüzden adına değil kimliğine bakılır.
        static readonly byte[] BitLockerKimligi = new Guid("4967d63b-2e29-4ad8-8399-f6a339e3d001").ToByteArray();

        void FatTara(byte[] b, string ek)
        {
            var f = new Fat(this);
            fs = f.Tara(b) + ek;
            fat = f;
        } // ancak düzgün okunduysa kullanılır

        void DosyaSistemi()
        {
            byte[] b = k.Oku(0, 512);
            string o = Encoding.ASCII.GetString(b, 3, 8);
            if (Imza.Ara(b, BitLockerKimligi, 0) >= 0)
                throw new KilitliBellek();
            if (o == "NTFS    ")
            {
                fs = "NTFS";
                new Ntfs(this).Tara(b);
                return;
            }
            if (o == "EXFAT   ")
            {
                fs = "exFAT";
                new ExFat(this).Tara(b);
                return;
            }
            if (Fat.Uyar(b))
                try
                {
                    FatTara(b, "");
                    return;
                }
                catch (InvalidDataException) { } // baş sektör bozuksa yedeğine bakılır
            byte[] y = k.Oku(6 * 512, 512);
            if (Fat.Uyar(y))
            {
                FatTara(y, " (yedek açılış sektöründen)");
                return;
            }
            r.Notlar.Add("Tanınan bir dosya sistemi yok, yalnız içerik imzalarıyla arandı");
        }

        /// Alınacaksa true. Alınmayanlar sayılır ki kullanıcı neyin eksik olduğunu bilsin.
        bool Istenir(string ad, bool silik)
        {
            string u = Dosya.Uzanti(ad);
            if (ad.StartsWith("~$", StringComparison.Ordinal) || KutuBilgi.IsMatch(ad))
                return false;
            if (Tehlikeli.Contains(u))
            {
                r.ProgramAtlanan++;
                return false;
            }
            if (silik && (SilinmisteGereksiz.Contains(u) || Imza.SistemOgesi(ad, true)))
            {
                r.GereksizAtlanan++;
                return false;
            }
            if (HerTur || Belgeler.Contains(u) || Digerleri.Contains(u))
                return true;
            r.TurAtlanan++;
            return false;
        }

        // ============================================================ ortak araçlar
        /// Ardışık kümeleri tek parçada toplar.
        static List<Parca> Bitistir(IEnumerable<Parca> p)
        {
            var l = new List<Parca>();
            foreach (var x in p)
            {
                int s = l.Count - 1;
                if (s >= 0 && l[s].Ofs >= 0 && l[s].Ofs + l[s].Boy == x.Ofs)
                    l[s] = new Parca(l[s].Ofs, l[s].Boy + x.Boy);
                else
                    l.Add(x);
            }
            return l;
        }

        /// Dosyaya yer ayrılmış ama sonuna kadar yazılmamışsa Windows kalanı sıfır okutur; diskteki eski artıklar dosyaya karışmamalı.
        static List<Parca> Kirp(List<Parca> p, long boyut, long yazili)
        {
            if (yazili < 0 || yazili >= boyut)
                return p;
            var l = new List<Parca>();
            long kalan = yazili;
            foreach (var x in p)
            {
                if (kalan <= 0)
                    break;
                long n = Math.Min(kalan, x.Boy);
                l.Add(new Parca(x.Ofs, n));
                kalan -= n;
            }
            long son = Math.Min(p.Sum(x => x.Boy), boyut) - (yazili - kalan);
            if (son > 0)
                l.Add(new Parca(-1, son));
            return l;
        }

        // Geri Dönüşüm Kutusu dosyayı "$RAB12CD.docx" adıyla, asıl adını ve yerini de yanındaki "$IAB12CD.docx" kaydında tutar. Kutuyu boşaltmak en yaygın silme yoludur.
        static readonly Regex KutuBilgi = new Regex(@"^\$I[0-9A-Z]{6}(\..*)?$", RegexOptions.CultureInvariant);

        /// "kutunun klasörü|AB12CD.docx" → asıl yol
        readonly Dictionary<string, string> kutu = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        static string KutuAsilYol(byte[] b)
        {
            if (b == null || b.Length < 28)
                return null;
            long surum = BitConverter.ToInt64(b, 0);
            int o = surum == 2 ? 28 : 24,
                n = surum == 2 ? BitConverter.ToInt32(b, 24)
                : surum == 1 ? 260
                : 0;
            if (n <= 0 || n > 32767)
                return null;
            string y = Encoding.Unicode.GetString(b, o, Math.Min(n * 2, b.Length - o) & ~1);
            int z = y.IndexOf('\0');
            if (z >= 0)
                y = y.Substring(0, z);
            return y.Length > 3 && y[1] == ':' && y[2] == '\\' ? y.Substring(3) : null;
        }

        void KutudanAdla(Kayip z)
        {
            string tam = string.IsNullOrEmpty(z.Klasor) ? z.Ad : z.Klasor + "\\" + z.Ad;
            if (tam.IndexOf("\\$R", StringComparison.OrdinalIgnoreCase) < 0)
                return;
            var p = tam.Split('\\');
            for (int i = 1; i < p.Length; i++)
            {
                string asil;
                if (
                    !p[i].StartsWith("$R", StringComparison.OrdinalIgnoreCase)
                    || !kutu.TryGetValue(string.Join("\\", p, 0, i) + "|" + p[i].Substring(2), out asil)
                )
                    continue;
                var y = asil.Split('\\').Where(x => x.Length > 0).Select(Temiz).Concat(p.Skip(i + 1)).ToList();
                z.Ad = y[y.Count - 1];
                z.Klasor = string.Join("\\", y.Take(y.Count - 1));
                return;
            }
        }

        // ============================================================ FAT12, FAT16, FAT32
        class Fat
        {
            readonly Kurtarici u;
            uint[] tablo,
                oteki;
            long kok,
                sahipli,
                kokOfs,
                yakin;
            int tip,
                kokBoy;

            public Fat(Kurtarici k)
            {
                u = k;
            }

            const uint BozukKume = 0x0FFFFFF7;

            /// Duran dosya ve klasörlerin kümeleri. Dolu görünüp burada olmayan küme sahipsizdir: bellek işlem bitmeden çekilmiştir ve orada kayıp bir dosya duruyor olabilir.
            BitArray sahip;
            readonly List<KeyValuePair<Kayip, long>> bekleyen = new List<KeyValuePair<Kayip, long>>();
            bool yetimde,
                tamGezildi;

            void Sahiplen(long c)
            {
                for (; Gecerli(c) && !sahip[(int)c]; c = tablo[c])
                    sahip[(int)c] = true;
            }

            bool Sahipsiz(long c)
            {
                return Gecerli(c) && tablo[c] != 0 && tablo[c] != BozukKume && !sahip[(int)c];
            }

            public static bool Uyar(byte[] b)
            {
                int bs = BitConverter.ToUInt16(b, 11),
                    spc = b[13],
                    nf = b[16];
                if (
                    b[510] != 0x55
                    || b[511] != 0xAA
                    || bs != 512 && bs != 1024 && bs != 2048 && bs != 4096
                    || spc == 0
                    || (spc & spc - 1) != 0
                    || nf < 1
                    || nf > 2
                    || BitConverter.ToUInt16(b, 14) == 0
                    || b[21] < 0xF0
                )
                    return false;
                return BitConverter.ToUInt16(b, 22) != 0
                    ? BitConverter.ToUInt16(b, 17) != 0
                    : BitConverter.ToUInt32(b, 36) != 0 && BitConverter.ToUInt32(b, 44) >= 2;
            }

            public string Tara(byte[] b)
            {
                int bs = BitConverter.ToUInt16(b, 11),
                    spc = b[13],
                    ayrik = BitConverter.ToUInt16(b, 14),
                    nf = b[16],
                    giris = BitConverter.ToUInt16(b, 17);
                long fsz = BitConverter.ToUInt16(b, 22),
                    top = BitConverter.ToUInt16(b, 19);
                bool f32 = fsz == 0;
                if (f32)
                {
                    fsz = BitConverter.ToUInt32(b, 36);
                    kok = BitConverter.ToUInt32(b, 44);
                }
                if (top == 0)
                    top = BitConverter.ToUInt32(b, 32);
                u.kumeBoy = (long)bs * spc;
                kokOfs = (ayrik + nf * fsz) * bs;
                kokBoy = f32 ? 0 : (giris * 32 + bs - 1) / bs * bs;
                u.veriOfs = kokOfs + kokBoy;
                u.kumeSay = (Math.Min(top * bs, u.k.Boy) - u.veriOfs) / u.kumeBoy;
                if (u.kumeSay <= 0)
                {
                    u.kumeBoy = u.veriOfs = 0;
                    throw new InvalidDataException("açılış sektörü geçersiz");
                }
                tip =
                    f32 ? 32
                    : u.kumeSay < 4085 ? 12
                    : 16;
                uint[] f1 = TabloOku((long)ayrik * bs, fsz * bs),
                    f2 = nf > 1 ? TabloOku((ayrik + fsz) * bs, fsz * bs) : null;
                // Yarım kalmış yazmada iki kopyadan biri bozulur; daha tutarlı olan kullanılır.
                bool ikinci = f2 != null && Bozukluk(f2) < Bozukluk(f1);
                tablo = ikinci ? f2 : f1;
                oteki = ikinci ? f1 : f2;
                u.dolu = c => c + 2 < tablo.Length && tablo[c + 2] != 0;
                Kokten();
                // Dolu görünen alanın çoğu hiçbir klasöre bağlı değilse kök dizin ezilmiştir: duran dosyalar da görünmüyordur, onlar da alınır.
                long d = 0;
                for (int i = 2; i < tablo.Length; i++)
                    if (tablo[i] != 0 && tablo[i] != BozukKume)
                        d++;
                if (d - sahipli > 64 && sahipli < d * 0.6)
                {
                    u.hasarli = true;
                    u.SaglamlarDa = true;
                    u.r.Notlar.Add("Belleğin klasör tablosu bozuk; duran dosyalar da klasör ağacı yeniden kurularak alındı");
                    u.gezilen.Clear();
                    u.bulunan.Clear();
                    u.r.ProgramAtlanan = u.r.GereksizAtlanan = u.r.TurAtlanan = 0;
                    Kokten();
                }
                tamGezildi = !u.Dur;
                if (tamGezildi && !u.hasarli)
                    u.dolu = c => c + 2 < tablo.Length && tablo[c + 2] != 0 && !Sahipsiz(c + 2);
                return "FAT" + tip;
            }

            void Kokten()
            {
                sahipli = 0;
                yakin = 2;
                sahip = new BitArray(tablo.Length);
                bekleyen.Clear();
                if (tip == 32)
                    Klasor(kok, "", false, 0);
                else
                    Girdiler(u.k.Oku(kokOfs, kokBoy), "", false, 0, new List<byte[]>());
            }

            uint[] TabloOku(long o, long n)
            {
                long adet = u.kumeSay + 2;
                n = Math.Min(
                    n,
                    tip == 32 ? adet * 4
                        : tip == 16 ? adet * 2
                        : adet * 3 / 2 + 2
                );
                var f = new uint[
                    Math.Min(
                        adet,
                        tip == 32 ? n / 4
                            : tip == 16 ? n / 2
                            : n * 2 / 3
                    )
                ];
                const int p = 4 << 20;
                if (tip == 32)
                {
                    // Büyük bellekte tablo 2 GB'ı aşabilir; bayt konumu yerine giriş numarasıyla kopyalanır.
                    for (long i = 0; i < f.LongLength; i += p / 4)
                    {
                        int m = (int)Math.Min(p / 4, f.LongLength - i);
                        byte[] t = u.k.Oku(o + i * 4, m * 4);
                        for (int j = 0; j < m; j++)
                            f[i + j] = BitConverter.ToUInt32(t, j * 4) & 0x0FFFFFFF;
                    }
                    return f;
                }
                byte[] b = u.k.Oku(o, (int)n);
                for (int i = 0; i < f.Length; i++)
                {
                    uint v;
                    if (tip == 16)
                        v = BitConverter.ToUInt16(b, i * 2);
                    else
                    {
                        int q = i * 3 / 2;
                        if (q + 1 >= b.Length)
                            break;
                        v = (uint)(b[q] | b[q + 1] << 8);
                        v = (i & 1) != 0 ? v >> 4 : v & 0xFFF;
                    }
                    uint son = tip == 16 ? 0xFFF8u : 0xFF8u;
                    f[i] =
                        v >= son ? 0x0FFFFFFF
                        : v == son - 1 ? 0x0FFFFFF7
                        : v;
                }
                return f;
            }

            int Bozukluk(uint[] f)
            {
                int n = tip != 32 || (f[0] & 0xFFFFF00) == 0xFFFFF00 ? 0 : 1000;
                for (int i = 2; i < f.Length; i++)
                    if (f[i] != 0 && f[i] < 0x0FFFFFF7)
                    {
                        if (f[i] < 2 || f[i] >= f.Length)
                            n += 10;
                        else if (f[i] != i + 1)
                            n++;
                    }
                return n;
            }

            long Yer(long c)
            {
                return u.veriOfs + (c - 2) * u.kumeBoy;
            }

            bool Gecerli(long c)
            {
                return c >= 2 && c < u.kumeSay + 2 && c < tablo.Length;
            }

            static long IlkKume(byte[] b, int i)
            {
                return (long)BitConverter.ToUInt16(b, i + 20) << 16 | BitConverter.ToUInt16(b, i + 26);
            }

            static bool NoktaliBas(byte[] b, int i)
            {
                return i + 64 <= b.Length
                    && Encoding.ASCII.GetString(b, i, 11) == ".          "
                    && (b[i + 11] & 0x10) != 0
                    && b[i + 32] == '.'
                    && b[i + 33] == '.';
            }

            bool KlasorMu(long c, long kendi)
            {
                if (!Gecerli(c))
                    return false;
                byte[] b = u.k.Oku(Yer(c), 64);
                return NoktaliBas(b, 0) && (kendi < 0 || IlkKume(b, 0) == kendi);
            }

            /// Hiçbir yere bağlı olmayan klasör: flaş biçimlenmiş ya da kök dizini ezilmişse ağaç bunlardan kurulur.
            public void Yetim(long c, byte[] b, int i)
            {
                if (Gecerli(c) && NoktaliBas(b, i) && IlkKume(b, i) == c && !u.gezilen.Contains(c))
                    u.yetim[c] = IlkKume(b, i + 32);
            }

            public void YetimleriGez()
            {
                int no = 0;
                yetimde = true;
                foreach (bool ustte in new[] { true, false })
                foreach (var y in u.yetim.OrderBy(x => x.Key).ToList())
                {
                    if (u.Dur)
                        return;
                    if (u.gezilen.Contains(y.Key) || ustte && u.yetim.ContainsKey(y.Value))
                        continue;
                    int o = u.bulunan.Count;
                    Klasor(y.Key, "Kayıp Klasör " + (++no).ToString(CultureInfo.InvariantCulture), tablo[y.Key] == 0, 1);
                    if (u.bulunan.Count == o)
                        no--;
                }
                if (tamGezildi)
                    SahipsizdenAdla();
            }

            /// Silme bitmeden çekilen bellekte dosyanın yeri boşaltılmamış, zinciri yerinde kalmıştır. Sahibi olmayan ve boyu tam uyan zincir o dosyanındır.
            void SahipsizdenAdla()
            {
                long adim = 0; // tablosu bozuk bellekte zincir kendine dönebilir; toplam emek sınırlıdır
                foreach (var b in bekleyen)
                {
                    var z = b.Key;
                    long n = (z.Boyut + u.kumeBoy - 1) / u.kumeBoy;
                    if (u.Dur || adim > 200000000)
                        return;
                    if (z.Durum != Durum.Bozuk)
                        continue;
                    foreach (long a in Adaylar(b.Value))
                    {
                        long m = 0;
                        for (long c = a; m <= n && Sahipsiz(c); c = tablo[c])
                            m++;
                        adim += m;
                        if (m != n || !BasUyar(z.Uz, u.k.Oku(Yer(a), 64)))
                            continue;
                        z.BasiDolu = z.UzerineYazilmis = false;
                        z.Not = null;
                        z.Parcalar = Zincir(tablo, a, z.Boyut);
                        u.Bak(z);
                        if (z.Durum <= Durum.Denetlenemedi)
                        {
                            Sahiplen(a);
                            break;
                        }
                        z.Durum = Durum.Bozuk;
                        z.BasiDolu = true;
                        z.Not = null;
                    }
                }
            }

            void Klasor(long bas, string yol, bool silik, int derin)
            {
                if (!Gecerli(bas) || derin > 60 || u.Dur || !u.gezilen.Add(bas))
                    return;
                u.Ilerledi("Silinmiş kayıtlar okunuyor: " + (yol == "" ? "\\" : yol), -1, u.bulunan.Count);
                long once = yakin;
                yakin = bas;
                // Bir klasör en çok 65.536 kayıt, yani 2 MB tutar; bozuk zincir kendine dönerse orada durulur.
                long enCok = Math.Max(1, (2L << 20) / u.kumeBoy);
                var kume = new List<long>();
                var gorulen = new HashSet<long>();
                long c = bas;
                if (!silik)
                    while (Gecerli(c) && kume.Count <= enCok && gorulen.Add(c))
                    {
                        kume.Add(c);
                        sahip[(int)c] = true;
                        sahipli++;
                        c = tablo[c];
                    }
                else
                {
                    kume.Add(c);
                    for (long d = c + 1; Gecerli(d) && kume.Count < Math.Min(256, enCok) && tablo[d] == 0 && !KlasorMu(d, -1); d++)
                    {
                        byte[] t = u.k.Oku(Yer(d), 32);
                        if (t[0] == 0 || t[11] != 0x0F && ((t[11] & 0xC0) != 0 || t[0] < 0x20))
                            break;
                        kume.Add(d);
                    }
                }
                var uzun = new List<byte[]>();
                foreach (long q in kume)
                    if (!Girdiler(u.k.Oku(Yer(q), (int)u.kumeBoy), yol, silik, derin, uzun))
                        break;
                yakin = once;
            }

            /// Klasör kayıtlarını işler; sona gelindiyse false.
            bool Girdiler(byte[] b, string yol, bool silik, int derin, List<byte[]> uzun)
            {
                for (int i = 0; i + 32 <= b.Length; i += 32)
                {
                    if (b[i] == 0)
                        return false;
                    bool sil = b[i] == 0xE5;
                    byte oz = b[i + 11];
                    if (oz == 0x0F)
                    {
                        if (uzun.Count > 60)
                            uzun.Clear();
                        var x = new byte[32];
                        Buffer.BlockCopy(b, i, x, 0, 32);
                        uzun.Add(x);
                        continue;
                    }
                    if ((oz & 0x08) != 0 || b[i] == '.')
                    {
                        uzun.Clear();
                        continue;
                    }
                    string ad = UzunAd(uzun, b, i, sil);
                    uzun.Clear();
                    long ilk = tip == 32 ? IlkKume(b, i) : BitConverter.ToUInt16(b, i + 26),
                        boy = BitConverter.ToUInt32(b, i + 28);
                    bool s = sil || silik;
                    if ((oz & 0x10) != 0)
                    {
                        string alt = Dosya.Birlestir(yol, ad).TrimStart('\\');
                        if (!s)
                            Klasor(ilk, alt, false, derin + 1);
                        else
                            foreach (long a in Adaylar(ilk))
                                if (Gecerli(a) && tablo[a] == 0 && KlasorMu(a, a))
                                {
                                    Klasor(a, alt, true, derin + 1);
                                    break;
                                }
                        continue;
                    }
                    if (!s && boy > 0)
                    {
                        sahipli += (boy + u.kumeBoy - 1) / u.kumeBoy;
                        if (!OnarimArtigi.IsMatch(ad))
                            Sahiplen(ilk);
                    } // boyu 0 kalmış dosyanın zinciri sahipsiz sayılır; içeriği orada duruyor olabilir
                    if (KutuBilgi.IsMatch(ad) && boy >= 28 && boy < 66000)
                    {
                        foreach (long a in s ? Adaylar(ilk) : new[] { ilk })
                        {
                            string asil = Gecerli(a) ? KutuAsilYol(u.k.Oku(Yer(a), (int)boy)) : null;
                            if (asil != null)
                            {
                                u.kutu[yol + "|" + ad.Substring(2)] = asil;
                                break;
                            }
                        }
                        continue;
                    }
                    if (boy == 0 || !s && !u.SaglamlarDa && !yetimde || boy > u.k.Boy || !u.Istenir(ad, s))
                        continue;
                    var z = new Kayip
                    {
                        Ad = ad,
                        Klasor = yol,
                        Boyut = boy,
                        Tarih = Tarih(BitConverter.ToUInt16(b, i + 24), BitConverter.ToUInt16(b, i + 22)),
                        Silinmis = s,
                        Kaynak = Kayittan,
                    };
                    if (s)
                        SilikDosya(z, ilk);
                    else
                        DuranDosya(z, ilk);
                    u.bulunan.Add(z);
                    u.Kopuk();
                    if (u.Dur)
                        return false;
                }
                return true;
            }

            /// Windows FAT32'de silerken ilk küme numarasının üst yarısını sıfırlar; her olası üst yarı içerikle sınanır.
            IEnumerable<long> Adaylar(long ilk)
            {
                if (ilk > 65535 || tip != 32)
                {
                    if (Gecerli(ilk))
                        yield return ilk;
                    yield break;
                }
                for (long a = ilk; a < u.kumeSay + 2; a += 65536)
                    if (a >= 2)
                        yield return a;
            }

            List<Parca> Zincir(uint[] f, long ilk, long boy)
            {
                var p = new List<Parca>();
                long d = ilk;
                for (long n = 0; n < boy && Gecerli(d) && d < f.Length; n += u.kumeBoy)
                {
                    p.Add(new Parca(Yer(d), u.kumeBoy));
                    d = f[d];
                }
                return Bitistir(p);
            }

            /// Dolu bir kümede başlayan sahipsiz dosyanın kendi zinciri; küme boşsa null.
            public List<Parca> DoluZincir(long y)
            {
                long c = (y - u.veriOfs) / u.kumeBoy + 2;
                return y >= u.veriOfs && (y - u.veriOfs) % u.kumeBoy == 0 && Gecerli(c) && tablo[c] != 0
                    ? Zincir(tablo, c, 4L << 30)
                    : null;
            }

            /// Duran dosyada zincir esastır. Zincir sağlam bir dosya vermiyorsa bitişik yerleşim ve tablonun öteki kopyası da denenir; dosyayı açan kazanır.
            void DuranDosya(Kayip z, long ilk)
            {
                if (!Gecerli(ilk))
                    return;
                List<Parca> iyi = null;
                Durum ed = Durum.Bozuk;
                bool eo = false;
                long tam = (z.Boyut + u.kumeBoy - 1) / u.kumeBoy * u.kumeBoy;
                for (int i = 0; i < 3 && (iyi == null || ed > Durum.Denetlenemedi); i++)
                {
                    if (i == 2 && oteki == null)
                        break;
                    z.Parcalar =
                        i == 0 ? Zincir(tablo, ilk, z.Boyut)
                        : i == 1 ? new List<Parca> { new Parca(Yer(ilk), tam) }
                        : Zincir(oteki, ilk, z.Boyut);
                    u.Bak(z);
                    if (iyi == null || z.Durum < ed)
                    {
                        iyi = z.Parcalar;
                        ed = z.Durum;
                        eo = z.Ozetli;
                    }
                }
                z.Parcalar = iyi;
                z.Durum = ed;
                z.Ozetli = eo;
            }

            /// "a" kümesinden başlayıp yalnız boş kümeleri izleyen "n" küme.
            void Serbest(Kayip z, long a, long n)
            {
                var p = new List<Parca>();
                z.UzerineYazilmis = false;
                for (long c = a, m = 0; m < n && Gecerli(c); c++)
                {
                    if (tablo[c] != 0)
                    {
                        z.UzerineYazilmis = true;
                        continue;
                    }
                    p.Add(new Parca(Yer(c), u.kumeBoy));
                    m++;
                }
                z.Parcalar = Bitistir(p);
            }

            void SilikDosya(Kayip z, long ilk)
            {
                long yabanci = 0;
                List<Parca> iyi = null;
                Durum ed = Durum.Bozuk;
                bool iyiBoyu = true,
                    iyiOzet = false;
                long iyiDogal = 0,
                    iyiKume = 0,
                    n = (z.Boyut + u.kumeBoy - 1) / u.kumeBoy;
                int uygun = 0,
                    serbest = 0;
                z.BasiDolu = true;
                var olasi = new List<List<Parca>>();
                foreach (long a in Adaylar(ilk).OrderBy(a => Math.Abs(a - yakin))) // aynı klasörün dosyaları çoğunlukla yan yana yazılır
                {
                    if (u.YazmaIptal.IsCancellationRequested)
                        break;
                    if (!Gecerli(a) || tablo[a] != 0)
                        continue;
                    z.BasiDolu = false;
                    serbest++;
                    byte[] ilkler = u.k.Oku(Yer(a), 64);
                    // Uzantısına uymayan aday elenir. Dosyanın durabileceği tek yer burasıysa ve içerik tanınıyorsa yine verilir; adı yanlış konmuş olabilir.
                    if (!BasUyar(z.Uz, ilkler))
                    {
                        if (Denet.Taninan(ilkler))
                            yabanci = a;
                        continue;
                    }
                    uygun++;
                    // Dosya yazılırken dolu kümelerin üzerinden atlanır. Aradaki dolu kümeler silindikten sonra da dolmuş olabilir; bu yüzden kesin sağlam denmez.
                    z.Not = null;
                    Serbest(z, a, n);
                    u.Bak(z);
                    bool boyuUyar = z.Dogal == 0 || z.BoyuTutuyor(u.kumeBoy);
                    Durum d = z.Durum;
                    if (d == Durum.Saglam && !boyuUyar)
                        d = Durum.Kismi;
                    if (iyi == null || d < ed)
                    {
                        iyi = z.Parcalar;
                        ed = d;
                        iyiBoyu = boyuUyar || z.Durum != Durum.Saglam;
                        iyiOzet = z.Ozetli;
                        iyiDogal = z.Dogal;
                        iyiKume = a;
                    }
                    if (z.Dogal == 0 && z.Durum <= Durum.Denetlenemedi)
                        olasi.Add(z.Parcalar);
                    if (ed == Durum.Saglam && iyiDogal > 0 || uygun > 64)
                        break; // boyu da tutan dosya kesindir; yazı gibi boyu bilinmeyen türlerde bütün adaylara bakılır
                }
                if (iyi == null)
                    bekleyen.Add(new KeyValuePair<Kayip, long>(z, ilk));
                if (iyi == null && serbest == 1 && yabanci > 0)
                {
                    Serbest(z, yabanci, n);
                    u.Bak(z);
                    iyi = z.Parcalar;
                    ed = z.Durum;
                }
                // Boyu tutmayan ama başka adayı da olmayan dosya odur: telefon fotoğraflarının sonuna fazladan veri eklenir.
                if (!iyiBoyu && uygun == 1)
                    ed = Durum.Saglam;
                z.Parcalar = iyi ?? new List<Parca>();
                z.Durum = iyi == null ? Durum.Bozuk : ed;
                z.Ozetli = iyiOzet;
                z.Dogal = iyiDogal;
                if (ed == Durum.Saglam && iyiDogal > 0)
                    yakin = iyiKume;
                if (olasi.Count < 2)
                    return;
                // Aynı yere uyan birden çok içerik var ve hangisinin bu dosya olduğu anlaşılamıyor: hepsi verilir, hiçbirine sağlam denmez.
                z.Parcalar = olasi[0];
                z.Durum = Durum.Kismi;
                z.Not = "bu ada uyan " + olasi.Count + " ayrı içerik bulundu; doğrusu öteki olabilir";
                string gv = Dosya.Govde(z.Ad);
                for (int i = 1; i < Math.Min(5, olasi.Count); i++)
                    u.bulunan.Add(
                        new Kayip
                        {
                            Ad = gv + " (olası " + (i + 1) + ")" + z.Ad.Substring(gv.Length),
                            Klasor = z.Klasor,
                            Boyut = z.Boyut,
                            Tarih = z.Tarih,
                            Kaynak = Kayittan,
                            Parcalar = olasi[i],
                            Durum = Durum.Kismi,
                            Not = z.Not,
                        }
                    );
            }

            static string UzunAd(List<byte[]> l, byte[] b, int i, bool sil)
            {
                // Kısa adlar açılış dilinin kod sayfasıyla yazılır; Türkçe Windows'ta 857.
                Encoding kod;
                try
                {
                    kod = Encoding.GetEncoding(CultureInfo.InstalledUICulture.TextInfo.OEMCodePage);
                }
                catch (Exception)
                {
                    kod = Encoding.Default;
                }
                string kisa = kod.GetString(b, i, 8).TrimEnd(' '),
                    uz = kod.GetString(b, i + 8, 3).TrimEnd(' ');
                if (sil && kisa.Length > 0)
                    kisa = "_" + kisa.Substring(1);
                if ((b[i + 12] & 8) != 0)
                    kisa = kisa.ToLowerInvariant();
                if ((b[i + 12] & 16) != 0)
                    uz = uz.ToLowerInvariant();
                string k = uz.Length == 0 ? kisa : kisa + "." + uz;
                if (l.Count == 0)
                    return Temiz(k);
                byte oz = l[l.Count - 1][13];
                int cs = 0;
                if (!sil)
                    for (int j = 0; j < 11; j++)
                        cs = ((cs & 1) << 7) + (cs >> 1) + b[i + j] & 255;
                if (!sil && cs != oz)
                    return Temiz(k);
                var s = new StringBuilder();
                for (int j = l.Count - 1; j >= 0 && l[j][13] == oz; j--)
                {
                    byte[] x = l[j];
                    var h = new byte[26];
                    Buffer.BlockCopy(x, 1, h, 0, 10);
                    Buffer.BlockCopy(x, 14, h, 10, 12);
                    Buffer.BlockCopy(x, 28, h, 22, 4);
                    s.Append(Encoding.Unicode.GetString(h));
                    if (!sil && (x[0] & 0x40) != 0)
                        break;
                }
                string t = s.ToString();
                int z = t.IndexOf('\0');
                if (z >= 0)
                    t = t.Substring(0, z);
                t = t.TrimEnd('\uFFFF');
                return t.Length > 0 ? Temiz(t) : Temiz(k);
            }

            static DateTime? Tarih(int d, int t)
            {
                try
                {
                    return new DateTime(1980 + (d >> 9), d >> 5 & 15, d & 31, t >> 11, t >> 5 & 63, Math.Min(59, (t & 31) * 2));
                }
                catch (ArgumentException)
                {
                    return null;
                }
            }
        }

        // ============================================================ exFAT
        class ExFat
        {
            readonly Kurtarici u;
            long fatO;
            byte[] bit;

            public ExFat(Kurtarici k)
            {
                u = k;
            }

            /// Duran dosya ve klasörlerin kümeleri. Bütün klasörler gezildikten sonra, dolu görünüp sahibi olmayan küme boş sayılır; o yüzden yeri dolu görünen silinmiş kayıtlara ikinci kez bakılır.
            BitArray sahip;
            bool gezildi;
            readonly List<Action> sonra = new List<Action>();

            void Sahiplen(long c, long boy, bool bitisik)
            {
                for (
                    long n = (boy + u.kumeBoy - 1) / u.kumeBoy;
                    sahip != null && n > 0 && Gecerli(c) && (bitisik || !sahip[(int)(c - 2)]);
                    n--
                )
                {
                    sahip[(int)(c - 2)] = true;
                    if (n > 1)
                        c = bitisik ? c + 1 : Sonraki(c);
                }
            }

            long Yer(long c)
            {
                return u.veriOfs + (c - 2) * u.kumeBoy;
            }

            bool Gecerli(long c)
            {
                return c >= 2 && c < u.kumeSay + 2;
            }

            byte[] blok;
            long blokYer = -1;

            long Sonraki(long c)
            {
                const int B = 65536;
                long y = fatO + c * 4,
                    a = y / B * B;
                if (a != blokYer)
                {
                    blok = u.k.Oku(a, B);
                    blokYer = a;
                }
                return BitConverter.ToUInt32(blok, (int)(y - a));
            }

            bool Dolu(long i)
            {
                return bit != null && i >> 3 < bit.Length && (bit[i >> 3] >> (int)(i & 7) & 1) != 0 && (!gezildi || sahip[(int)i]);
            }

            public void Tara(byte[] b)
            {
                if (b[108] < 9 || b[108] > 12 || b[109] > 25 - b[108])
                    throw new InvalidDataException("açılış sektörü geçersiz");
                int s = 1 << b[108];
                long kb = (long)s << b[109],
                    vo = (long)BitConverter.ToUInt32(b, 88) * s,
                    ks = Math.Min(BitConverter.ToUInt32(b, 92), (u.k.Boy - vo) / kb),
                    kok = BitConverter.ToUInt32(b, 96);
                if (ks <= 0 || kok < 2 || kok >= ks + 2)
                    throw new InvalidDataException("kök klasör bulunamadı");
                u.kumeBoy = kb;
                u.veriOfs = vo;
                u.kumeSay = ks;
                fatO = (long)BitConverter.ToUInt32(b, 80) * s;
                if (ks < int.MaxValue)
                    sahip = new BitArray((int)ks);
                byte[] k = u.k.Oku(Yer(kok), (int)kb);
                for (int i = 0; i + 32 <= k.Length && k[i] != 0; i += 32)
                {
                    if (k[i] != 0x81 && k[i] != 0x82)
                        continue;
                    long bk = BitConverter.ToUInt32(k, i + 20),
                        bb = BitConverter.ToInt64(k, i + 24);
                    if (!Gecerli(bk) || bb <= 0)
                        continue; // birimin kendi tabloları
                    Sahiplen(bk, Math.Min(bb, u.k.Boy), true);
                    if (k[i] == 0x81 && bit == null)
                        bit = u.k.Oku(Yer(bk), (int)Math.Min(bb, (ks + 7) / 8));
                }
                u.dolu = Dolu;
                Klasor(kok, 0, false, "", false, 0);
                if (u.Dur || sahip == null)
                    return;
                gezildi = true;
                for (int i = 0; i < sonra.Count; i++)
                    sonra[i]();
                sonra.Clear();
            }

            void Klasor(long bas, long boy, bool bitisik, string yol, bool silik, int derin)
            {
                if (!Gecerli(bas) || derin > 60 || u.Dur || !u.gezilen.Add(bas))
                    return;
                u.Ilerledi("Silinmiş kayıtlar okunuyor: " + (yol == "" ? "\\" : yol), -1, u.bulunan.Count);
                long enCok = Math.Min(boy > 0 ? (boy + u.kumeBoy - 1) / u.kumeBoy : long.MaxValue, Math.Max(1, (256L << 20) / u.kumeBoy)),
                    c = bas;
                var gorulen = new HashSet<long>();
                var ms = new MemoryStream();
                while (gorulen.Count < enCok && Gecerli(c) && gorulen.Add(c))
                {
                    byte[] t = u.k.Oku(Yer(c), (int)u.kumeBoy);
                    ms.Write(t, 0, t.Length);
                    long n = bitisik ? c + 1 : Sonraki(c);
                    if (!silik && sahip != null)
                        sahip[(int)(c - 2)] = true;
                    c = silik && !bitisik && !Gecerli(n) && n < 0xFFFFFFF8 ? c + 1 : n; // silinmiş klasörün zinciri çoğu zaman yerinde durur; koptuysa bitişiği denenir
                }
                byte[] b = ms.ToArray();
                for (int i = 0; i + 32 <= b.Length; i += 32)
                {
                    if (b[i] == 0)
                        break;
                    if ((b[i] & 0x7F) != 0x05)
                        continue;
                    bool sil = (b[i] & 0x80) == 0;
                    int n = b[i + 1];
                    if (n < 2 || n > 18 || i + 32 * (n + 1) > b.Length || (b[i + 32] & 0x7F) != 0x40)
                        continue;
                    int a = BitConverter.ToUInt16(b, i + 4),
                        nl = b[i + 35];
                    bool nc = (b[i + 33] & 2) != 0;
                    long ilk = BitConverter.ToUInt32(b, i + 52),
                        bo = BitConverter.ToInt64(b, i + 56),
                        yazili = BitConverter.ToInt64(b, i + 40);
                    uint dt = BitConverter.ToUInt32(b, i + 12);
                    var ad = new StringBuilder();
                    for (int j = 2; j <= n && (b[i + 32 * j] & 0x7F) == 0x41; j++)
                        ad.Append(Encoding.Unicode.GetString(b, i + 32 * j + 2, 30));
                    string isim = Temiz(ad.ToString().Substring(0, Math.Min(nl, ad.Length)));
                    bool s = sil || silik;
                    i += 32 * n;
                    if ((a & 0x10) != 0)
                    {
                        string alt = Dosya.Birlestir(yol, isim).TrimStart('\\');
                        if (!s || Gecerli(ilk) && !Dolu(ilk - 2))
                            Klasor(ilk, bo, nc, alt, s, derin + 1);
                        else if (!gezildi && Gecerli(ilk))
                            sonra.Add(
                                delegate
                                {
                                    if (!Dolu(ilk - 2))
                                        Klasor(ilk, bo, nc, alt, true, derin + 1);
                                }
                            );
                        continue;
                    }
                    if (!s && Gecerli(ilk) && !OnarimArtigi.IsMatch(isim))
                        Sahiplen(ilk, Math.Min(bo, u.k.Boy), nc);
                    if (KutuBilgi.IsMatch(isim) && bo >= 28 && bo < 66000 && Gecerli(ilk))
                    {
                        string asil = KutuAsilYol(u.k.Oku(Yer(ilk), (int)bo));
                        if (asil != null)
                            u.kutu[yol + "|" + isim.Substring(2)] = asil;
                        continue;
                    }
                    if (bo <= 0 || bo > u.k.Boy || !s && !u.SaglamlarDa || !u.Istenir(isim, s) || !Gecerli(ilk))
                        continue;
                    DateTime? tr = null;
                    try
                    {
                        tr = new DateTime(
                            1980 + (int)(dt >> 25),
                            (int)(dt >> 21 & 15),
                            (int)(dt >> 16 & 31),
                            (int)(dt >> 11 & 31),
                            (int)(dt >> 5 & 63),
                            0
                        );
                    }
                    catch (ArgumentException) { }
                    var z = new Kayip
                    {
                        Ad = isim,
                        Klasor = yol,
                        Boyut = bo,
                        Tarih = tr,
                        Silinmis = s,
                        Kaynak = Kayittan,
                    };
                    Yerlestir(z, ilk, nc, yazili);
                    u.bulunan.Add(z);
                    u.Kopuk();
                    if (u.Dur)
                        return;
                    if (s && !gezildi && z.Durum > Durum.Denetlenemedi && Dolu(ilk - 2))
                        sonra.Add(
                            delegate
                            {
                                if (Dolu(ilk - 2))
                                    return;
                                z.Parcalar = new List<Parca>();
                                z.Durum = Durum.Bozuk;
                                z.Not = null;
                                Yerlestir(z, ilk, nc, yazili);
                            }
                        );
                }
            }

            /// Bitişik işaretli dosyada yer bellidir. Değilse zincir esastır; silinmiş dosyada zincir çoğu zaman yerinde durur.
            void Yerlestir(Kayip z, long ilk, bool nc, long yazili)
            {
                long adet = (z.Boyut + u.kumeBoy - 1) / u.kumeBoy;
                var bitisik = new List<Parca> { new Parca(Yer(ilk), adet * u.kumeBoy) };
                List<Parca> zincir = null;
                if (!nc)
                {
                    var p = new List<Parca>();
                    long d = ilk;
                    while (p.Count < adet && Gecerli(d))
                    {
                        p.Add(new Parca(Yer(d), u.kumeBoy));
                        d = Sonraki(d);
                    }
                    if (p.Count == adet)
                        zincir = Bitistir(p);
                }
                foreach (var p in new[] { zincir, bitisik })
                {
                    if (p == null)
                        continue;
                    var eski = z.Parcalar;
                    Durum ed = z.Durum;
                    bool eu = z.UzerineYazilmis,
                        eb = z.BasiDolu,
                        eo = z.Ozetli;
                    string en = z.Not;
                    z.Parcalar = Kirp(p, z.Boyut, yazili);
                    z.UzerineYazilmis = z.BasiDolu = false;
                    z.Not = null;
                    if (z.Silinmis)
                    {
                        z.BasiDolu = Dolu(ilk - 2);
                        foreach (var x in p)
                            for (long q = (x.Ofs - u.veriOfs) / u.kumeBoy, e = q + x.Boy / u.kumeBoy; q < e && !z.UzerineYazilmis; q++)
                                z.UzerineYazilmis = Dolu(q);
                    }
                    u.Bak(z);
                    if (eski.Count > 0 && z.Durum >= ed)
                    {
                        z.Parcalar = eski;
                        z.Durum = ed;
                        z.UzerineYazilmis = eu;
                        z.BasiDolu = eb;
                        z.Ozetli = eo;
                        z.Not = en;
                    }
                    if (z.Durum <= Durum.Denetlenemedi)
                        return;
                }
            }
        }

        // ============================================================ NTFS
        class Ntfs
        {
            class Kl
            {
                public long Ust;
                public string Ad;
                public int Sira;
            }

            class Akis
            {
                public byte[] Yer;
                public List<Parca> P;
                public long Boy,
                    Yazili,
                    IlkKume;
                public bool Ozel;
            }

            /// Tablodan okunan bir dosya: bulunduğu klasör ve (çok parçalıysa) ek kayıtlarla birleştirilecek yer bilgisi.
            class Aday
            {
                public Kayip Z;
                public Akis Ana;
                public long No,
                    Ust;
                public int UstSira;
            }

            readonly Kurtarici u;
            long kb;
            int rb;
            byte[] bit;

            public Ntfs(Kurtarici k)
            {
                u = k;
            }

            static bool Fil(byte[] b, int o)
            {
                return b[o] == 'F' && b[o + 1] == 'I' && b[o + 2] == 'L' && b[o + 3] == 'E';
            }

            /// Her sektörün son iki baytı kaydın başındaki listeden geri konur; tutmuyorsa kayıt yarım yazılmıştır.
            static bool Onar(byte[] b, int o, int n)
            {
                int uo = BitConverter.ToUInt16(b, o + 4),
                    un = BitConverter.ToUInt16(b, o + 6);
                if (un < 2 || uo + un * 2 > n)
                    return false;
                for (int i = 1; i < un; i++)
                {
                    int s = o + i * 512 - 2;
                    if (s + 2 > o + n)
                        break;
                    if (b[s] != b[o + uo] || b[s + 1] != b[o + uo + 1])
                        return false;
                    b[s] = b[o + uo + i * 2];
                    b[s + 1] = b[o + uo + i * 2 + 1];
                }
                return true;
            }

            List<Parca> Kosular(byte[] b, int o, int son)
            {
                var l = new List<Parca>();
                long lcn = 0;
                while (o < son && b[o] != 0)
                {
                    int n = b[o] & 15,
                        m = b[o] >> 4;
                    o++;
                    if (o + n + m > son || n == 0 || n > 8 || m > 8)
                        break;
                    long boy = 0,
                        d = 0;
                    for (int i = n - 1; i >= 0; i--)
                        boy = boy << 8 | b[o + i];
                    o += n;
                    if (m > 0)
                    {
                        d = (sbyte)b[o + m - 1];
                        for (int i = m - 2; i >= 0; i--)
                            d = d << 8 | b[o + i];
                        lcn += d;
                    }
                    o += m;
                    if (boy <= 0 || boy > u.kumeSay || lcn < 0)
                        break;
                    l.Add(new Parca(m == 0 ? -1 : lcn * kb, boy * kb));
                }
                return l;
            }

            /// Kayıttaki öznitelikleri dolaşır: (tür, konum, uzunluk)
            static IEnumerable<int[]> Oznitelikler(byte[] b, int o, int n)
            {
                int a = o + BitConverter.ToUInt16(b, o + 20);
                while (a + 16 <= o + n)
                {
                    int t = BitConverter.ToInt32(b, a),
                        l = BitConverter.ToInt32(b, a + 4);
                    if (t == -1 || l < 16 || a + l > o + n)
                        yield break;
                    yield return new[] { t, a, l };
                    a += l;
                }
            }

            /// Adsız veri akışı; yerleşikse bayt dizisi, değilse parça listesi.
            Akis Veri(byte[] b, int o, int n)
            {
                foreach (var x in Oznitelikler(b, o, n))
                {
                    int a = x[1],
                        l = x[2];
                    if (x[0] != 0x80 || b[a + 9] != 0)
                        continue;
                    var v = new Akis { Ozel = (BitConverter.ToUInt16(b, a + 12) & 0x4001) != 0 };
                    if (b[a + 8] == 0)
                    {
                        int vb = BitConverter.ToInt32(b, a + 16),
                            vo = BitConverter.ToUInt16(b, a + 20);
                        if (vb < 0 || vo + vb > l)
                            return null;
                        v.Yer = new byte[vb];
                        Buffer.BlockCopy(b, a + vo, v.Yer, 0, vb);
                        v.Boy = vb;
                        return v;
                    }
                    if (l < 64)
                        return null;
                    v.IlkKume = BitConverter.ToInt64(b, a + 16);
                    v.Boy = BitConverter.ToInt64(b, a + 48);
                    v.Yazili = BitConverter.ToInt64(b, a + 56);
                    v.P = Kosular(b, a + BitConverter.ToUInt16(b, a + 32), a + l);
                    return v;
                }
                return null;
            }

            bool Dolu(long c)
            {
                return bit != null && c >> 3 < bit.Length && (bit[c >> 3] >> (int)(c & 7) & 1) != 0;
            }

            static void TamOku(Stream s, byte[] b, int n)
            {
                int i = 0;
                while (i < n)
                {
                    int r = s.Read(b, i, n - i);
                    if (r <= 0)
                    {
                        Array.Clear(b, i, n - i);
                        break;
                    }
                    i += r;
                }
            }

            byte[] Kayit(List<Parca> p, long boy, long no)
            {
                using (var m = new ParcaAkisi(u.k, p, boy))
                {
                    var b = new byte[rb];
                    m.Position = no * rb;
                    TamOku(m, b, rb);
                    return Fil(b, 0) && Onar(b, 0, rb) ? b : null;
                }
            }

            public void Tara(byte[] bs)
            {
                int s = BitConverter.ToUInt16(bs, 11),
                    spc = bs[13] > 128 ? 1 << Math.Min(30, 256 - bs[13]) : bs[13];
                if (s < 512 || s > 4096 || spc == 0)
                    throw new InvalidDataException("açılış sektörü geçersiz");
                kb = (long)s * spc;
                if (kb > 2 << 20)
                    throw new InvalidDataException("açılış sektörü geçersiz");
                long ks = BitConverter.ToInt64(bs, 40) * s / kb;
                rb = (sbyte)bs[64] < 0 ? 1 << Math.Min(30, -(sbyte)bs[64]) : (int)(bs[64] * kb);
                if (rb < 512 || rb > 65536 || ks <= 0)
                    throw new InvalidDataException("açılış sektörü geçersiz");
                u.kumeBoy = kb;
                u.veriOfs = 0;
                u.kumeSay = Math.Min(ks, u.k.Boy / kb + 1);
                byte[] ilk = null;
                foreach (int yer in new[] { 48, 56 })
                {
                    ilk = u.k.Oku(BitConverter.ToInt64(bs, yer) * kb, rb);
                    if (Fil(ilk, 0) && Onar(ilk, 0, rb))
                        break;
                    ilk = null;
                }
                var ana = ilk == null ? null : Veri(ilk, 0, rb);
                if (ana == null || ana.P == null || ana.P.Count == 0)
                    throw new InvalidDataException("ana dosya tablosu okunamadı");
                TabloyuTamamla(ilk, ana);
                long boy = Math.Min(ana.Boy, ana.P.Sum(x => x.Boy));
                byte[] bk = Kayit(ana.P, boy, 6);
                var ba = bk == null ? null : Veri(bk, 0, rb);
                if (ba != null && ba.P != null && ba.Boy > 0 && ba.Boy < 1 << 30)
                {
                    bit = new byte[ba.Boy];
                    using (var a = new ParcaAkisi(u.k, ba.P, ba.Boy))
                        TamOku(a, bit, bit.Length);
                }
                u.dolu = Dolu;
                KayitlariTara(ana.P, boy);
            }

            /// Çok parçalanmış diskte ana tablonun kendisi de parçalıdır ve kalan parçaları başka kayıtlarda yazılıdır.
            void TabloyuTamamla(byte[] ilk, Akis ana)
            {
                foreach (var x in Oznitelikler(ilk, 0, rb).ToList())
                {
                    if (x[0] != 0x20)
                        continue;
                    int a = x[1];
                    byte[] l;
                    if (ilk[a + 8] == 0)
                    {
                        l = new byte[BitConverter.ToInt32(ilk, a + 16)];
                        Buffer.BlockCopy(ilk, a + BitConverter.ToUInt16(ilk, a + 20), l, 0, l.Length);
                    }
                    else
                    {
                        long n = BitConverter.ToInt64(ilk, a + 48);
                        if (n <= 0 || n > 16 << 20)
                            return;
                        l = new byte[n];
                        using (var m = new ParcaAkisi(u.k, Kosular(ilk, a + BitConverter.ToUInt16(ilk, a + 32), a + x[2]), n))
                            TamOku(m, l, l.Length);
                    }
                    var ek = new SortedDictionary<long, long>();
                    for (int i = 0; i + 26 <= l.Length; )
                    {
                        int t = BitConverter.ToInt32(l, i),
                            n = BitConverter.ToUInt16(l, i + 4);
                        if (n < 26)
                            break;
                        if (t == 0x80 && l[i + 6] == 0)
                        {
                            long v = BitConverter.ToInt64(l, i + 8),
                                no = BitConverter.ToInt64(l, i + 16) & 0xFFFFFFFFFFFF;
                            if (v > 0)
                                ek[v] = no;
                        }
                        i += n;
                    }
                    foreach (var y in ek)
                    {
                        long var_ = ana.P.Sum(q => q.Boy);
                        if (y.Key * kb != var_ || (y.Value + 1) * rb > var_)
                            break;
                        byte[] b = Kayit(ana.P, var_, y.Value);
                        var v = b == null ? null : Veri(b, 0, rb);
                        if (v == null || v.P == null || v.IlkKume != y.Key)
                            break;
                        ana.P.AddRange(v.P);
                    }
                    return;
                }
            }

            void KayitlariTara(List<Parca> tabloP, long boy)
            {
                // Çok parçalanmış büyük dosyanın yer bilgisi tek kayda sığmaz; kalanı, asıl kaydın numarasını taşıyan ek kayıtlardadır.
                var ek = new Dictionary<long, List<Akis>>();
                var kl = new Dictionary<long, Kl>();
                var ad = new List<Aday>();
                var kutuHam = new List<KeyValuePair<Aday, string>>();
                long say = boy / rb;
                const int blok = 1024;
                var b = new byte[blok * rb];
                using (var mft = new ParcaAkisi(u.k, tabloP, boy))
                    for (long no = 0; no < say && !u.Dur; no += blok)
                    {
                        int al = (int)Math.Min(blok, say - no);
                        TamOku(mft, b, al * rb);
                        if (no % 16384 == 0)
                            u.Ilerledi("Silinmiş kayıtlar okunuyor", (double)no / say, ad.Count);
                        for (int i = 0; i < al; i++)
                        {
                            int o = i * rb;
                            if (!Fil(b, o) || !Onar(b, o, rb))
                                continue;
                            long asil = BitConverter.ToInt64(b, o + 32) & 0xFFFFFFFFFFFF;
                            if (asil != 0)
                            {
                                var q = Veri(b, o, rb);
                                if (q != null && q.P != null)
                                {
                                    List<Akis> l;
                                    if (!ek.TryGetValue(asil, out l))
                                        ek[asil] = l = new List<Akis>();
                                    l.Add(q);
                                }
                                continue;
                            }
                            int bayrak = BitConverter.ToUInt16(b, o + 22),
                                sira = BitConverter.ToUInt16(b, o + 16);
                            long ust;
                            int us;
                            DateTime? t;
                            string isim = AdOku(b, o, out ust, out us, out t);
                            if (isim == null)
                                continue;
                            if ((bayrak & 2) != 0)
                            {
                                kl[no + i] = new Kl
                                {
                                    Ust = ust,
                                    Ad = isim,
                                    Sira = sira,
                                };
                                continue;
                            }
                            bool sil = (bayrak & 1) == 0;
                            if (KutuBilgi.IsMatch(isim))
                            {
                                var q = Veri(b, o, rb);
                                string y = q == null ? null : KutuAsilYol(q.Yer);
                                if (y != null)
                                    kutuHam.Add(
                                        new KeyValuePair<Aday, string>(new Aday { Ust = ust, UstSira = us }, isim.Substring(2) + "|" + y)
                                    );
                                continue;
                            }
                            if (!sil && (!u.SaglamlarDa || no + i < 24) || !u.Istenir(isim, sil))
                                continue;
                            var v = Veri(b, o, rb);
                            if (v == null && Oznitelikler(b, o, rb).Any(x => x[0] == 0x20))
                                v = new Akis { IlkKume = -1, Boy = 1 }; // verinin tamamı ek kayıtlarda
                            if (v == null || v.Boy <= 0 || v.IlkKume > 0)
                                continue;
                            if (v.Ozel)
                            {
                                u.r.SikisikAtlanan++;
                                continue;
                            }
                            ad.Add(
                                new Aday
                                {
                                    Z = new Kayip
                                    {
                                        Ad = Temiz(isim),
                                        Boyut = v.Boy,
                                        Yerlesik = v.Yer,
                                        Tarih = t,
                                        Silinmis = sil,
                                        Kaynak = Kayittan,
                                    },
                                    Ana = v,
                                    No = no + i,
                                    Ust = ust,
                                    UstSira = us,
                                }
                            );
                        }
                    }
                foreach (var q in kutuHam)
                {
                    int c = q.Value.IndexOf('|');
                    u.kutu[Yol(kl, q.Key.Ust, q.Key.UstSira) + "|" + q.Value.Substring(0, c)] = q.Value.Substring(c + 1);
                }
                u.okumaBitti = true; // tablo okundu; bundan sonrası görülenlerin denetimi
                for (int i = 0; i < ad.Count && !u.Dur; i++)
                {
                    var z = ad[i].Z;
                    bool yerBelli = Birlestir(z, ad[i], ek);
                    z.Klasor = Yol(kl, ad[i].Ust, ad[i].UstSira);
                    u.KutudanAdla(z);
                    if (!u.HerTur && Onemsiz(z.Klasor))
                    {
                        u.r.TurAtlanan++;
                        continue;
                    }
                    if (i % 100 == 0)
                    {
                        u.Ilerledi("Silinen dosyalar denetleniyor", (double)i / ad.Count, u.bulunan.Count);
                        u.Kopuk();
                    }
                    u.bulunan.Add(z);
                    if (!yerBelli)
                        continue;
                    if (z.Silinmis && z.Parcalar.Count > 0)
                    {
                        z.BasiDolu = z.Parcalar[0].Ofs >= 0 && Dolu(z.Parcalar[0].Ofs / kb);
                        foreach (var x in z.Parcalar)
                            if (x.Ofs >= 0)
                                for (long c = x.Ofs / kb, e = (x.Ofs + x.Boy + kb - 1) / kb; c < e && !z.UzerineYazilmis; c++)
                                    z.UzerineYazilmis = Dolu(c);
                    }
                    u.Bak(z);
                }
            }

            /// Asıl kayıttaki ve ek kayıtlardaki parçaları sırasıyla birleştirir; yeri hiç bilinmiyorsa false.
            bool Birlestir(Kayip z, Aday d, Dictionary<long, List<Akis>> ek)
            {
                List<Akis> l;
                if (d.Ana.Yer != null)
                    return true;
                if (!ek.TryGetValue(d.No, out l))
                    l = new List<Akis>();
                if (d.Ana.IlkKume == 0)
                    l.Add(d.Ana);
                long var_ = 0,
                    yazili = 0;
                var p = new List<Parca>();
                z.Boyut = 0;
                foreach (var q in l.OrderBy(x => x.IlkKume))
                {
                    if (q.IlkKume * kb != var_)
                        break;
                    if (q.IlkKume == 0)
                    {
                        z.Boyut = q.Boy;
                        yazili = q.Yazili;
                    }
                    p.AddRange(q.P);
                    var_ = p.Sum(x => x.Boy);
                }
                z.Parcalar = Kirp(p, z.Boyut, yazili);
                return z.Boyut > 0;
            }

            static readonly string[] OnemsizYer =
            {
                "Windows\\",
                "Program Files",
                "ProgramData\\",
                "Windows.old\\Windows\\",
                "$Extend",
                "$WinREAgent",
                "$Windows.~",
                "$SysReset",
                "$GetCurrent",
            };

            static bool Onemsiz(string y)
            {
                return OnemsizYer.Any(x => y.StartsWith(x, StringComparison.OrdinalIgnoreCase))
                    || y.IndexOf("\\AppData\\", StringComparison.OrdinalIgnoreCase) >= 0
                    || y.IndexOf("node_modules", StringComparison.OrdinalIgnoreCase) >= 0;
            }

            string AdOku(byte[] b, int o, out long ust, out int us, out DateTime? t)
            {
                ust = 0;
                us = 0;
                t = null;
                string iyi = null;
                foreach (var x in Oznitelikler(b, o, rb))
                {
                    int a = x[1];
                    if (x[0] != 0x30 || b[a + 8] != 0)
                        continue;
                    int v = a + BitConverter.ToUInt16(b, a + 20);
                    if (v + 66 > o + rb)
                        continue;
                    int nl = b[v + 64],
                        ns = b[v + 65];
                    if (v + 66 + nl * 2 > o + rb || iyi != null && ns == 2)
                        continue;
                    iyi = Encoding.Unicode.GetString(b, v + 66, nl * 2);
                    ust = BitConverter.ToInt64(b, v) & 0xFFFFFFFFFFFF;
                    us = BitConverter.ToUInt16(b, v + 6);
                    try
                    {
                        t = DateTime.FromFileTime(BitConverter.ToInt64(b, v + 16));
                    }
                    catch (ArgumentException) { }
                }
                return iyi;
            }

            static string Yol(Dictionary<long, Kl> kl, long no, int sira)
            {
                var p = new List<string>();
                for (int i = 0; i < 64 && no != 5; i++)
                {
                    Kl x;
                    if (!kl.TryGetValue(no, out x) || i == 0 && x.Sira != sira && x.Sira != sira + 1)
                    {
                        p.Add("Klasörü Bilinmeyenler");
                        break;
                    }
                    p.Add(Temiz(x.Ad));
                    no = x.Ust;
                }
                p.Reverse();
                return string.Join("\\", p);
            }
        }

        static readonly HashSet<string> AygitAdi = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON",
            "PRN",
            "AUX",
            "NUL",
            "COM1",
            "COM2",
            "COM3",
            "COM4",
            "COM5",
            "COM6",
            "COM7",
            "COM8",
            "COM9",
            "LPT1",
            "LPT2",
            "LPT3",
            "LPT4",
            "LPT5",
            "LPT6",
            "LPT7",
            "LPT8",
            "LPT9",
        };

        static string Temiz(string ad)
        {
            var s = new StringBuilder();
            foreach (char c in ad)
                s.Append(c < 32 || "\\/:*?\"<>|".IndexOf(c) >= 0 || c == '\uFFFF' ? '_' : c);
            string t = s.ToString().TrimEnd(' ', '.');
            return t.Length == 0 ? "Adsız"
                : AygitAdi.Contains(Dosya.Govde(t)) ? "_" + t
                : t;
        }

        // ============================================================ hüküm
        /// Aday kümenin başı bu uzantıya uyuyor mu? Yanlış adayı içeriğini baştan sona okumadan elemek için.
        static bool BasUyar(string uz, byte[] b)
        {
            if (b.All(x => x == 0) || b.All(x => x == 0xFF))
                return false;
            Func<string, bool> es = m =>
            {
                for (int i = 0; i < m.Length; i++)
                    if (b[i] != (byte)m[i])
                        return false;
                return true;
            };
            bool ole = b[0] == 0xD0 && b[1] == 0xCF && b[2] == 0x11;
            switch (uz)
            {
                case ".docx":
                case ".xlsx":
                case ".pptx":
                case ".docm":
                case ".xlsm":
                case ".pptm":
                case ".dotx":
                case ".ppsx":
                    return es("PK") || ole;
                case ".zip":
                case ".odt":
                case ".ods":
                case ".odp":
                case ".udf":
                case ".epub":
                    return es("PK");
                case ".doc":
                case ".xls":
                case ".ppt":
                case ".pps":
                case ".msg":
                case ".pub":
                    return ole || es("PK") || b[0] == 0xEF || b[0] == 0xFF || b[0] >= 32 && b[0] < 127;
                case ".pdf":
                    return b[0] == '%' || Encoding.ASCII.GetString(b).IndexOf("%PDF", StringComparison.Ordinal) >= 0;
                case ".jpg":
                case ".jpeg":
                case ".jfif":
                case ".png":
                case ".gif":
                case ".bmp":
                case ".webp":
                    return b[0] == 0xFF && b[1] == 0xD8 || es("\x89PNG") || es("GIF8") || es("BM") || es("RIFF");
                case ".mp4":
                case ".mov":
                case ".m4v":
                case ".m4a":
                case ".3gp":
                case ".heic":
                    string t = Encoding.ASCII.GetString(b, 4, 4);
                    return "ftyp moov mdat free skip wide pnot".IndexOf(t, StringComparison.Ordinal) >= 0 && t.IndexOf(' ') < 0;
                case ".rar":
                    return es("Rar!");
                case ".7z":
                    return es("7z\xBC\xAF");
                case ".avi":
                case ".wav":
                    return es("RIFF");
                case ".mp3":
                    return es("ID3") || b[0] == 0xFF && (b[1] & 0xE0) == 0xE0;
                case ".psd":
                    return es("8BPS");
                case ".dwg":
                    return es("AC10");
                case ".rtf":
                    return es("{\\rt");
                case ".tif":
                case ".tiff":
                case ".cr2":
                case ".nef":
                case ".arw":
                case ".dng":
                    return es("II*") || es("MM\0*") || es("II\x55");
                case ".mkv":
                    return b[0] == 0x1A && b[1] == 0x45 && b[2] == 0xDF;
                case ".flac":
                    return es("fLaC");
                case ".ogg":
                    return es("OggS");
                case ".wmv":
                    return b[0] == 0x30 && b[1] == 0x26 && b[2] == 0xB2;
                case ".accdb":
                case ".mdb":
                    return b[2] == 1 && b[4] == 'S';
                default:
                    return true;
            }
        }

        void Bak(Kayip z)
        {
            z.Ozetli = false;
            z.Dogal = 0;
            if (z.Yerlesik == null && z.Parcalar.Sum(x => x.Boy) < z.Boyut)
            {
                z.Durum = z.Silinmis ? Durum.Bozuk : Durum.Kismi;
                return;
            }
            long once = k.Ariza;
            Hukum h;
            using (var s = z.Ac(k))
                h = Denet.Bak(s, z.Uz);
            z.Durum = h.D;
            z.Dogal = h.Dogal;
            bool ariza = k.Ariza > once;
            z.Ozetli = h.D == Durum.Saglam && h.Ozetli && !ariza;
            if (h.BaskaTur)
                z.Not = "içeriği uzantısına uymuyor; başka bir dosyaya ait olabilir";
            if (ariza && z.Durum < Durum.Kismi)
            {
                z.Durum = Durum.Kismi;
                z.Not = "belleğin bu dosyaya düşen bölümünde donanım arızası var";
            }
            if (!z.Silinmis)
                return;
            // Yerinin bir bölümünü başka dosya kullanıyorsa yapısı düzgün görünse de içeriği karışmıştır; yalnız tamamı sağlama toplamından geçen dosyaya güvenilir.
            if (z.BasiDolu)
                z.Durum = Durum.Bozuk;
            else if (z.UzerineYazilmis && !z.Ozetli && z.Durum < Durum.Kismi)
            {
                z.Durum = Durum.Kismi;
                z.Not = KarisikNot;
            }
        }

        /// SSD diskler silinen veriyi kendisi sıfırlar; o zaman hiçbir dosya geri gelmez ve nedeni söylenmelidir.
        void SsdMi()
        {
            var l = bulunan.Where(z => z.Silinmis && z.Parcalar.Count > 0 && z.Parcalar[0].Ofs >= 0 && z.Boyut > 4096).Take(400).ToList();
            if (l.Count < 10)
                return;
            r.SsdSilmis = l.Count(z => k.Oku(z.Parcalar[0].Ofs, 512).All(x => x == 0)) > l.Count * 0.6;
            if (r.SsdSilmis)
                r.Notlar.Add(
                    "Silinen dosyaların yeri sıfırlanmış. SSD diskler silinen veriyi kısa sürede kendisi temizler; bu dosyalar yazılımla geri getirilemez."
                );
        }

        /// Silinen dosyanın yerine yazılan dosya da sonradan silinmiş olabilir. O zaman yer boş görünür ama ilk dosyanın içeriği ezilmiştir.
        /// Aynı yeri paylaşan silinmiş dosyalar karşılaştırılır: tamamı sağlama toplamından geçen yerin sahibidir; boyu da tutan, tutmayana üstün sayılır; kalanına sağlam denmez.
        void Cakisanlar()
        {
            // Yeri ve boyu birebir aynı olan kayıtlar aynı dosyanın eski ve yeni adıdır, çakışma değildir.
            var grup = bulunan
                .Where(z => z.Silinmis && z.Yerlesik == null && z.Parcalar.Any(p => p.Ofs >= 0))
                .GroupBy(z => z.Boyut + "|" + string.Join(",", z.Parcalar.Take(8).Select(p => p.Ofs + "+" + p.Boy)))
                .Select(g => g.ToList())
                .ToList();
            if (grup.Count < 2)
                return;
            var nokta = grup.SelectMany(g => g[0].Parcalar)
                .Where(p => p.Ofs >= 0)
                .SelectMany(p => new[] { p.Ofs, p.Ofs + p.Boy })
                .Distinct()
                .OrderBy(x => x)
                .ToArray();
            int n = nokta.Length;
            int[] hepsi = new int[n + 1],
                ozet = new int[n + 1],
                tam = new int[n + 1];
            long pay = Math.Max(kumeBoy, 4096);
            foreach (var g in grup)
            foreach (var p in g[0].Parcalar)
            {
                if (p.Ofs < 0)
                    continue;
                int a = Array.BinarySearch(nokta, p.Ofs),
                    b = Array.BinarySearch(nokta, p.Ofs + p.Boy);
                hepsi[a]++;
                hepsi[b]--;
                if (g[0].Ozetli)
                {
                    ozet[a]++;
                    ozet[b]--;
                }
                else if (g[0].BoyuTutuyor(pay))
                {
                    tam[a]++;
                    tam[b]--;
                }
            }
            int[] ikili = new int[n + 1],
                sahipli = new int[n + 1];
            int h = 0,
                o = 0,
                t = 0; // her aralığa kadar: paylaşılan ve başka sahibi olan aralık sayısı
            for (int i = 0; i < n; i++)
            {
                h += hepsi[i];
                o += ozet[i];
                t += tam[i];
                ikili[i + 1] = ikili[i] + (h >= 2 ? 1 : 0);
                sahipli[i + 1] = sahipli[i] + (o >= 1 || t >= 2 ? 1 : 0);
            }
            foreach (var g in grup)
            {
                if (g[0].Ozetli)
                    continue;
                var say = g[0].BoyuTutuyor(pay) ? sahipli : ikili;
                bool cakisan = false;
                foreach (var p in g[0].Parcalar)
                    if (p.Ofs >= 0)
                    {
                        int a = Array.BinarySearch(nokta, p.Ofs),
                            b = Array.BinarySearch(nokta, p.Ofs + p.Boy);
                        if (say[b] - say[a] > 0)
                        {
                            cakisan = true;
                            break;
                        }
                    }
                if (cakisan)
                    foreach (var z in g)
                        if (z.Durum < Durum.Kismi)
                        {
                            z.Durum = Durum.Kismi;
                            z.Not = KarisikNot;
                        }
            }
        }

        // ============================================================ içerik imzasıyla arama
        /// Diski bir kez baştan sona gezip dosya başlangıçlarını ve sahipsiz klasörleri toplar.
        /// Bellek başka bir düzenle yeniden biçimlenmiş olabilir; eski dosyalar bugünkü kümelerin ortasında ya da dosya alanından önce başlayabilir. Bu yüzden bütün birim küçük adımlarla gezilir.
        List<long> IzAra()
        {
            const int blok = 4 << 20;
            var aday = new List<long>();
            int adim = (int)(kumeBoy > 0 ? Math.Min(kumeBoy, 4096) : 512),
                kayma = (int)(veriOfs % adim),
                ince = kayma == 0 ? adim : 512,
                kotu = 0;
            for (long o = 0; o < k.Boy && !Iptal.IsCancellationRequested; o += blok)
            {
                if (dolu != null && !hasarli && HepsiDolu(o, blok))
                    continue;
                Ilerledi(
                    hasarli ? "Bütün bellekte dosya izi aranıyor" : "Boş alanda dosya izi aranıyor",
                    (double)o / k.Boy,
                    bulunan.Count + aday.Count
                );
                long once = k.Ariza;
                byte[] b = k.Oku(o, (int)Math.Min(blok, k.Boy - o), true);
                Kopuk();
                // Arızalı bölgede giderek büyüyen adımlarla ilerlenir; ölmekte olan bellek saatlerce aynı yerde zorlanmaz.
                if (k.Ariza > once && b.All(x => x == 0))
                {
                    o += (long)blok * Math.Min(15, (1 << Math.Min(4, ++kotu)) - 1);
                    continue;
                }
                kotu = 0;
                for (int i = 0; i + 64 <= b.Length; i += ince)
                {
                    long y = o + i;
                    if (ince != adim && y % adim != 0 && (y - veriOfs) % adim != 0)
                        continue;
                    byte c = b[i],
                        d = b[i + 1];
                    if (fat != null && c == '.' && d == ' ')
                    {
                        if (y >= veriOfs && (y - veriOfs) % kumeBoy == 0)
                            fat.Yetim((y - veriOfs) / kumeBoy + 2, b, i);
                        continue;
                    }
                    if (
                        (
                            c == 0xFF && d == 0xD8 && b[i + 2] == 0xFF
                            || c == 0x89 && d == 'P' && b[i + 2] == 'N'
                            || c == 0xD0 && d == 0xCF && b[i + 2] == 0x11
                            || c == '%' && d == 'P' && b[i + 2] == 'D'
                            || c == 'P' && d == 'K' && b[i + 2] == 3 && b[i + 3] == 4
                            || b[i + 4] == 'f' && b[i + 5] == 't' && b[i + 6] == 'y' && b[i + 7] == 'p'
                        ) && (hasarli || !YerDolu(y))
                    )
                        aday.Add(y);
                }
            }
            return aday;
        }

        bool YerDolu(long y)
        {
            if (dolu == null || y < veriOfs)
                return false;
            long c = (y - veriOfs) / kumeBoy;
            return c < kumeSay && dolu(c);
        }

        bool HepsiDolu(long o, long n)
        {
            if (o < veriOfs)
                return false;
            for (long c = (o - veriOfs) / kumeBoy; c < kumeSay && veriOfs + c * kumeBoy < o + n; c++)
                if (!dolu(c))
                    return false;
            return (o + n - veriOfs) / kumeBoy < kumeSay;
        }

        /// Sıralı, birbirine değenleri birleştirilmiş yer aralıkları.
        class Alanlar
        {
            readonly List<long> bas = new List<long>(),
                son = new List<long>();

            public Alanlar(IEnumerable<Parca> p)
            {
                foreach (var x in p.Where(x => x.Ofs >= 0).OrderBy(x => x.Ofs))
                {
                    int n = son.Count - 1;
                    if (n >= 0 && x.Ofs <= son[n])
                        son[n] = Math.Max(son[n], x.Ofs + x.Boy);
                    else
                    {
                        bas.Add(x.Ofs);
                        son.Add(x.Ofs + x.Boy);
                    }
                }
            }

            /// [a, b) aralığı bu alanlardan birine değiyor mu?
            public bool Deger(long a, long b)
            {
                int i = bas.BinarySearch(a);
                if (i < 0)
                    i = ~i - 1;
                return i >= 0 && son[i] > a || i + 1 < bas.Count && bas[i + 1] < b;
            }
        }

        /// Klasör kaydı kalmamış dosyalar: başlangıçları bilinir, sonları biçimlerinden çıkarılır.
        void AdsizlariAl(List<long> aday)
        {
            // Sağlam bir dosyanın içinde kalan iz (belgeye gömülü fotoğraf gibi) ayrı dosya değildir. Denetlenemeyen silinmiş dosyanın yeri ise sonradan başkasına verilmiş olabilir; orada küme başında duran iz de denenir.
            var saglam = new Alanlar(
                bulunan.Where(z => z.Durum == Durum.Saglam || z.Durum == Durum.Denetlenemedi && !z.Silinmis).SelectMany(z => z.Parcalar)
            );
            var belirsiz = new Alanlar(bulunan.Where(z => z.Durum == Durum.Denetlenemedi && z.Silinmis).SelectMany(z => z.Parcalar));
            // Aynı yerden başlayan silinmiş kayıtlar: ya bu dosyanın kendi adıdır ya da yeri sonradan bu dosyaya verilmiş eski bir ad.
            var ayniBas = bulunan.Where(z => z.Durum <= Durum.Kismi && z.Parcalar.Count > 0).ToLookup(z => z.Parcalar[0].Ofs);
            long atla = 0;
            int no = 0,
                sira = 0;
            foreach (long y in aday)
            {
                if (Dur)
                    break;
                if (++sira % 20 == 0)
                    Ilerledi("Adı kaybolan dosyalar açılıp denetleniyor", (double)sira / aday.Count, bulunan.Count);
                if (y < atla || saglam.Deger(y, y + 1) || belirsiz.Deger(y, y + 1) && kumeBoy > 0 && (y - veriOfs) % kumeBoy != 0)
                    continue;
                // Kökü ezilmiş bellekte ve sahipsiz yerde dosyanın kendi zinciri duruyorsa o izlenir. Boş yerde ise art arda durduğu varsayılır; arada başka dosyanın yeri varsa sağlam denmez.
                var zincir = fat == null ? null : fat.DoluZincir(y);
                var z = zincir == null ? null : Oy(y, zincir, no + 1);
                bool ardisik = z == null;
                if (ardisik)
                    z = Oy(y, new List<Parca> { new Parca(y, k.Boy - y) }, no + 1);
                if (z == null)
                    continue;
                var es = ayniBas[y].FirstOrDefault(q => q.Boyut == z.Boyut);
                if (es != null)
                {
                    if (z.Ozetli && es.Durum != Durum.Saglam)
                    {
                        es.Parcalar = z.Parcalar;
                        es.Durum = Durum.Saglam;
                        es.Ozetli = true;
                        es.Not = null;
                    }
                    continue;
                } // adıyla zaten alındı
                if (ardisik)
                {
                    bool karisik =
                        saglam.Deger(y, y + z.Boyut)
                        || belirsiz.Deger(y, y + z.Boyut)
                        || zincir != null
                        || ayniBas[y].Any(q => q.Not == KarisikNot);
                    for (long q = y; q < y + z.Boyut && !karisik; q += Math.Max(512, kumeBoy))
                        karisik = YerDolu(q);
                    if (!karisik)
                        karisik = YerDolu(y + z.Boyut - 1);
                    if (karisik && !z.Ozetli)
                    {
                        z.Durum = Durum.Kismi;
                        z.Not = KarisikNot;
                    }
                    else
                        atla = y + z.Boyut;
                }
                // Eski kayıt, bu sağlam dosyanın yalnız baş tarafını gösteriyor: yerine yenisi yazılmış, ayrıca verilecek bir içeriği yok.
                if (z.Durum == Durum.Saglam)
                    foreach (var q in ayniBas[y])
                        if (q.Durum == Durum.Kismi && q.Silinmis && q.Parcalar.Count == 1 && q.Boyut < z.Boyut)
                            q.Durum = Durum.Bozuk;
                no++;
                bulunan.Add(z);
            }
        }

        Kayip Oy(long y, List<Parca> p, int no)
        {
            string uz;
            long boy;
            byte[] b = k.Oku(y, 16);
            byte c = b[0];
            var s = new ParcaAkisi(k, p, long.MaxValue);
            try
            {
                if (c == 0xFF)
                {
                    uz = ".jpg";
                    boy = Denet.JpegBoyu(s);
                }
                else if (c == 0x89)
                {
                    uz = ".png";
                    boy = Denet.PngBoyu(s, false);
                }
                else if (c == 0xD0)
                {
                    boy = Denet.OleBoyu(s, true);
                    uz = boy > 0 ? OleTuru(s, boy) : ".doc";
                }
                else if (c == '%')
                {
                    uz = ".pdf";
                    boy = PdfBoyu(s);
                }
                else if (c == 'P')
                {
                    boy = Denet.ZipBoyu(s, () => Dur);
                    uz = ".zip";
                    if (boy > 0)
                    {
                        var m = new byte[(int)Math.Min(65536, boy)];
                        s.Position = boy - m.Length;
                        int n = 0,
                            q;
                        while (n < m.Length && (q = s.Read(m, n, m.Length - n)) > 0)
                            n += q;
                        uz = Denet.ZipTuru(m);
                    }
                }
                else
                {
                    uz =
                        Encoding.ASCII.GetString(b, 8, 4) == "heic" ? ".heic"
                        : b[8] == 'q' ? ".mov"
                        : ".mp4";
                    boy = Denet.FilmBoyu(s);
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
            // Bilgisayar diskinde tarayıcı önbelleğinden kalma binlerce küçük simge fotoğraf sanılmasın.
            if (boy < 128 || boy > s.Length || !HerTur && boy < 65536 && (uz == ".jpg" || uz == ".png"))
                return null;
            var l = new List<Parca>();
            long kalan = boy;
            foreach (var x in p)
            {
                if (kalan <= 0)
                    break;
                long n = Math.Min(kalan, x.Boy);
                l.Add(new Parca(x.Ofs, n));
                kalan -= n;
            }
            var z = new Kayip
            {
                Ad = TurAdi(uz) + " " + no.ToString("0000", CultureInfo.InvariantCulture) + uz,
                Klasor = "Adı Kaybolanlar\\" + TurAdi(uz),
                Boyut = boy,
                Parcalar = l,
                Kaynak = Imzadan,
            };
            Bak(z);
            return z.Durum == Durum.Saglam ? z : null;
        }

        static string TurAdi(string uz)
        {
            switch (uz)
            {
                case ".jpg":
                case ".png":
                case ".heic":
                    return "Fotoğraf";
                case ".mp4":
                case ".mov":
                    return "Video";
                case ".pdf":
                    return "PDF";
                case ".docx":
                case ".doc":
                case ".odt":
                    return "Word Belgesi";
                case ".xlsx":
                case ".xls":
                case ".ods":
                    return "Excel Tablosu";
                case ".pptx":
                case ".ppt":
                    return "Sunum";
                default:
                    return "Arşiv";
            }
        }

        static string OleTuru(Stream s, long boy)
        {
            s.Position = 0;
            var b = new byte[(int)Math.Min(boy, 8 << 20)];
            int n = 0,
                q;
            while (n < b.Length && (q = s.Read(b, n, b.Length - n)) > 0)
                n += q;
            if (Imza.Ara(b, Encoding.Unicode.GetBytes("PowerPoint Document"), 0) >= 0)
                return ".ppt";
            if (Imza.Ara(b, Encoding.Unicode.GetBytes("Workbook\0"), 0) >= 0)
                return ".xls";
            return ".doc";
        }

        /// PDF'in sonu "%%EOF" ile biter ama düzenlenmiş dosyada birden çok kez geçer; sonuncusu aranır. En çok 128 MB okunur.
        long PdfBoyu(Stream s)
        {
            byte[] im = Encoding.ASCII.GetBytes("%%EOF"),
                nesne = Encoding.ASCII.GetBytes("obj"),
                dizin = Encoding.ASCII.GetBytes("xref");
            long sonuc = -1,
                kb = Math.Max(512, kumeBoy),
                dogal;
            const int B = 1 << 20;
            var b = new byte[B];
            int sifir = 0;
            for (long o = 0; o < 128L << 20 && !Dur; o += B - im.Length)
            {
                s.Position = o;
                int n = 0,
                    q;
                while (n < B && (q = s.Read(b, n, B - n)) > 0)
                    n += q;
                if (n < im.Length)
                    break;
                if (n < B)
                    Array.Clear(b, n, B - n);
                int bos = 0;
                while (bos < n && b[bos] == b[0])
                    bos++;
                if (bos == n && ++sifir >= 2)
                    break;
                if (bos != n)
                    sifir = 0;
                for (int i = Imza.Ara(b, im, 0); i >= 0; i = i + 1 < B - im.Length ? Imza.Ara(b, im, i + 1) : -1)
                {
                    long u = o + i + 5;
                    if (Denet.PdfDizinYeri(s, u, out dogal) < 0)
                        continue;
                    var e = new byte[2];
                    s.Position = u;
                    if (s.Read(e, 0, 2) == 2)
                    {
                        if (e[0] == '\r')
                        {
                            u++;
                            if (e[1] == '\n')
                                u++;
                        }
                        else if (e[0] == '\n')
                            u++;
                    } // satır sonu da dosyanındır
                    sonuc = u;
                    if (u % kb == 0)
                        return sonuc;
                    var d = new byte[(int)Math.Min(4096, kb - u % kb)];
                    s.Position = u;
                    int m = s.Read(d, 0, d.Length);
                    if (m < d.Length)
                        Array.Resize(ref d, Math.Max(m, 4));
                    if (Imza.Ara(d, nesne, 0) < 0 && Imza.Ara(d, dizin, 0) < 0)
                        return sonuc;
                }
            }
            return sonuc;
        }

        // ============================================================ yazma
        static string DurumAdi(Durum d)
        {
            switch (d)
            {
                case Durum.Saglam:
                    return "Sağlam";
                case Durum.Denetlenemedi:
                    return "Denetlenemedi";
                case Durum.Kismi:
                    return "Yarım olabilir";
                default:
                    return "Açılmıyor";
            }
        }

        FileStream liste;

        /// Liste satır satır yazılır; program yarıda kapansa da o ana kadar kaydedilenler bellidir.
        void Satir(string x)
        {
            if (liste == null)
                return;
            try
            {
                byte[] b = Encoding.UTF8.GetBytes(x + "\r\n");
                liste.Write(b, 0, b.Length);
                liste.Flush();
            }
            catch (IOException) { }
        }

        void Satir(Kayip z, string yer, string not)
        {
            Satir(
                DurumAdi(z.Durum)
                    + ";\""
                    + yer.TrimStart('\\').Replace("\"", "\"\"")
                    + "\";"
                    + z.Boyut
                    + ";"
                    + (z.Tarih == null ? "" : z.Tarih.Value.ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture))
                    + ";"
                    + z.Kaynak
                    + ";\""
                    + (not ?? "")
                    + "\""
            );
        }

        void Yazdir(string hedef)
        {
            r.Bulunan = bulunan.Count;
            if (bulunan.Count == 0)
            {
                r.Hedef = null;
                try
                {
                    Dosya.KlasorSil(hedef);
                }
                catch (IOException) { }
                Atlananlar();
                return;
            } // boş klasör bırakma
            var ozet = new HashSet<string>();
            int i = 0;
            bool fat32Hedef = false;
            try
            {
                fat32Hedef =
                    hedef[1] == ':'
                    && new DriveInfo(hedef.Substring(0, 3)).DriveFormat.StartsWith("FAT", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { }
            // Boyu hiçbir dosyanınkine uymayan dosyanın kopyası olamaz; büyük videolar bir de karşılaştırma için baştan sona okunmaz.
            var ayniBoy = new HashSet<long>(bulunan.GroupBy(x => x.Boyut).Where(g => g.Count() > 1).Select(g => g.Key));
            var sirali = bulunan
                .OrderBy(x => x.Durum)
                .ThenBy(x => x.Kaynak == Imzadan)
                .ThenByDescending(x => x.Tarih ?? DateTime.MinValue)
                .ToList();
            string gecici = Dosya.Birlestir(hedef, "~kaydediliyor.gecici");
            try
            {
                liste = Dosya.YazAc(BosAd(Dosya.Birlestir(hedef, "Kurtarma Listesi.csv")));
                liste.Write(new byte[] { 0xEF, 0xBB, 0xBF }, 0, 3);
                Satir("Durum;Dosya;Boyut (bayt);Tarih;Nereden bulundu;Not");
            }
            catch (IOException)
            {
                liste = null;
            }
            try
            {
                foreach (var z in sirali)
                {
                    if (YazmaIptal.IsCancellationRequested)
                    {
                        r.YazmaIptal = true;
                        break;
                    }
                    if (i++ % 10 == 0)
                        Ilerledi("Kurtarılanlar kaydediliyor", (double)i / sirali.Count, r.Yazilan);
                    string asilYer = (z.Klasor ?? "") + "\\" + z.Ad;
                    // Silinmemiş dosya asla sessizce atlanmaz: açılmıyor görünse de alınır, kullanıcı kendisi bakar.
                    if (z.Durum == Durum.Bozuk && (z.Silinmis || z.Parcalar.Count == 0 && z.Yerlesik == null))
                    {
                        r.Bozuk++;
                        Satir(z, asilYer, "üzerine yazılmış, alınmadı");
                        continue;
                    }
                    // Aynı klasörde aynı adla silinmiş eşdeğer kayıtlar bir kez alınır; başka adla ya da başka klasörde duran kopya ayrı dosyadır. Adı bilinmeyen ise yalnız içeriği yeniyse alınır.
                    if ((z.Silinmis || z.Kaynak == Imzadan) && ayniBoy.Contains(z.Boyut))
                    {
                        string h;
                        using (var s = z.Ac(k))
                        using (var a = Dosya.Ozetci())
                            h = Dosya.Onalti(a.ComputeHash(s));
                        bool yeniIcerik = ozet.Add(h),
                            yeniYer = ozet.Add(h + "|" + asilYer.ToUpperInvariant());
                        if (z.Kaynak == Imzadan ? !yeniIcerik : !yeniYer)
                        {
                            r.Tekrar++;
                            Satir(z, asilYer, "aynı içerikte başka bir kopya alındı");
                            continue;
                        }
                    }
                    if (fat32Hedef && z.Boyut >= 1L << 32)
                    {
                        r.Yazilamayan++;
                        Satir(z, asilYer, "hedef disk FAT32; 4 GB'tan büyük dosya tutamaz");
                        continue;
                    }
                    if (YerKalmadi(hedef, z.Boyut))
                    {
                        r.YerYok++;
                        Satir(z, asilYer, "hedef diskte yer kalmadı");
                        continue;
                    }
                    string y;
                    try
                    {
                        // Geçici adla yazılır, bitince asıl adını alır: yarıda kalan kopya sağlam dosya gibi durmaz.
                        long once = k.Ariza;
                        if (!Kopyala(z, gecici))
                        {
                            Sil(gecici);
                            r.YazmaIptal = true;
                            Satir(z, asilYer, "kayıt durduruldu");
                            break;
                        }
                        if (k.Ariza > once && z.Durum < Durum.Kismi)
                        {
                            z.Durum = Durum.Kismi;
                            z.Not = "bellek bu dosyayı okurken arıza verdi";
                        }
                        y = Yer(
                            hedef,
                            z.Durum == Durum.Bozuk ? "Açılmayabilecekler"
                                : z.Durum == Durum.Kismi ? "Yarım Kalanlar"
                                : z.Kaynak == Imzadan ? ""
                                : z.Silinmis ? "Silinmiş Dosyalar"
                                : "Duran Dosyalar",
                            z
                        );
                        Dosya.KlasorAc(Dosya.Ust(y));
                        Dosya.Tasi(gecici, y);
                        if (z.Tarih != null)
                            try
                            {
                                File.SetLastWriteTime(y, z.Tarih.Value);
                            }
                            catch (Exception) { }
                    }
                    catch (BellekKoptu)
                    {
                        Sil(gecici);
                        r.Koptu = true;
                        r.Notlar.Add("Kayıt sürerken bellek çıkarıldı. Yeniden takıp baştan başlayın; kaydedilenler yerinde duruyor.");
                        break;
                    }
                    catch (IOException e)
                    {
                        Sil(gecici);
                        int kod = e is DosyaHatasi ? ((DosyaHatasi)e).Kod : e.HResult & 0xFFFF;
                        Satir(z, asilYer, "yazılamadı: " + e.Message);
                        if ((kod == 112 || kod == 39) && YerKalmadi(hedef, 0))
                        {
                            r.YerYok += sirali.Count - i + 1;
                            break;
                        }
                        r.Yazilamayan++;
                        continue;
                    }
                    r.Yazilan++;
                    int n;
                    string u = z.Uz.Length > 0 ? z.Uz : "(uzantısız)";
                    r.Turler.TryGetValue(u, out n);
                    r.Turler[u] = n + 1;
                    r.Durumlar.TryGetValue(z.Durum, out n);
                    r.Durumlar[z.Durum] = n + 1;
                    Satir(z, y.Substring(hedef.Length), z.Not);
                }
                if (r.YazmaIptal || r.Koptu)
                    foreach (var z in sirali.Skip(i).Where(z => z.Durum != Durum.Bozuk))
                        Satir(
                            z,
                            (z.Klasor ?? "") + "\\" + z.Ad,
                            r.Koptu ? "bellek çıkarıldığı için alınamadı" : "kayıt durdurulduğu için alınmadı"
                        );
            }
            finally
            {
                if (liste != null)
                    try
                    {
                        liste.Dispose();
                    }
                    catch (IOException) { }
                Atlananlar();
            }
        }

        /// Büyük dosyada da "Durdur" hemen işler. Durdurulduysa false.
        bool Kopyala(Kayip z, string yol)
        {
            var t = new byte[1 << 20];
            int n;
            using (var s = z.Ac(k))
            using (var c = Dosya.YazAc(yol))
                while ((n = s.Read(t, 0, t.Length)) > 0)
                {
                    if (YazmaIptal.IsCancellationRequested)
                        return false;
                    c.Write(t, 0, n);
                }
            return true;
        }

        void Atlananlar()
        {
            var tr = new CultureInfo("tr-TR");
            Func<int, string> s = n => n.ToString("N0", tr);
            if (r.YerYok > 0)
                r.Notlar.Add(
                    "Hedef diskte yer kalmadığı için " + s(r.YerYok) + " dosya kaydedilemedi. Daha boş bir disk seçip yeniden deneyin."
                );
            if (r.ProgramAtlanan > 0)
                r.Notlar.Add(s(r.ProgramAtlanan) + " program ve kısayol, virüs taşıyabileceği için alınmadı.");
            if (r.GereksizAtlanan > 0)
                r.Notlar.Add(s(r.GereksizAtlanan) + " silinmiş betik, sistem ve geçici dosya alınmadı.");
            if (r.TurAtlanan > 0)
                r.Notlar.Add(
                    "Bilgisayar diskinde yalnız belge, fotoğraf, ses, video ve arşiv aranır; başka türde ya da program klasörlerinde duran "
                        + s(r.TurAtlanan)
                        + " dosya atlandı."
                );
            if (r.SikisikAtlanan > 0)
                r.Notlar.Add(s(r.SikisikAtlanan) + " dosya Windows tarafından sıkıştırılmış ya da şifrelenmiş olduğu için alınamadı.");
        }

        static string BosAd(string y)
        {
            string u = Dosya.Ust(y),
                ad = Dosya.AdAl(y),
                gv = Dosya.Govde(ad);
            for (int j = 2; Dosya.Var(y); j++)
                y = Dosya.Birlestir(u, gv + " (" + j.ToString(CultureInfo.InvariantCulture) + ")" + ad.Substring(gv.Length));
            return y;
        }

        static string Yer(string hedef, string ust, Kayip z)
        {
            string kl = Path.Combine(ust, z.Klasor ?? ""),
                y = Dosya.Birlestir(hedef, kl.Length > 0 ? kl + "\\" + z.Ad : z.Ad);
            return BosAd(y.Length > 1000 ? Dosya.Birlestir(hedef, z.Ad) : y);
        }

        static void Sil(string y)
        {
            try
            {
                if (Dosya.DosyaVar(y))
                    Dosya.Sil(y);
            }
            catch (IOException) { }
        }

        static bool YerKalmadi(string hedef, long boy)
        {
            if (hedef[1] != ':')
                return false;
            try
            {
                return new DriveInfo(hedef.Substring(0, 3)).AvailableFreeSpace < boy + (64L << 20);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace MusallatSilici
{
    enum Tur
    {
        VirusKopyasi,
        SahteKisayol,
        Autorun,
        Betik,
        Kalinti,
        RamnitExe,
        RamnitHtml,
        Surec,
        Kayit,
        Hosts,
        GizliOge,
        AdsizKlasor,
        KilikKlasor,
        Kilik,
        SaltOkunur,
        SifreliSuphesi,
    }

    enum Kesinlik
    {
        Kesin,
        Guclu,
        Supheli,
        Bilgi,
    }

    class Bulgu
    {
        public Tur Tur;
        public Kesinlik Kesinlik;
        public string Yol,
            Kanit,
            Sha256;
        public long Boyut;
        public uint Oz;
        public bool Klasor,
            Secili;
        public int SurecNo;

        /// Antivirüs dosyayı kilitlemiş: içeriği okunamaz, bu yüzden karantina yedeği de alınamaz.
        public bool Kilitli;
        public string Kovan,
            Anahtar,
            Deger;
        public object YeniDeger;
        public RegistryValueKind YeniTur;
        public bool DegerSil; // kayıt onarımı
    }

    /// Taranan bir sürücü ya da klasör ve orada görülenler.
    class Kok
    {
        public string Yol,
            Etiket,
            Acilamadi,
            Seri;

        /// Bellek: takılıp çıkarılan sürücü. Elle: kullanıcının kendi seçtiği klasör. İkisinde de gizliler her derinlikte aranır.
        public bool Bellek,
            Elle,
            SistemDiski,
            Surucu,
            Virus;

        /// Kullanıcı seçmedi; bilgisayarda virüs izi görülünce belge klasörü olarak eklendi.
        public bool Eklendi;
        public int KokOge,
            KokGizli,
            OkunamayanProgram,
            KapaliKlasor;
        public bool Tam
        {
            get { return Bellek || Elle; }
        }

        /// Kökteki ögelerin çoğu gizliyse bu kişinin tercihi değil, bir virüsün işidir (antivirüs virüsü silmiş olsa da).
        public bool TopluGizleme
        {
            get { return KokGizli >= 3 && KokGizli * 10 >= KokOge * 6; }
        }
    }

    class TaramaSonucu
    {
        public List<Bulgu> Bulgular = new List<Bulgu>();

        /// Bellekler: taranan ve açılabilen takılıp çıkarılır sürücüler.
        public List<string> Notlar = new List<string>(),
            Kokler = new List<string>(),
            Bellekler = new List<string>();
        public List<Kok> Acilamayan = new List<Kok>();

        /// Tarama sırasında hangi harfte hangi bellek vardı; temizlik aynı belleğe yapılıyor mu diye bakılır.
        public Dictionary<char, string> Birimler = new Dictionary<char, string>();

        /// Her şeye gerçekten bakılabildi mi? Bakılamadıysa ekranda "temiz" denmez.
        public bool Eksiksiz
        {
            get { return !Iptal && Acilamayan.Count == 0 && BellekteOkunamayan == 0 && BellekteKapali == 0; }
        }

        /// Okunamayan program ve açılamayan klasör. Bilgisayarda bunlar olağandır; takılan bellekte içlerinde virüs saklanıyor olabilir.
        public int BellekteOkunamayan,
            BellekteKapali;
        public long DosyaSayisi,
            KlasorSayisi,
            OkunamayanKlasor,
            OkunamayanProgram;
        public TimeSpan Sure;
        public DateTime? BulasmaTarihi;
        public bool Iptal,
            BilgisayarDa,
            Ramnit;

        public static bool Gizleme(Tur t)
        {
            return t == Tur.GizliOge || t == Tur.AdsizKlasor || t == Tur.KilikKlasor || t == Tur.Kilik || t == Tur.SaltOkunur;
        }

        public static bool Zararli(Tur t)
        {
            return t <= Tur.Surec;
        }

        public bool VirusVar
        {
            get { return Bulgular.Any(b => b.Kesinlik <= Kesinlik.Guclu && Zararli(b.Tur)); }
        }
    }

    class Tarayici
    {
        class Aday
        {
            public string Yol,
                Ad,
                Govde,
                Ust;
            public Kok Kok;
            public long Boyut;
            public uint Oz;
            public bool Kilik,
                Uygulama,
                Eslikcili,
                KokteMi,
                Kilitli;
            public PeBilgi Pe;
        }

        class Klasorcu
        {
            public string Yol,
                UstAd;
            public Kok Kok;
            public bool Belge;
            public int Derinlik;
        }

        readonly Ortam o;
        readonly List<Kok> kokler = new List<Kok>();
        public bool FlashGibi,
            SistemDahil = true,
            GizliKipi;
        public CancellationToken Iptal;

        /// (şu anki klasör, bu adımda bakılan dosya, bulunan virüs, gizlenmiş öge)
        public Action<string, int, int, int> Ilerledi = delegate { };
        readonly TaramaSonucu s = new TaramaSonucu();
        readonly ConcurrentBag<Aday> okunan = new ConcurrentBag<Aday>(),
            okunmayan = new ConcurrentBag<Aday>(),
            kilitli = new ConcurrentBag<Aday>();
        readonly ConcurrentBag<Giris> gizli = new ConcurrentBag<Giris>(),
            adsiz = new ConcurrentBag<Giris>(),
            autorun = new ConcurrentBag<Giris>(),
            kisayol = new ConcurrentBag<Giris>(),
            betik = new ConcurrentBag<Giris>(),
            html = new ConcurrentBag<Giris>(),
            sifreli = new ConcurrentBag<Giris>(),
            kimlikli = new ConcurrentBag<Giris>(),
            kilik = new ConcurrentBag<Giris>(),
            salt = new ConcurrentBag<Giris>(),
            gizliProgram = new ConcurrentBag<Giris>(),
            ramnitBuyuk = new ConcurrentBag<Giris>();
        readonly HashSet<string> suclu = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            sucluAd = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// "klasör\ad" biçiminde gizlenmiş klasör ve belgeler; yanlarındaki aynı adlı program ya da kısayol onların yerine geçmiş olabilir. Değer: tek başına güçlü kanıt mı?
        readonly Dictionary<string, bool> gizliEs = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> eklenen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> belgeKokleri = new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            ozelYerler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int belgeOrnegi;

        // Bilinen örnekler 129 KB ile 518 KB arasında; bu boydaki her programın kimliğine, adı ve yeri ne olursa olsun bakılır.
        // Virüs, boyundan tanınmasın diye kendini boş veriyle şişirebilir: virüsün adını ya da klasörün adını taşıyan büyük programların da başına bakılır.
        const long EnBuyuk = 3 * 1024 * 1024,
            KucukProgram = 700 * 1024,
            SiskinSinir = 64 * 1024 * 1024;
        const int EnDerin = 120;
        const int BelgeOrnegiSiniri = 3000;
        const string GizliSistem = "Gizli ve sistem işaretli: Gizli kutusu soluk olduğu için elle açılamaz";

        public Tarayici(Ortam ortam, IEnumerable<string> yollar)
        {
            o = ortam;
            foreach (string y in yollar)
                KokEkle(
                    y.Length == 2 ? y + "\\"
                    : y.Length > 3 ? y.TrimEnd('\\')
                    : y
                );
            foreach (var p in o.Profiller)
                YerleriEkle(p);
        }

        Kok KokEkle(string yol)
        {
            var k = kokler.FirstOrDefault(x => x.Yol.Equals(yol, StringComparison.OrdinalIgnoreCase));
            if (k != null)
                return k;
            k = new Kok { Yol = yol, Surucu = yol.Length == 3 };
            kokler.Add(k);
            return k;
        }

        void YerleriEkle(Profil p)
        {
            foreach (string b in p.Belgeler)
                belgeKokleri.Add(b);
            foreach (
                string y in new[]
                {
                    "",
                    @"\AppData\Roaming",
                    @"\AppData\Local",
                    @"\AppData\Local\Temp",
                    @"\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup",
                }
            )
                ozelYerler.Add(p.Yol + y);
        }

        static bool Altinda(string yol, string ust)
        {
            ust = ust.TrimEnd('\\');
            return yol.StartsWith(ust, StringComparison.OrdinalIgnoreCase) && (yol.Length == ust.Length || yol[ust.Length] == '\\');
        }

        bool ZatenTaraniyor(string yol)
        {
            return kokler.Any(k => Altinda(yol, k.Yol));
        }

        public TaramaSonucu Tara()
        {
            var sw = Stopwatch.StartNew();
            s.Kokler.AddRange(kokler.Select(k => k.Yol));
            foreach (var k in kokler.ToList())
                Yuru(k);
            if (SistemDahil)
            {
                SistemKlasorleri();
                BelgelereYayil();
            }
            Sonuclandir();
            if (SistemDahil && !Iptal.IsCancellationRequested)
                SistemeBak();
            foreach (var k in kokler)
                if (!string.IsNullOrEmpty(k.Seri))
                    s.Birimler[char.ToUpperInvariant(k.Yol[0])] = k.Seri;
            if (o.WindowsKok.Length > 2)
            {
                string w = Surucu.Seri(o.WindowsKok);
                if (!string.IsNullOrEmpty(w))
                    s.Birimler[char.ToUpperInvariant(o.WindowsKok[0])] = w;
            }
            s.Bellekler.AddRange(
                kokler.Where(k => k.Bellek && k.Acilamadi == null && (k.Surucu || o.BellekSay.Contains(k.Yol))).Select(k => k.Yol)
            );
            s.BellekteOkunamayan = kokler.Where(k => k.Bellek).Sum(k => k.OkunamayanProgram);
            s.BellekteKapali = kokler.Where(k => k.Bellek).Sum(k => k.KapaliKlasor);
            s.Acilamayan.AddRange(kokler.Where(k => k.Acilamadi != null));
            s.Iptal = Iptal.IsCancellationRequested;
            s.Sure = sw.Elapsed;
            s.Bulgular = s.Bulgular.OrderBy(b => b.Tur).ThenBy(b => b.Yol, StringComparer.OrdinalIgnoreCase).ToList();
            return s;
        }

        // ============================================================ gezinti
        /// Windows'un, programların ve uygulama verilerinin durduğu yerler elle seçilse bile olağan kurallarla taranır.
        bool KorunanYer(string yol)
        {
            if (Altinda(yol, o.WindowsKok))
                return true;
            foreach (
                var f in new[]
                {
                    Environment.SpecialFolder.ProgramFiles,
                    Environment.SpecialFolder.ProgramFilesX86,
                    Environment.SpecialFolder.CommonApplicationData,
                }
            )
            {
                string y = Environment.GetFolderPath(f);
                if (y.Length > 3 && Altinda(yol, y))
                    return true;
            }
            return o.Profiller.Any(p =>
                yol.Equals(p.Yol, StringComparison.OrdinalIgnoreCase)
                || yol.Equals(Dosya.Ust(p.Yol), StringComparison.OrdinalIgnoreCase)
                || Altinda(yol, p.Yol + @"\AppData")
            );
        }

        void KokHazirla(Kok k)
        {
            k.Bellek = FlashGibi && !k.Eklendi || o.BellekSay.Contains(k.Yol) || Surucu.Harici(k.Yol);
            k.Seri = Surucu.Seri(k.Yol); // bellekteki bir klasör seçilse de bellek kuralları geçerlidir
            k.SistemDiski = o.WindowsKok.StartsWith(k.Yol, StringComparison.OrdinalIgnoreCase);
            k.Etiket = Dosya.AdAl(k.Yol);
            if (k.Surucu)
                try
                {
                    k.Etiket = new DriveInfo(k.Yol).VolumeLabel;
                }
                catch
                {
                    k.Etiket = "";
                }
            if (!Dosya.KlasorVar(k.Yol))
            {
                int hal = k.Surucu ? Surucu.Hal(k.Yol) : 0;
                k.Acilamadi =
                    hal == Surucu.BitLockerKilidi ? "BitLocker ile kilitli; önce parolasını girip açın"
                    : hal == 1005 || hal == 1392 || hal == 1393 ? "Dosya sistemi bozuk, Windows açamıyor"
                    : "Bulunamadı ya da bağlantısı kopuk";
                return;
            }
            // USB kutusuyla takılmış başka bir bilgisayarın diski flaş gibi ele alınmaz: Windows'un kendi binlerce gizli dosyası görünür yapılmamalı.
            string users = Dosya.Birlestir(k.Yol, "Users");
            if (k.Bellek && k.Surucu && Dosya.KlasorVar(Dosya.Birlestir(k.Yol, @"Windows\System32\config")) && Dosya.KlasorVar(users))
            {
                k.Bellek = false;
                try
                {
                    foreach (var g in Dosya.Listele(users))
                        if (g.Klasor && !g.Baglanti)
                        {
                            var p = new Profil { Yol = g.Yol };
                            o.BelgeleriBul(p);
                            YerleriEkle(p);
                        }
                }
                catch (IOException) { }
            }
            k.Elle = !k.Surucu && !k.Bellek && !KorunanYer(k.Yol) && !belgeKokleri.Contains(k.Yol);
        }

        void Yuru(Kok kok)
        {
            KokHazirla(kok);
            if (kok.Acilamadi != null)
                return;
            var yigin = new ConcurrentStack<Klasorcu>();
            int bekleyen = 1;
            yigin.Push(
                new Klasorcu
                {
                    Yol = kok.Yol,
                    Kok = kok,
                    UstAd = kok.Etiket,
                    Belge = belgeKokleri.Any(b => Altinda(kok.Yol, b)),
                }
            );
            ThreadStart is_ = delegate
            {
                Klasorcu k;
                int bos = 0;
                while (Volatile.Read(ref bekleyen) > 0 && !Iptal.IsCancellationRequested)
                {
                    if (!yigin.TryPop(out k))
                    {
                        if (++bos > 20)
                            Thread.Sleep(2);
                        else
                            Thread.Yield();
                        continue;
                    }
                    bos = 0;
                    try
                    {
                        foreach (var a in Isle(k))
                        {
                            Interlocked.Increment(ref bekleyen);
                            yigin.Push(a);
                        }
                    }
                    catch (Exception e)
                    {
                        if (k.Derinlik == 0)
                            kok.Acilamadi = e.Message;
                        else
                            KlasorOkunamadi(k);
                    }
                    finally
                    {
                        Interlocked.Decrement(ref bekleyen);
                    }
                }
            };
            int n = kok.Bellek || kok.Surucu && Surucu.Doner(kok.Yol) ? 2 : Math.Min(6, Math.Max(2, Environment.ProcessorCount));
            var isler = Enumerable
                .Range(0, n)
                .Select(i =>
                {
                    var t = new Thread(is_, 1 << 20) { IsBackground = true, Priority = ThreadPriority.BelowNormal };
                    t.Start();
                    return t;
                })
                .ToList();
            isler.ForEach(t => t.Join());
            if (kok.Acilamadi == null && (!Dosya.KlasorVar(kok.Yol) || Surucu.Seri(kok.Yol) != kok.Seri))
                kok.Acilamadi = "Tarama sürerken bellek çıkarıldı ya da bağlantısı koptu";
        }

        /// Windows'un kendine ayırdığı klasörler ve başka kullanıcıların çöpü her bellekte kapalıdır. Onların dışında açılamayan klasör varken "temiz" denmez.
        void KlasorOkunamadi(Klasorcu k)
        {
            if (!Dosya.Var(k.Yol) && Dosya.KlasorVar(Dosya.Ust(k.Yol)))
                return; // tarama sürerken silinmiş
            Interlocked.Increment(ref s.OkunamayanKlasor);
            if (
                k.Kok.Bellek
                && !Imza.CopAdi.IsMatch(k.UstAd ?? "")
                && k.Yol.IndexOf(@"\S-1-5-", StringComparison.OrdinalIgnoreCase) < 0
                && k.Yol.IndexOf(@"\System Volume Information", StringComparison.OrdinalIgnoreCase) < 0
            )
                Interlocked.Increment(ref k.Kok.KapaliKlasor);
        }

        List<Klasorcu> Isle(Klasorcu k)
        {
            var alt = new List<Klasorcu>();
            var kok = k.Kok;
            Exception yarim;
            var l = Dosya.Listele(k.Yol, out yarim);
            if (yarim != null)
            {
                if (l.Count == 0)
                    throw yarim;
                KlasorOkunamadi(k);
            }
            int dosya = 0,
                virus = 0,
                gizlenen = 0;
            Interlocked.Increment(ref s.KlasorSayisi);
            HashSet<string> altAdlar = null; // yalnız klasörde program varsa kurulur
            bool copKok = k.Derinlik == 1 && Imza.CopAdi.IsMatch(k.UstAd);
            // Bellekte Çöp Kutusu adını taşıyan klasöre taşınmış belgeler: gerçek çöp ya S-1-5-… alt klasörlerindedir ya da (eski Windows, FAT32) yanında INFO2 kaydı durur.
            bool eskiCop = copKok && l.Any(g => g.Ad.Equals("INFO2", StringComparison.OrdinalIgnoreCase));
            if (
                copKok
                && !eskiCop
                && kok.Bellek
                && l.Any(g =>
                    !g.Baglanti
                    && !g.Ad.StartsWith("S-1-5-", StringComparison.OrdinalIgnoreCase)
                    && !g.Ad.StartsWith("$", StringComparison.Ordinal)
                    && (g.Klasor ? BelgeVar(g.Yol, 0) : Kurtarici.Belgeler.Contains(Dosya.Uzanti(g.Ad)))
                )
            )
                adsiz.Add(
                    new Giris
                    {
                        Ad = k.UstAd,
                        Yol = k.Yol,
                        Oz = Dosya.Oznitelik(k.Yol),
                        Kok = kok,
                    }
                );
            bool cop =
                !kok.Bellek && copKok
                || eskiCop
                || k.Yol.IndexOf(@"\S-1-5-", StringComparison.OrdinalIgnoreCase) >= 0
                || k.Yol.IndexOf(@"\System Volume Information", StringComparison.OrdinalIgnoreCase) >= 0;
            bool kullaniciYeri = k.Belge || ozelYerler.Contains(k.Yol);

            foreach (var g in l)
            {
                g.Kok = kok;
                string uz = g.Klasor ? "" : Dosya.Uzanti(g.Ad);
                bool gizlenmis = !cop && g.Gizli && !g.Baglanti && GizliSay(g, k);
                if (k.Derinlik == 0 && !Imza.SistemOgesi(g.Ad, true))
                {
                    kok.KokOge++;
                    if (gizlenmis)
                        kok.KokGizli++;
                }
                if (g.Klasor)
                {
                    if (g.Baglanti || Asi.AsiMi(g))
                        continue;
                    if (kok.Bellek && AdsizMi(g.Ad))
                    {
                        adsiz.Add(g);
                        gizlenen++;
                    }
                    else if (kok.Bellek && Imza.KimlikEki.IsMatch(g.Ad) && !Imza.CopAdi.IsMatch(Imza.KimlikEki.Replace(g.Ad, "")))
                        kimlikli.Add(g);
                    else if (gizlenmis)
                    {
                        gizli.Add(g);
                        gizlenen++;
                    }
                    if (k.Derinlik >= EnDerin)
                    {
                        KlasorOkunamadi(k);
                        continue;
                    } // kendi içine dönen bozuk klasör sonsuza kadar izlenmez
                    alt.Add(
                        new Klasorcu
                        {
                            Yol = g.Yol,
                            Kok = kok,
                            UstAd = g.Ad,
                            Belge = k.Belge || belgeKokleri.Contains(g.Yol),
                            Derinlik = k.Derinlik + 1,
                        }
                    );
                    continue;
                }
                dosya++;
                if (g.Baglanti)
                    continue; // başka yerdeki dosyaya bağlantı; asıl dosya kendi yerinde taranır
                if (Imza.CalisanUzanti.Contains(uz))
                {
                    if (altAdlar == null)
                        altAdlar = new HashSet<string>(l.Where(x => x.Klasor).Select(x => x.Ad), StringComparer.OrdinalIgnoreCase);
                    string govde = Dosya.Govde(g.Ad);
                    bool kilikAd =
                        govde.Equals(k.UstAd, StringComparison.OrdinalIgnoreCase)
                        || kok.Bellek && altAdlar.Contains(govde)
                        || Imza.BilinenAdlar.Contains(govde);
                    var a = new Aday
                    {
                        Yol = g.Yol,
                        Ad = g.Ad,
                        Govde = govde,
                        Ust = k.Yol,
                        Kok = kok,
                        Boyut = g.Boyut,
                        Oz = g.Oz,
                        Kilik = kilikAd,
                        KokteMi = k.Derinlik == 0,
                    };
                    if (kilikAd || kok.Tam)
                    {
                        a.Uygulama = Imza.UygulamaKlasoru(govde, l);
                        a.Eslikcili = Imza.UygulamaKlasoru(govde, l, true);
                    }
                    bool siskin = kilikAd && g.Boyut > EnBuyuk && g.Boyut <= SiskinSinir && (kok.Tam || VirusAdli(govde));
                    if (
                        (g.Boyut <= EnBuyuk || siskin)
                        && g.Boyut > 0
                        && !g.Bulutta
                        && (kilikAd || kok.Tam || k.Derinlik == 0 || kullaniciYeri || g.Gizli || g.Boyut <= KucukProgram)
                    )
                    {
                        if (AdayOku(a))
                            virus++;
                    }
                    else
                        okunmayan.Add(a);
                    if (gizlenmis && kok.Bellek)
                        gizliProgram.Add(g);
                    if (kok.Bellek && g.Boyut > EnBuyuk && !g.Bulutta && RamnitBuyuk(g.Yol))
                        ramnitBuyuk.Add(g);
                    continue;
                }
                if (kok.Bellek && uz == ".dll" && !g.Bulutta && RamnitBuyuk(g.Yol))
                    ramnitBuyuk.Add(g);
                if (g.Ad.Equals("autorun.inf", StringComparison.OrdinalIgnoreCase))
                {
                    if (kok.Bellek || k.Derinlik == 0)
                        autorun.Add(g);
                    continue;
                }
                if (uz == ".lnk" && (kok.Bellek || kullaniciYeri))
                {
                    kisayol.Add(g);
                    if (gizlenmis && kok.Bellek)
                        gizliProgram.Add(g);
                    continue;
                }
                if (kok.Bellek && Imza.BetikUzanti.Contains(uz))
                {
                    if (g.Gizli)
                        betik.Add(g);
                    continue;
                }
                if (
                    (uz == ".htm" || uz == ".html")
                    && (kok.Bellek || kullaniciYeri)
                    && g.Boyut > 2048
                    && g.Boyut < 20 * 1024 * 1024
                    && !g.Bulutta
                )
                    html.Add(g);
                if (gizlenmis)
                {
                    gizli.Add(g);
                    gizlenen++;
                }
                if (!kok.Bellek || cop)
                    continue;
                if (!g.Gizli && (g.Oz & 7) == 1 && Kurtarici.Belgeler.Contains(uz))
                    salt.Add(g);
                if (
                    k.Derinlik > 0
                    && !copKok
                    && !AdsizMi(k.UstAd)
                    && g.Boyut < 65536
                    && g.Ad.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
                    && l.Count > 1
                    && !cop
                    && KimlikIceriyor(g.Yol)
                )
                    kilik.Add(g);
                // Gerçek şifreleme varsa birkaç bin belgeye bakmak yeter; büyük disklerde her belgeyi açmak taramayı dakikalarca uzatırdı.
                if (
                    belgeOrnegi < BelgeOrnegiSiniri
                    && !g.Bulutta
                    && Imza.DenetlenirBelge(uz, g.Boyut)
                    && Interlocked.Increment(ref belgeOrnegi) <= BelgeOrnegiSiniri
                )
                    try
                    {
                        if (Imza.SifreliGorunuyor(g.Yol, uz, g.Boyut))
                            sifreli.Add(g);
                    }
                    catch (IOException) { }
            }
            Interlocked.Add(ref s.DosyaSayisi, dosya);
            Ilerledi(k.Yol, dosya, virus, gizlenen);
            return alt;
        }

        /// Bu gizli öge kullanıcının olabilir mi? Windows'un, programların ve geliştirme araçlarının olağan gizlileri sayılmaz.
        bool GizliSay(Giris g, Klasorcu k)
        {
            if (g.Ad.StartsWith(".", StringComparison.Ordinal) && !(k.Kok.Tam && g.Sistem))
                return false; // .git, .vs, .Trash gibi adlar
            if (k.Kok.Tam)
                return !Imza.SistemOgesi(g.Ad, true)
                    && !(k.Derinlik == 0 && !g.Sistem && g.Ad.EndsWith(".ico", StringComparison.OrdinalIgnoreCase));
            if (Imza.SistemOgesi(g.Ad, true) || Imza.SistemOgesi(g.Ad))
                return false;
            if (k.Belge)
                return k.Yol.IndexOf(@"\iTunes", StringComparison.OrdinalIgnoreCase) < 0;
            // Bilgisayardaki ikinci disk: kökteki "gizli + sistem" ögeler; "Gizlenenleri Göster" sayfasında her derinlik.
            return k.Kok.Surucu
                && !k.Kok.SistemDiski
                && (g.Sistem || GizliKipi)
                && (k.Derinlik == 0 || GizliKipi)
                && !ozelYerler.Contains(k.Yol);
        }

        static bool BelgeVar(string y, int d)
        {
            try
            {
                return Dosya
                    .Listele(y)
                    .Any(g => g.Klasor ? d < 4 && !g.Baglanti && BelgeVar(g.Yol, d + 1) : Kurtarici.Belgeler.Contains(Dosya.Uzanti(g.Ad)));
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// Klasör başka bir Windows ögesi kılığında mı? Windows'un kendi Evrak Çantası da böyle bir kimlik taşır; o sayılmaz.
        static bool KimlikIceriyor(string yol)
        {
            try
            {
                string m = Imza.Metin(Dosya.Oku(yol, 65536));
                return m.IndexOf("CLSID", StringComparison.OrdinalIgnoreCase) >= 0
                    && m.IndexOf("85BBD920-42A0-1069-A2E4-08002B30309D", StringComparison.OrdinalIgnoreCase) < 0;
            }
            catch (IOException)
            {
                return false;
            }
        }

        static bool VirusAdli(string govde)
        {
            return govde.Equals(Imza.VirusAdi, StringComparison.OrdinalIgnoreCase)
                || govde.Equals(Imza.VirusAdi + "mgr", StringComparison.OrdinalIgnoreCase);
        }

        public static bool AdsizMi(string ad)
        {
            return ad.Length > 0
                && ad.All(c =>
                    char.IsWhiteSpace(c)
                    || c == '\u00A0'
                    || c == '\u00FF'
                    || (c >= '\u2000' && c <= '\u200F')
                    || (c >= '\u2028' && c <= '\u202F')
                    || c == '\u3000'
                    || c == '\uFEFF'
                    || c == '\u00AD'
                );
        }

        bool AdayOku(Aday a)
        {
            try
            {
                Engel(a.Yol);
                a.Pe = Imza.Incele(Dosya.Oku(a.Yol, (int)EnBuyuk));
                if (a.Boyut > EnBuyuk && a.Pe.Sha256 != null)
                    a.Pe.Sha256 = "bas:" + a.Boyut + ":" + a.Pe.Sha256;
                okunan.Add(a);
                return Imza.KesinKanit(a.Pe) != null;
            }
            catch (DosyaHatasi h)
            {
                if (AvKilidi(h))
                {
                    a.Kilitli = true;
                    kilitli.Add(a);
                    return a.Kilik;
                }
                if (h.Kod != 2 && h.Kod != 3)
                    Okunamadi(a.Kok);
                return false;
            }
            catch (Exception)
            {
                Okunamadi(a.Kok);
                return false;
            }
        }

        void Okunamadi(Kok k)
        {
            Interlocked.Increment(ref s.OkunamayanProgram);
            Interlocked.Increment(ref k.OkunamayanProgram);
        }

        void Engel(string yol)
        {
            int e = o.OkumaEngeli == null ? 0 : o.OkumaEngeli(yol);
            if (e != 0)
                throw new DosyaHatasi(e, "deneme", yol);
        }

        static bool AvKilidi(DosyaHatasi h)
        {
            return h.Kod == 225 || h.Kod == 226;
        }

        void Not(string n)
        {
            lock (s.Notlar)
                if (s.Notlar.Count < 200 && !s.Notlar.Contains(n))
                    s.Notlar.Add(n);
        }

        /// Yalnız flaş taransa bile bilgisayarda virüsün yerleştiği noktalara her seferinde bakılır.
        void SistemKlasorleri()
        {
            var yerler = new List<string>();
            foreach (var p in o.Profiller)
            {
                yerler.Add(p.Yol + @"\AppData\Roaming");
                yerler.Add(p.Yol + @"\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Startup");
                yerler.AddRange(p.Belgeler);
            }
            yerler.Add(o.WindowsKok);
            var pc = new Kok { Yol = "", Etiket = "" };
            foreach (string y in yerler)
            {
                if (ZatenTaraniyor(y) || Iptal.IsCancellationRequested)
                    continue;
                int d = 0,
                    v = 0;
                List<Giris> icerik;
                try
                {
                    icerik = Dosya.Listele(y);
                }
                catch (DosyaHatasi h)
                {
                    if (h.Kod != 2 && h.Kod != 3)
                        Interlocked.Increment(ref s.OkunamayanKlasor);
                    continue;
                }
                foreach (var g in icerik)
                {
                    if (g.Klasor)
                        continue;
                    d++;
                    g.Kok = pc;
                    string uz = Dosya.Uzanti(g.Ad),
                        govde = Dosya.Govde(g.Ad);
                    if (
                        Imza.CalisanUzanti.Contains(uz)
                        && g.Boyut <= (VirusAdli(govde) ? SiskinSinir : EnBuyuk)
                        && g.Boyut > 0
                        && !g.Bulutta
                        && !g.Baglanti
                    )
                    {
                        var a = new Aday
                        {
                            Yol = g.Yol,
                            Ad = g.Ad,
                            Govde = govde,
                            Ust = y,
                            Kok = pc,
                            Boyut = g.Boyut,
                            Oz = g.Oz,
                            Kilik = Imza.BilinenAdlar.Contains(govde) || govde.Equals(Dosya.AdAl(y), StringComparison.OrdinalIgnoreCase),
                        };
                        if (a.Kilik)
                            a.Uygulama = Imza.UygulamaKlasoru(govde, icerik);
                        if (AdayOku(a))
                            v++;
                    }
                    else if (uz == ".lnk")
                        kisayol.Add(g);
                }
                Interlocked.Add(ref s.DosyaSayisi, d);
                Ilerledi(y, d, v, 0);
            }
        }

        /// Virüs bilgisayara yerleşmişse kendini belge klasörlerine de çoğaltmıştır; yalnız flaş seçilmiş olsa bile oralar da taranır.
        void BelgelereYayil()
        {
            foreach (var p in o.Profiller)
            {
                bool iz =
                    Dosya.DosyaVar(p.Yol + @"\AppData\Roaming\Declare.ini")
                    || okunan.Any(a => Altinda(a.Yol, p.Yol) && Imza.KesinKanit(a.Pe) != null)
                    || kilitli.Any(a => a.Kilik && !a.Uygulama && Altinda(a.Yol, p.Yol));
                if (!iz)
                    continue;
                s.BilgisayarDa = true;
                foreach (string y in p.Belgeler)
                {
                    if (Iptal.IsCancellationRequested || ZatenTaraniyor(y))
                        continue;
                    s.Kokler.Add(y);
                    var k = KokEkle(y);
                    k.Eklendi = true;
                    Yuru(k);
                }
            }
        }

        // ============================================================ hüküm
        void Ekle(Tur t, Kesinlik k, string yol, string kanit, Aday a = null, Giris g = null, bool kilitliMi = false)
        {
            // Aynı dosya iki ayrı kökten görülebilir (başlangıç noktaları ve belge klasörleri). Bulgu bir kez yazılır ama iki kök de virüslü sayılır.
            bool kanit_ = t <= Tur.RamnitExe && k <= Kesinlik.Guclu;
            var kk =
                a != null ? a.Kok
                : g != null ? g.Kok
                : null;
            if (kanit_ && kk != null)
                kk.Virus = true;
            if (suclu.Contains(yol) || !kanit_ && !eklenen.Add((int)t + "|" + yol))
                return;
            if (kanit_)
            {
                suclu.Add(yol);
                sucluAd.Add(Dosya.AdAl(yol));
            }
            string sha = a != null && a.Pe != null && a.Boyut <= EnBuyuk ? a.Pe.Sha256 : null;
            if (sha == null && a != null && a.Boyut > EnBuyuk && !kilitliMi)
                try
                {
                    sha = Dosya.Sha256(yol);
                }
                catch (IOException) { }
            // Karantinaya alınacak küçük dosyaların özeti şimdi alınır; temizlik sırasında dosya değişmişse dokunulmaz.
            if (sha == null && !kilitliMi && (t < Tur.RamnitHtml || t == Tur.Kilik) && g != null && g.Boyut < EnBuyuk)
                try
                {
                    sha = Dosya.Sha256(yol);
                }
                catch (IOException) { }
            s.Bulgular.Add(
                new Bulgu
                {
                    Tur = t,
                    Kesinlik = k,
                    Yol = yol,
                    Kanit = kanit,
                    Secili = k <= Kesinlik.Guclu,
                    Kilitli = kilitliMi,
                    Boyut =
                        a != null ? a.Boyut
                        : g != null ? g.Boyut
                        : 0,
                    Oz =
                        a != null ? a.Oz
                        : g != null ? g.Oz
                        : 0,
                    Klasor = g != null && g.Klasor,
                    Sha256 = sha,
                }
            );
        }

        static bool Imzali(Aday a)
        {
            return DijitalImza.Gecerli(a.Yol);
        }

        /// Bir adımdaki beklenmedik hata bütün taramayı düşürmesin; ne olduğu nota yazılır.
        void Adim(string ad, Action is_)
        {
            try
            {
                is_();
            }
            catch (Exception e)
            {
                Not(ad + " adımında hata: " + e.Message);
            }
        }

        void Sonuclandir()
        {
            foreach (var g in gizli)
            {
                if (!g.Klasor && !Kurtarici.Belgeler.Contains(Dosya.Uzanti(g.Ad)))
                    continue;
                string ust = Dosya.Ust(g.Yol);
                // "tez.docx.exe" yanında gizli "tez.docx" ya da "Resimler.exe" yanında gizli + sistem "Resimler" klasörü rastlantı değildir.
                EsEkle(Dosya.Birlestir(ust, g.Ad), !g.Klasor || g.Sistem);
                if (!g.Klasor)
                    EsEkle(Dosya.Birlestir(ust, Dosya.Govde(g.Ad)), false);
            }
            Adim("Virüs kopyaları", Kopyalar);
            Adim("Antivirüs kilidi", Kilitliler);
            Adim("Kalıntılar", Kalintilar);
            Adim(
                "Otomatik çalıştırma",
                delegate
                {
                    foreach (var g in autorun)
                        AutorunBak(g);
                }
            );
            Adim(
                "Kısayollar",
                delegate
                {
                    foreach (var g in kisayol)
                    {
                        if (Iptal.IsCancellationRequested)
                            break;
                        KisayolBak(g);
                    }
                }
            );
            Adim("Gizli programlar", GizliProgramlar);
            Adim(
                "Betikler",
                delegate
                {
                    foreach (var g in betik)
                        Ekle(
                            Tur.Betik,
                            g.Kok.Virus ? Kesinlik.Guclu : Kesinlik.Supheli,
                            g.Yol,
                            "Bellekte gizlenmiş betik dosyası",
                            null,
                            g
                        );
                }
            );
            Adim(
                "Web sayfaları",
                delegate
                {
                    foreach (var g in html)
                    {
                        if (Iptal.IsCancellationRequested)
                            break;
                        HtmlBak(g);
                    }
                }
            );
            Adim("Gizlenenler", Gizlenenler);
            foreach (var g in sifreli)
                Ekle(
                    Tur.SifreliSuphesi,
                    Kesinlik.Bilgi,
                    g.Yol,
                    "Belge başlığı yok, içerik rastgele: gerçek bir fidye yazılımı ya da parola koruması",
                    null,
                    g
                );
        }

        void EsEkle(string yer, bool guclu)
        {
            bool v;
            gizliEs[yer] = guclu || gizliEs.TryGetValue(yer, out v) && v;
        }

        /// Program, yanında gizlenmiş duran klasörün ya da belgenin adını almış mı? Tek bir gizli dosya programın kendi verisi de olabilir (Program.exe ile gizli Program.mdb);
        /// bellekte başka virüs izi yoksa o zaman yalnız şüphelidir.
        Kesinlik? Yerine(Aday a)
        {
            bool guclu;
            if (
                !a.Kok.Tam
                || a.Eslikcili
                || (a.Oz & 2) != 0
                || a.Pe != null && a.Pe.Dll
                || !gizliEs.TryGetValue(Dosya.Birlestir(a.Ust, a.Govde), out guclu)
            )
                return null;
            return guclu || a.Kok.Virus || a.Kok.TopluGizleme ? Kesinlik.Guclu : Kesinlik.Supheli;
        }

        /// Üç ayrı klasör adı tek başına yetmez: aynı oynatıcıyla yapılmış üç ders programı da öyle durur. Kendini çoğaltan virüs iç içe klasörlerin ikisine de girer,
        /// "Yeni Klasör" gibi adlar taşır, gizlediği klasörün yerine geçer ya da yanında başka virüs izi bırakır.
        bool Cogalan(List<Aday> l)
        {
            var yer = new HashSet<string>(l.Select(a => a.Ust), StringComparer.OrdinalIgnoreCase);
            return l.Any(a =>
                a.Kok.Virus
                || a.Kok.TopluGizleme
                || Imza.BilinenAdlar.Contains(a.Govde)
                || Yerine(a) != null
                || yer.Contains(Dosya.Ust(a.Ust))
            );
        }

        void Kopyalar()
        {
            var tum = okunan.Where(a => a.Pe.Pe).ToList();
            var ozet = new HashSet<string>();
            foreach (var a in tum)
            {
                string k = Imza.KesinKanit(a.Pe);
                if (k != null)
                {
                    ozet.Add(a.Pe.Sha256);
                    Ekle(Tur.VirusKopyasi, Kesinlik.Kesin, a.Yol, k, a);
                }
            }

            // Bir programın kendini klasörlere o klasörlerin adıyla kopyalaması, imzası bilinmese de virüs davranışıdır.
            // Ama aynı motorla yapılmış oyunlar ve hizmet sarmalayıcıları da böyle görünür: yanında kendi ayar dosyası, veri klasörü ya da kitaplığı olan kopyalar sayılmaz.
            foreach (
                var kume in tum.Where(a => (a.Kilik || Yerine(a) != null) && !ozet.Contains(a.Pe.Sha256)).GroupBy(a => a.Pe.Sha256).ToList()
            )
            {
                var kopya = kume.Where(a => !a.Uygulama).ToList();
                int ad = kopya.Select(a => a.Govde).Distinct(StringComparer.OrdinalIgnoreCase).Count();
                if (ad < 2)
                    continue;
                var ilk = kopya[0];
                Kesinlik k = ilk.Pe.Vb6
                    ? ad >= 3
                        ? Kesinlik.Kesin
                        : Kesinlik.Guclu
                    : ad >= 3 && Cogalan(kopya)
                        ? Kesinlik.Guclu
                        : ilk.Kok.Bellek
                            ? Kesinlik.Supheli
                            : Kesinlik.Bilgi;
                if (k == Kesinlik.Bilgi || Imzali(ilk))
                    continue;
                string kanit =
                    "Aynı program "
                    + kume.Count()
                    + " klasörde, "
                    + ad
                    + " ayrı klasör adıyla duruyor"
                    + (k <= Kesinlik.Guclu ? ": kendini çoğaltıyor" : "; tanımıyorsanız işaretleyin");
                if (k <= Kesinlik.Guclu)
                    ozet.Add(ilk.Pe.Sha256);
                foreach (var a in kume)
                    Ekle(Tur.VirusKopyasi, k, a.Yol, kanit, a);
            }
            // Suçlu bulunan içerik başka bir adla başka yerde duruyorsa o da aynı virüstür.
            foreach (var a in tum)
                if (ozet.Contains(a.Pe.Sha256))
                    Ekle(Tur.VirusKopyasi, Kesinlik.Kesin, a.Yol, "Bulunan virüsle bayt bayt aynı dosya", a);
            var boylar = new HashSet<long>(tum.Where(a => ozet.Contains(a.Pe.Sha256)).Select(a => a.Boyut));
            if (boylar.Count > 0)
                foreach (var a in okunmayan.Where(x => boylar.Contains(x.Boyut)).ToList())
                {
                    if (Iptal.IsCancellationRequested)
                        break;
                    AdayOku(a);
                    if (a.Pe != null && a.Pe.Pe && ozet.Contains(a.Pe.Sha256))
                        Ekle(Tur.VirusKopyasi, Kesinlik.Kesin, a.Yol, "Bulunan virüsle bayt bayt aynı dosya", a);
                }

            foreach (var a in tum.Where(x => !suclu.Contains(x.Yol)))
            {
                if (a.Pe.Rmnet)
                {
                    // Ramnit sağlam programların içine girer. Bilgisayarda bunları toptan kaldırmak Windows'u ve programları bozar; karar kullanıcıya bırakılır.
                    s.Ramnit = true;
                    Ekle(
                        Tur.RamnitExe,
                        a.Kok.Bellek ? Kesinlik.Guclu : Kesinlik.Supheli,
                        a.Yol,
                        a.Kok.Bellek
                            ? "Ramnit virüsü bulaşmış program"
                            : "Ramnit virüsü bulaşmış program; kaldırırsanız yeniden kurmanız gerekir",
                        a
                    );
                    continue;
                }
                if (VirusAdli(a.Govde) && !Imzali(a))
                {
                    Ekle(Tur.VirusKopyasi, Kesinlik.Kesin, a.Yol, "Virüsün kendi adını taşıyan program", a);
                    continue;
                }
                bool yerineGecmis = Yerine(a) == Kesinlik.Guclu;
                bool sabitAd =
                    a.Kok.Bellek
                    && a.KokteMi
                    && a.Govde.EndsWith("Dosyalar", StringComparison.OrdinalIgnoreCase)
                    && Imza.BilinenAdlar.Contains(a.Govde);
                if ((yerineGecmis || sabitAd) && !Imzali(a))
                {
                    Ekle(
                        Tur.VirusKopyasi,
                        Kesinlik.Guclu,
                        a.Yol,
                        yerineGecmis
                            ? "Gizlenmiş bir klasörün ya da belgenin adını almış, onun yerine geçiyor"
                            : "Virüsün flaşlara bıraktığı sabit adlı kopya",
                        a
                    );
                    continue;
                }
                if (!a.Kilik || a.Uygulama || !a.Pe.Vb6 || Imzali(a))
                    continue;
                if (Imza.BilinenAdlar.Contains(a.Govde))
                    Ekle(Tur.VirusKopyasi, Kesinlik.Guclu, a.Yol, "Virüsün kullandığı adı taşıyan imzasız Visual Basic 6 programı", a);
                else if (a.Kok.Bellek)
                    Ekle(Tur.VirusKopyasi, Kesinlik.Supheli, a.Yol, "Bulunduğu klasörün adını taşıyan imzasız Visual Basic 6 programı", a);
            }
            // Okunamayacak kadar büyük de olsa virüsün kendi adını taşıyan imzasız program odur.
            foreach (var a in okunmayan)
                if (VirusAdli(a.Govde) && a.Boyut > 0 && !Imzali(a))
                    Ekle(Tur.VirusKopyasi, Kesinlik.Kesin, a.Yol, "Virüsün kendi adını taşıyan program", a);
            // Belleğin geri kalanı değerlendirildikten sonra: başka virüs izi çıktıysa güçlü, çıkmadıysa yalnız şüpheli.
            foreach (var a in tum)
                if (!suclu.Contains(a.Yol))
                {
                    var y = Yerine(a);
                    if (y != null && !Imzali(a))
                        Ekle(Tur.VirusKopyasi, y.Value, a.Yol, "Yanında gizlenmiş duran dosyanın adını taşıyan imzasız program", a);
                }
        }

        static bool RamnitBuyuk(string yol)
        {
            try
            {
                return Imza.RamnitBolumu(Dosya.Oku(yol, 4096));
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// Bellekte gizlenmiş program ya da kısayol kullanıcının belgesi değildir; görünür yapılmaz, karar için ayrıca gösterilir.
        void GizliProgramlar()
        {
            foreach (var g in ramnitBuyuk)
            {
                s.Ramnit = true;
                Ekle(Tur.RamnitExe, Kesinlik.Guclu, g.Yol, "Ramnit virüsü bulaşmış program", null, g);
            }
            foreach (var g in gizliProgram)
            {
                if (suclu.Contains(g.Yol) || Dosya.Uzanti(g.Ad) != ".lnk" && DijitalImza.Gecerli(g.Yol))
                    continue;
                Ekle(
                    Tur.VirusKopyasi,
                    Kesinlik.Supheli,
                    g.Yol,
                    "Bellekte gizlenmiş, imzasız program; tanımıyorsanız karantinaya alın",
                    null,
                    g
                );
            }
        }

        /// Antivirüsün kilitlediği dosyanın içi okunamaz ve yedeği alınamaz. Bu yüzden ikinci bir kanıt aranır: virüsün adı, gizlenmiş bir klasörün
        /// yerine geçmek ya da aynı boydaki kilitli programın ayrı klasörlerde o klasörlerin adıyla durması. Yoksa karar kullanıcıya bırakılır.
        void Kilitliler()
        {
            var ayniBoy = kilitli
                .Where(a => a.Kilik && !a.Uygulama)
                .GroupBy(a => a.Boyut)
                .ToDictionary(g => g.Key, g => g.Select(a => a.Govde).Distinct(StringComparer.OrdinalIgnoreCase).Count());
            foreach (var a in kilitli)
            {
                int n;
                ayniBoy.TryGetValue(a.Boyut, out n);
                bool ad = VirusAdli(a.Govde),
                    yerine = Yerine(a) == Kesinlik.Guclu;
                if (ad || yerine || a.Kilik && !a.Uygulama && n >= 2)
                    Ekle(
                        Tur.VirusKopyasi,
                        Kesinlik.Kesin,
                        a.Yol,
                        "Antivirüsünüz de bu dosyayı virüs olarak tanıyıp kilitlemiş",
                        a,
                        null,
                        true
                    );
                else
                    Ekle(
                        Tur.VirusKopyasi,
                        Kesinlik.Supheli,
                        a.Yol,
                        "Antivirüsünüz bu dosyayı tehdit sayıp kilitlemiş; işaretlerseniz yedeksiz silinir",
                        a,
                        null,
                        true
                    );
            }
        }

        void Kalintilar()
        {
            foreach (var p in o.Profiller)
            {
                if (!SistemDahil && !ZatenTaraniyor(p.Yol))
                    continue;
                string y = p.Yol + @"\AppData\Roaming\Declare.ini";
                if (!Dosya.DosyaVar(y))
                    continue;
                try
                {
                    string t = Encoding.Default.GetString(Dosya.Oku(y, 256));
                    var m = Regex.Match(t, @"\b(\d{1,2})[./-](\d{1,2})[./-](\d{4})\b");
                    DateTime d;
                    bool gun =
                        m.Success
                        && DateTime.TryParseExact(
                            m.Groups[1].Value + "." + m.Groups[2].Value + "." + m.Groups[3].Value,
                            "d.M.yyyy",
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out d
                        )
                        && (s.BulasmaTarihi = d) != null;
                    Ekle(
                        Tur.Kalinti,
                        gun ? Kesinlik.Guclu : Kesinlik.Supheli,
                        y,
                        "Virüsün bulaştığı günü yazdığı dosya"
                            + (gun ? " (" + s.BulasmaTarihi.Value.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) + ")" : ""),
                        null,
                        new Giris { Boyut = t.Length, Oz = Dosya.Oznitelik(y) }
                    );
                }
                catch (IOException) { }
            }
        }

        void Gizlenenler()
        {
            foreach (var g in adsiz)
                Ekle(
                    Tur.AdsizKlasor,
                    Kesinlik.Guclu,
                    g.Yol,
                    AdsizMi(g.Ad)
                        ? "Adı görünmeyen klasör: kısayol virüsleri dosyaları buraya taşır"
                        : "Çöp Kutusu kılığındaki klasöre taşınmış belgeler var",
                    null,
                    g
                );
            foreach (var g in kimlikli)
                try
                {
                    if (Dosya.Listele(g.Yol).Count > 0)
                        Ekle(
                            Tur.KilikKlasor,
                            Kesinlik.Guclu,
                            g.Yol,
                            "Klasörün adına kimlik eklenmiş, bu yüzden içindekiler açılmıyor",
                            null,
                            g
                        );
                }
                catch (IOException) { }
            foreach (var g in kilik)
                Ekle(Tur.Kilik, Kesinlik.Guclu, g.Yol, "Klasörü başka bir Windows ögesi gibi gösteren dosya", null, g);
            foreach (var g in salt.Where(x => x.Kok.Virus))
                Ekle(Tur.SaltOkunur, Kesinlik.Bilgi, g.Yol, "Salt okunur: değişiklik kaydedilemez", null, g);
            foreach (var g in gizli)
            {
                if (suclu.Contains(g.Yol))
                    continue;
                bool belge = g.Klasor || Kurtarici.Belgeler.Contains(Dosya.Uzanti(g.Ad)),
                    kanit = g.Kok.Virus || g.Kok.TopluGizleme;
                // Flaşta belge ve klasör gizlemenin olağan bir nedeni yoktur. Bilgisayarda kişi kendisi gizlemiş olabilir: virüs izi yoksa gösterilir ama seçilmez.
                bool sec =
                    kanit && (belge || g.Sistem || g.Kok.Tam)
                    || g.Kok.Bellek && (belge || g.Sistem)
                    || GizliKipi && (g.Sistem || g.Kok.Elle && belge);
                Ekle(
                    Tur.GizliOge,
                    sec ? Kesinlik.Guclu : Kesinlik.Supheli,
                    g.Yol,
                    g.Sistem ? GizliSistem
                        : sec ? "Gizli olarak işaretlenmiş"
                        : "Gizli olarak işaretlenmiş; bilerek gizlediyseniz dokunmayın",
                    null,
                    g
                );
            }
        }

        void AutorunBak(Giris g)
        {
            try
            {
                if (g.Boyut > 1024 * 1024 || g.Bulutta)
                    return;
                Engel(g.Yol);
                string kokYol = Dosya.Ust(g.Yol);
                foreach (string h in Imza.AutorunHedefleri(Imza.Metin(Dosya.Oku(g.Yol, 1024 * 1024))))
                foreach (string d in Imza.KomutYollari(h))
                {
                    if (d.Length == 0 || d.IndexOfAny(new[] { '*', '?', '<', '>', '|', '"' }) >= 0)
                        continue;
                    string y = d.Length > 2 && d[1] == ':' ? d : Dosya.Birlestir(kokYol, d),
                        uz = Dosya.Uzanti(d),
                        n = null;
                    var hedef = Dosya.Bak(y);
                    if (hedef != null && hedef.Klasor)
                        hedef = null;
                    bool betikMi = Imza.BetikUzanti.Contains(uz),
                        programMi = Imza.CalisanUzanti.Contains(uz),
                        gizliMi = hedef != null && (hedef.Gizli || GizliYerde(y, kokYol)) && !(programMi && DijitalImza.Gecerli(y));
                    if (suclu.Contains(y))
                        n = "bulunan virüsü";
                    else if (VirusAdli(Dosya.Govde(Dosya.AdAl(d))))
                        n = "MusaLLaT.exe dosyasını";
                    else if (gizliMi)
                    {
                        n =
                            betikMi ? "gizli bir betiği"
                            : programMi ? "gizli bir programı"
                            : "gizli bir dosyayı";
                        hedef.Kok = g.Kok;
                        Ekle(
                            betikMi ? Tur.Betik : Tur.VirusKopyasi,
                            Kesinlik.Guclu,
                            y,
                            "Bellek takılınca kendiliğinden çalışmaya ayarlanmış gizli dosya",
                            null,
                            hedef
                        );
                    }
                    else if (betikMi && g.Kok.Virus)
                        n = "bir betiği";
                    else if (programMi && hedef == null && g.Kok.Virus && !WindowsAraci.IsMatch(Dosya.AdAl(d)))
                        n = "artık var olmayan bir programı";
                    if (n != null)
                    {
                        Ekle(Tur.Autorun, Kesinlik.Guclu, g.Yol, "Bellek takılınca " + n + " kendiliğinden çalıştırmaya ayarlı", null, g);
                        return;
                    }
                }
            }
            catch (DosyaHatasi h)
            {
                if (AvKilidi(h))
                    Ekle(Tur.Autorun, Kesinlik.Guclu, g.Yol, "Antivirüsünüz bu otomatik çalıştırma dosyasını kilitlemiş", null, g, true);
            }
        }

        /// Dosyanın kendisi görünür olsa da gizli bir klasörün ya da Çöp Kutusu adlı bir klasörün içinde saklanıyor mu?
        static bool GizliYerde(string yol, string kok)
        {
            for (string u = Dosya.Ust(yol); u.Length > kok.Length; u = Dosya.Ust(u))
            {
                uint oz = Dosya.Oznitelik(u);
                if (oz != Dosya.Yok && (oz & 2) != 0 || Imza.CopAdi.IsMatch(Dosya.AdAl(u)))
                    return true;
            }
            return false;
        }

        static readonly Regex WindowsAraci = new Regex(
            @"^(cmd|wscript|cscript|mshta|powershell|rundll32|regsvr32|msiexec|explorer|shell32|attrib|imageres|start)\.",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
        );

        void KisayolBak(Giris g)
        {
            try
            {
                if (g.Bulutta)
                    return;
                Engel(g.Yol); // şişirilmiş kısayolun da asıl bilgisi baştadır
                var ks = Imza.KisayolCoz(Dosya.Oku(g.Yol, 256 * 1024));
                if (ks == null)
                    return;
                string m = ks.Metin,
                    govde = Dosya.Govde(g.Ad),
                    ust = Dosya.Ust(g.Yol);
                var gecen = Imza.GecenDosyalar(m).ToList();
                bool bellek = g.Kok != null && g.Kok.Bellek;
                foreach (string a in gecen)
                {
                    string ad = Dosya.AdAl(a);
                    if (
                        Dosya.Govde(ad).Equals(Imza.VirusAdi, StringComparison.OrdinalIgnoreCase)
                        || sucluAd.Contains(ad) && (bellek || suclu.Any(x => m.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0))
                    )
                    {
                        Ekle(Tur.SahteKisayol, Kesinlik.Kesin, g.Yol, "Virüsü çalıştıran kısayol", null, g);
                        return;
                    }
                }
                if (!bellek)
                    return;
                bool komut = Imza.KomutKisayolu(m),
                    es = gizliEs.ContainsKey(Dosya.Birlestir(ust, govde)) || AdsizMi(govde),
                    kilikli = Imza.KlasorKilikli(ks);
                bool betikVar = gecen.Any(x => Imza.BetikUzanti.Contains(Dosya.Uzanti(x))),
                    gezgin = m.IndexOf("explorer", StringComparison.OrdinalIgnoreCase) >= 0,
                    gizliYuk = false;
                var yuk = new List<string>();
                foreach (string a in gecen)
                {
                    string ad = Dosya.AdAl(a);
                    if (WindowsAraci.IsMatch(ad))
                        continue;
                    string y = Dosya.Birlestir(g.Kok.Yol, ad);
                    uint oz = Dosya.Oznitelik(y);
                    if (oz == Dosya.Yok || (oz & 0x10) != 0)
                        continue;
                    if ((oz & 6) != 0)
                        gizliYuk = true;
                    yuk.Add(y);
                }
                // Teknisyenlerin görünür betiğe yaptığı kısayol suç değildir. Suç olan, klasör kılığına girmek ya da gizli bir dosyayı çalıştırmaktır.
                if (komut && (es || kilikli || gizliYuk || betikVar && gezgin))
                {
                    Ekle(Tur.SahteKisayol, Kesinlik.Kesin, g.Yol, "Klasör gibi görünen, arkada komut çalıştıran sahte kısayol", null, g);
                    foreach (string y in yuk)
                    {
                        uint oz = Dosya.Oznitelik(y);
                        string uz = Dosya.Uzanti(y);
                        if ((oz & 6) != 0 || Imza.BetikUzanti.Contains(uz) || Imza.CalisanUzanti.Contains(uz))
                            Ekle(
                                Tur.Betik,
                                Kesinlik.Guclu,
                                y,
                                "Sahte kısayolun çalıştırdığı dosya",
                                null,
                                new Giris { Oz = oz, Kok = g.Kok }
                            );
                    }
                }
                else if (es)
                    Ekle(Tur.SahteKisayol, Kesinlik.Guclu, g.Yol, "Gizlenmiş dosyanın yerine konmuş kısayol", null, g);
            }
            catch (DosyaHatasi h)
            {
                if (AvKilidi(h) && g.Kok != null && g.Kok.Bellek)
                    Ekle(Tur.SahteKisayol, Kesinlik.Guclu, g.Yol, "Antivirüsünüz bu kısayolu tehdit olarak kilitlemiş", null, g, true);
            }
            catch (ArgumentException) { }
        }

        void HtmlBak(Giris g)
        {
            try
            {
                string son = Encoding.ASCII.GetString(Dosya.SondanOku(g.Yol, 64)).TrimEnd();
                // Eklenen parça bir programın tamamını yazı olarak taşır, yani uzundur. Sayfa sonradan düzenlendiyse sonda değil ortada durur.
                if (
                    (g.Boyut > 60 * 1024 || son.EndsWith("//--></SCRIPT>", StringComparison.OrdinalIgnoreCase))
                    && Imza.RamnitAyikla(Dosya.Oku(g.Yol, 20 * 1024 * 1024)) != null
                )
                {
                    s.Ramnit = true;
                    Ekle(Tur.RamnitHtml, Kesinlik.Kesin, g.Yol, "Sayfaya Ramnit virüsü eklenmiş; yalnız eklenen parça çıkarılır", null, g);
                }
            }
            catch (IOException) { }
        }

        // ============================================================ bilgisayarın kendisi
        [DllImport("kernel32", SetLastError = true)]
        static extern IntPtr OpenProcess(int e, bool m, int p);

        [DllImport("kernel32", CharSet = CharSet.Unicode)]
        static extern bool QueryFullProcessImageNameW(IntPtr h, int f, StringBuilder s, ref int n);

        [DllImport("kernel32")]
        static extern bool CloseHandle(IntPtr h);

        public static string SurecYolu(int no)
        {
            IntPtr h = OpenProcess(0x1000, false, no);
            if (h == IntPtr.Zero)
                return null;
            try
            {
                var b = new StringBuilder(2048);
                int n = b.Capacity;
                return QueryFullProcessImageNameW(h, 0, b, ref n) ? b.ToString() : null;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        void SistemeBak()
        {
            Adim("Çalışan programlar", Surecler);
            Adim("Başlangıç kayıtları", Baslangic);
            Adim("Hosts dosyası", Hosts);
            // Flaştaki virüs bilgisayarın ayarlarını bozduğunu göstermez; kanıt bilgisayarın kendisinde aranır.
            bool kanit =
                s.BilgisayarDa
                || s.Bulgular.Any(b =>
                    b.Tur == Tur.Surec || b.Tur == Tur.Hosts || b.Tur == Tur.Kalinti || b.Tur == Tur.Kayit && b.Kesinlik == Kesinlik.Kesin
                )
                || kokler.Any(k => k.Virus && !k.Bellek);
            Adim(
                "Windows ayarları",
                delegate
                {
                    Ayarlar(kanit);
                }
            );
            Adim(
                "Dosya türleri",
                delegate
                {
                    Turler(kanit);
                }
            );
        }

        void Surecler()
        {
            if (!o.SurecBak)
                return;
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    string y = SurecYolu(p.Id);
                    if (y == null)
                        continue;
                    bool su = suclu.Contains(y);
                    if (!su && Imza.BilinenAdlar.Contains(Dosya.Govde(Dosya.AdAl(y))))
                        try
                        {
                            su = Imza.KesinKanit(Imza.Incele(Dosya.Oku(y, (int)EnBuyuk))) != null;
                        }
                        catch (IOException) { }
                    if (su)
                        s.Bulgular.Add(
                            new Bulgu
                            {
                                Tur = Tur.Surec,
                                Kesinlik = Kesinlik.Kesin,
                                Yol = y,
                                SurecNo = p.Id,
                                Kanit = "Virüs şu anda çalışıyor (süreç " + p.Id + ")",
                                Secili = true,
                            }
                        );
                }
        }

        void Kayit(
            string kovan,
            string anahtar,
            string deger,
            string kanit,
            Kesinlik k,
            object yeni = null,
            RegistryValueKind tur = RegistryValueKind.String
        )
        {
            s.Bulgular.Add(
                new Bulgu
                {
                    Tur = Tur.Kayit,
                    Kesinlik = k,
                    Secili = k <= Kesinlik.Guclu,
                    Kovan = kovan,
                    Anahtar = anahtar,
                    Deger = deger,
                    DegerSil = yeni == null,
                    YeniDeger = yeni,
                    YeniTur = tur,
                    Kanit = kanit,
                    Yol = (kovan == "HKLM" ? "HKLM" : "HKCU") + "\\" + anahtar + " → " + (deger == "" ? "(varsayılan)" : deger),
                }
            );
        }

        void Baslangic()
        {
            foreach (string kv in o.Kovanlar)
            foreach (
                string a in new[]
                {
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                    @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce",
                    @"SOFTWARE\Wow6432Node\Microsoft\Windows\CurrentVersion\Run",
                }
            )
                using (var k = o.Ac(kv, a, false))
                {
                    if (k == null)
                        continue;
                    foreach (string ad in k.GetValueNames())
                    {
                        string d = Environment.ExpandEnvironmentVariables(Imza.IlkSozcuk(k.GetValue(ad) as string ?? ""));
                        if (
                            ad.Equals(Imza.VirusAdi, StringComparison.OrdinalIgnoreCase)
                            || Dosya.Govde(Dosya.AdAl(d)).Equals(Imza.VirusAdi, StringComparison.OrdinalIgnoreCase)
                            || suclu.Contains(d)
                        )
                            Kayit(kv, a, ad, "Virüs Windows açılınca kendini buradan başlatıyor", Kesinlik.Kesin);
                    }
                }
            const string w = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon";
            using (var k = o.Ac("HKLM", w, false))
            {
                string v = k == null ? null : k.GetValue("Userinit") as string;
                if (v == null)
                    return;
                foreach (string x in v.Split(',').Select(q => q.Trim()).Where(q => q.Length > 0))
                {
                    string y = Environment.ExpandEnvironmentVariables(Imza.IlkSozcuk(x));
                    if (Dosya.AdAl(y).StartsWith("userinit", StringComparison.OrdinalIgnoreCase))
                        continue;
                    // Kurum yazılımları da buraya program ekler; yalnız virüs olduğu bilinen dosyada kendiliğinden seçilir.
                    if (suclu.Contains(y))
                        Kayit(
                            "HKLM",
                            w,
                            "Userinit",
                            "Oturum açılırken virüs çalıştırılıyor: " + y,
                            Kesinlik.Guclu,
                            Path.Combine(o.WindowsKok, @"system32\userinit.exe") + ","
                        );
                    else if (s.Ramnit && (!Dosya.DosyaVar(y) || !DijitalImza.Gecerli(y)))
                        Kayit(
                            "HKLM",
                            w,
                            "Userinit",
                            "Oturum açılırken tanınmayan bir program çalıştırılıyor: " + y,
                            Kesinlik.Supheli,
                            Path.Combine(o.WindowsKok, @"system32\userinit.exe") + ","
                        );
                    else
                        continue;
                    break;
                }
            }
        }

        static int Sayi(object v)
        {
            int n;
            return v == null ? 0
                : int.TryParse(v.ToString(), out n) ? n
                : 0;
        }

        void Ayarlar(bool kanit)
        {
            // Okul ve kurum bilgisayarlarında bu yasakları yönetici de koyabilir; virüs izi yoksa yalnız bilgi verilir.
            Kesinlik k = kanit ? Kesinlik.Guclu : Kesinlik.Bilgi;
            const string pe = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer",
                ps = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System";
            foreach (string kv in o.Kovanlar)
            foreach (
                var q in new[]
                {
                    new[] { ps, "DisableTaskMgr", "Görev Yöneticisi kapatılmış" },
                    new[] { ps, "DisableRegistryTools", "Kayıt Defteri Düzenleyicisi kapatılmış" },
                    new[] { @"SOFTWARE\Policies\Microsoft\Windows\System", "DisableCMD", "Komut İstemi kapatılmış" },
                    new[] { pe, "NoFolderOptions", "Klasör Seçenekleri kapatılmış" },
                    new[] { pe, "NoRun", "Çalıştır penceresi kapatılmış" },
                    new[] { pe, "NoDrives", "Bazı sürücüler Gezgin'den gizlenmiş" },
                    new[] { pe, "NoViewOnDrive", "Bazı sürücülerin açılması yasaklanmış" },
                }
            )
                using (var a = o.Ac(kv, q[0], false))
                    if (a != null && Sayi(a.GetValue(q[1])) != 0)
                        Kayit(kv, q[0], q[1], q[2], k);
            // "Gizli dosyaları göster" seçeneğinin tutmaması bu değerlerin bozulmasındandır; her Windows'ta sabittir.
            const string gz = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced\Folder\";
            foreach (
                var q in new[]
                {
                    new[] { @"Hidden\SHOWALL", "CheckedValue", "1" },
                    new[] { @"Hidden\NOHIDDEN", "CheckedValue", "2" },
                    new[] { "SuperHidden", "UncheckedValue", "1" },
                }
            )
                using (var a = o.Ac("HKLM", gz + q[0], false))
                    if (
                        a != null
                        && a.GetValue(q[1]) != null
                        && (
                            a.GetValueKind(q[1]) != RegistryValueKind.DWord
                            || Sayi(a.GetValue(q[1])).ToString(CultureInfo.InvariantCulture) != q[2]
                        )
                    )
                        Kayit(
                            "HKLM",
                            gz + q[0],
                            q[1],
                            "\"Gizli dosyaları göster\" ayarı çalışmaz hâle getirilmiş",
                            Kesinlik.Guclu,
                            int.Parse(q[2], CultureInfo.InvariantCulture),
                            RegistryValueKind.DWord
                        );
            const string wp = @"SYSTEM\CurrentControlSet\Control\StorageDevicePolicies",
                wu = @"SYSTEM\CurrentControlSet\Services\wuauserv";
            using (var a = o.Ac("HKLM", wp, false))
                if (a != null && Sayi(a.GetValue("WriteProtect")) != 0)
                    Kayit("HKLM", wp, "WriteProtect", "Bütün USB bellekler yazmaya karşı kilitlenmiş", k);
            // Aşağıdakileri birçok kişi bilerek kapatır; bilgisayarda virüs izi yoksa söz bile edilmez.
            using (var a = o.Ac("HKLM", wu, false))
                if (a != null && a.GetValue("Start") != null)
                {
                    if (a.GetValueKind("Start") != RegistryValueKind.DWord)
                        Kayit("HKLM", wu, "Start", "Windows Update hizmetinin kaydı bozulmuş", Kesinlik.Guclu, 3, RegistryValueKind.DWord);
                    else if (kanit && Sayi(a.GetValue("Start")) == 4)
                        Kayit(
                            "HKLM",
                            wu,
                            "Start",
                            "Windows Update hizmeti kapatılmış; bilerek kapattıysanız dokunmayın",
                            Kesinlik.Bilgi,
                            3,
                            RegistryValueKind.DWord
                        );
                }
            if (!kanit)
                return;
            using (var a = o.Ac("HKLM", ps, false))
                if (a != null && a.GetValue("EnableLUA") != null && Sayi(a.GetValue("EnableLUA")) == 0)
                    Kayit("HKLM", ps, "EnableLUA", "Kullanıcı Hesabı Denetimi kapatılmış", k, 1, RegistryValueKind.DWord);
            foreach (
                string y in new[]
                {
                    @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore",
                    @"SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore",
                }
            )
                using (var a = o.Ac("HKLM", y, false))
                    if (a != null && Sayi(a.GetValue("DisableSR")) != 0)
                        Kayit("HKLM", y, "DisableSR", "Sistem Geri Yükleme kapatılmış", k);
        }

        void Hosts()
        {
            if (!Dosya.DosyaVar(o.HostsYolu))
                return;
            int n = Temizleyici
                .HostsKod.GetString(Dosya.Oku(o.HostsYolu, 64 * 1024 * 1024))
                .Split('\n')
                .Count(x => Imza.VirusunHostsSatiri(x.Trim('\r')));
            // Reklam engelleme listeleri tek tük antivirüs adresi içerebilir; virüsünki yüzden fazla satırdır.
            if (n > 0)
                s.Bulgular.Add(
                    new Bulgu
                    {
                        Tur = Tur.Hosts,
                        Kesinlik = n >= 3 ? Kesinlik.Kesin : Kesinlik.Supheli,
                        Secili = n >= 3,
                        Yol = o.HostsYolu,
                        Kanit = n + " satır antivirüs sitelerini ve Windows Update'i engelliyor",
                    }
                );
        }

        /// Virüsün hedef aldığı dosya türü kayıtlarının Windows'taki asıl değerleri. Yalnız Windows 7'den 11'e her sürümde bulunanlar.
        public static readonly string[][] TurTablosu =
        {
            new[] { ".exe", "", "exefile" },
            new[] { ".com", "", "comfile" },
            new[] { ".bat", "", "batfile" },
            new[] { ".cmd", "", "cmdfile" },
            new[] { ".lnk", "", "lnkfile" },
            new[] { ".scr", "", "scrfile" },
            new[] { ".reg", "", "regfile" },
            new[] { ".inf", "", "inffile" },
            new[] { ".ini", "", "inifile" },
            new[] { ".txt", "", "txtfile" },
            new[] { ".dll", "", "dllfile" },
            new[] { ".sys", "", "sysfile" },
            new[] { ".cpl", "", "cplfile" },
            new[] { ".msc", "", "MSCFile" },
            new[] { ".msi", "", "Msi.Package" },
            new[] { ".htm", "", "htmlfile" },
            new[] { ".html", "", "htmlfile" },
            new[] { ".url", "", "InternetShortcut" },
            new[] { ".jpg", "", "jpegfile" },
            new[] { ".jpeg", "", "jpegfile" },
            new[] { ".png", "", "pngfile" },
            new[] { ".gif", "", "giffile" },
            new[] { ".bmp", "", "Paint.Picture" },
            new[] { ".ico", "", "icofile" },
            new[] { ".ttf", "", "ttffile" },
            new[] { ".zip", "", "CompressedFolder" },
            new[] { "exefile", "", "Application" },
            new[] { @"exefile\shell\open\command", "", "\"%1\" %*" },
            new[] { @"exefile\shell\runas\command", "", "\"%1\" %*" },
            new[] { @"exefile\DefaultIcon", "", "%1" },
            new[] { @"comfile\shell\open\command", "", "\"%1\" %*" },
            new[] { @"batfile\shell\open\command", "", "\"%1\" %*" },
            new[] { @"cmdfile\shell\open\command", "", "\"%1\" %*" },
            new[] { @"scrfile\shell\open\command", "", "\"%1\" /S" },
            new[] { "lnkfile", "", "Shortcut" }, // "IsShortcut" değeri yok sayılır: kısayol okunu kaldıranlar onu bilerek siler
            new[] { @"lnkfile\CLSID", "", "{00021401-0000-0000-C000-000000000046}" },
            new[] { @"lnkfile\shellex\IconHandler", "", "{00021401-0000-0000-C000-000000000046}" },
            new[] { @".lnk\ShellEx\{000214F9-0000-0000-C000-000000000046}", "", "{00021401-0000-0000-C000-000000000046}" },
            new[] { "Folder", "", "Folder" },
            new[] { "Directory", "", "File Folder" },
        };
        static readonly HashSet<string> Calistiran = new HashSet<string>
        {
            @"exefile\shell\open\command",
            @"exefile\shell\runas\command",
            @"comfile\shell\open\command",
            @"batfile\shell\open\command",
            @"cmdfile\shell\open\command",
            ".exe",
        };

        // Bu türlerin varsayılan değeri her Windows sürümünde doludur; .ini gibi ötekilerde boş olması olağandır.
        static readonly HashSet<string> Cekirdek = new HashSet<string>
        {
            ".exe",
            ".com",
            ".bat",
            ".cmd",
            ".lnk",
            ".scr",
            ".reg",
            ".msi",
            ".dll",
            "lnkfile",
        };

        void Turler(bool kanit)
        {
            const string kok = @"SOFTWARE\Classes\";
            var eksik = new List<string[]>();
            using (var kk = o.Ac("HKLM", @"SOFTWARE\Classes", false))
                if (kk == null)
                    return;
            foreach (var t in TurTablosu)
                using (var a = o.Ac("HKLM", kok + t[0], false))
                {
                    string v = a == null ? null : a.GetValue(t[1], null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    if (a == null || v == null && Cekirdek.Contains(t[0]))
                        eksik.Add(t);
                    else if (Calistiran.Contains(t[0]) && !t[2].Equals(v, StringComparison.OrdinalIgnoreCase))
                        Kayit("HKLM", kok + t[0], t[1], "Programların açılış komutu değiştirilmiş", Kesinlik.Guclu, t[2]);
                }
            // Virüs yüzlerce türü birden siler. Tek tük eksik, Windows'un yeni bir sürümünde kaldırılmış bir tür de olabilir.
            Kesinlik kes =
                kanit || eksik.Count >= 5 || eksik.Any(t => Calistiran.Contains(t[0]) || t[0] == ".lnk") ? Kesinlik.Guclu : Kesinlik.Bilgi;
            foreach (var t in eksik)
                Kayit("HKLM", kok + t[0], t[1], "Dosya türü kaydı silinmiş: bu türdeki dosyalar açılmaz", kes, t[2]);
            foreach (string kv in o.Kovanlar.Skip(1))
            foreach (string x in new[] { ".exe", @"exefile\shell\open\command" })
                using (var a = o.Ac(kv, kok + x, false))
                {
                    string v = a == null ? null : a.GetValue("") as string;
                    if (v == null)
                        continue;
                    string asil = x == ".exe" ? "exefile" : "\"%1\" %*";
                    if (!v.Equals(asil, StringComparison.OrdinalIgnoreCase))
                        Kayit(kv, kok + x, "", "Program açılışı bu kullanıcı için kaçırılmış: " + v, Kesinlik.Guclu, asil);
                }
        }
    }
}

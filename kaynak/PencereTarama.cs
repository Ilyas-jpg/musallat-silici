using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MusallatSilici
{
    /// Tarama, bulgu listesi, temizlik ve sonucu.
    partial class Pencere
    {
        TaramaSonucu son;
        readonly List<Satir> gruplar = new List<Satir>();

        void TaramaBaslat()
        {
            if (secili.Count == 0)
                return;
            bool gz = mod == Mod.Gizli;
            kapatmaNotu = "Tarama sürüyor. Henüz hiçbir dosya değişmedi.";
            var ip = Basla(gz ? "Gizlenen Dosyalar Aranıyor" : "Taranıyor", "dosyaya bakıldı", "virüs dosyası", "gizlenmiş öge");
            harita.Sifirla();
            int kirmizi = 0;
            var t = new Tarayici(o, secili.ToList())
            {
                Iptal = ip,
                SistemDahil = !gz,
                GizliKipi = gz,
            };
            t.Ilerledi = delegate(string yol, int dosya, int virus, int gizlenen)
            {
                anYol = yol;
                Interlocked.Add(ref nBir, dosya);
                if (virus > 0)
                    Interlocked.Add(ref nIki, virus);
                if (gizlenen > 0)
                    Interlocked.Add(ref nUc, gizlenen);
                harita.Ekle(
                    dosya,
                    virus > 0 ? Harita.Virus
                        : gizlenen > 0 ? Harita.Gizli
                        : Harita.Temiz
                );
                if (virus > 0 && Interlocked.Exchange(ref kirmizi, 1) == 0)
                    W.Dispatcher.BeginInvoke(
                        new Action(
                            delegate
                            {
                                if (mesgul)
                                    Durum(Kirmizi, "Virüs bulundu. Tarama bitene kadar belleği çıkarmayın.");
                            }
                        )
                    );
            };
            Arkada(
                t.Tara,
                delegate(TaramaSonucu s)
                {
                    IsBitti();
                    son = s;
                    BulguGoster();
                },
                Hata
            );
        }

        CancellationToken Basla(string baslik, string a1, string a2, string a3)
        {
            IseBasla(baslik, a1, a2, a3);
            return iptal.Token;
        }

        // ============================================================ bulgular
        void GrupEkle(string ad, string alt, List<Bulgu> l, bool secilir = true)
        {
            if (l.Count == 0)
                return;
            var g = new Satir
            {
                Grup = true,
                Ad = S(l.Count) + " " + ad,
                Alt = alt,
                Secilebilir = secilir,
                Degisti = DugmeTazele,
            };
            foreach (var b in l)
                g.Cocuk.Add(Satir.Tekil(b, g, DugmeTazele));
            gruplar.Add(g);
        }

        internal void BulguGoster()
        {
            bool gz = mod == Mod.Gizli;
            List<Bulgu> virus = new List<Bulgu>(),
                kilitli = new List<Bulgu>(),
                gizli = new List<Bulgu>(),
                ayar = new List<Bulgu>(),
                supheli = new List<Bulgu>(),
                belki = new List<Bulgu>(),
                bilgi = new List<Bulgu>(),
                sifre = new List<Bulgu>();
            foreach (var x in son.Bulgular)
            {
                bool kesin = x.Kesinlik <= Kesinlik.Guclu;
                if (TaramaSonucu.Gizleme(x.Tur))
                    (kesin && x.Tur != Tur.SaltOkunur ? gizli : belki).Add(x);
                else if (TaramaSonucu.Zararli(x.Tur))
                    (
                        !kesin ? supheli
                        : x.Kilitli ? kilitli
                        : virus
                    ).Add(x);
                else if (x.Tur == Tur.SifreliSuphesi)
                    sifre.Add(x);
                else
                    (kesin ? ayar : bilgi).Add(x);
            }
            int v = virus.Count + kilitli.Count;
            // Bu sayfa yalnız gizlenenleri açar. Virüs de görüldüyse söylenir ama buradan dokunulmaz.
            if (gz)
            {
                foreach (var x in son.Bulgular)
                    if (!TaramaSonucu.Gizleme(x.Tur))
                        x.Secili = false;
                virus.Clear();
                kilitli.Clear();
                ayar.Clear();
                supheli.Clear();
                bilgi.Clear();
                sifre.Clear();
            }

            gruplar.Clear();
            GrupEkle("Gizlenmiş Dosya ve Klasör", "Sizin dosyalarınız. Yeniden görünür yapılacak, hiçbiri silinmeyecek.", gizli);
            GrupEkle("Virüs Dosyası", "Karantinaya alınacak: çalışamaz hâle getirilip saklanır, istenirse geri konur.", virus);
            GrupEkle(
                "Kilitli Virüs Dosyası",
                "Antivirüsünüz de virüs olarak tanıyıp kilitlemiş. Okunamadığı için yedeği alınamaz, doğrudan silinir.",
                kilitli
            );
            GrupEkle("Bozulmuş Windows Ayarı", "Windows'un kendi değerlerine döndürülecek.", ayar);
            GrupEkle("Şüpheli Dosya", "Virüs olduğu kesin değil. Tanımıyorsanız işaretleyin.", supheli);
            GrupEkle(
                "Gizli ya da Salt Okunur Öge",
                "Bunları kendiniz gizlemiş olabilirsiniz. Görünür olsun istediklerinizi işaretleyin.",
                belki
            );
            GrupEkle(
                "Kısıtlanmış Windows Ayarı",
                "Virüs izi yok; bilgisayarın yöneticisi koymuş olabilir. Kaldırmak isterseniz işaretleyin.",
                bilgi
            );
            GrupEkle(
                "Açılmayan Belge",
                "İçeriği gerçekten şifreli ya da parolalı. MusaLLaT dosya şifrelemez; bu başka bir virüsün işi olabilir. Bu dosyaları silmeyin.",
                sifre,
                false
            );
            if (gruplar.Count == 0)
            {
                BulguYok(gz, v);
                return;
            }

            Durum(
                v > 0 ? Kirmizi
                    : gizli.Count > 0 || supheli.Count > 0 || !son.Eksiksiz ? Mavi
                    : Yesil,
                v > 0 ? "Virüs bulundu. Temizlenmeden bu belleği başka bilgisayara takmayın."
                    : gizli.Count > 0 ? "Virüs görülmedi ama dosyalar gizlenmiş. Tek düğmeyle geri gelir."
                    : !son.Eksiksiz ? "Her yere bakılamadı; bu sonuç temiz demek değildir."
                    : "MusaLLaT ve benzeri bellek virüsü bulunamadı."
            );
            Y("BulguBaslik").Text =
                !gz && v > 0 && gizli.Count > 0 ? S(v) + " Virüs Dosyası, " + S(gizli.Count) + " Gizlenmiş Öge"
                : !gz && v > 0 ? S(v) + " Virüs Dosyası Bulundu"
                : gizli.Count > 0 ? S(gizli.Count) + " Gizlenmiş Dosya ve Klasör Bulundu"
                : ayar.Count > 0 ? S(ayar.Count) + " Windows Ayarı Bozulmuş"
                : supheli.Count > 0 ? "Kesin Virüs Yok, Şüpheli Dosya Var"
                : "Virüs Bulunamadı, Göz Atmanız Gerekenler Var";
            Y("BulguAciklama").Text =
                (
                    gz && v > 0
                        ? "Bu bellekte "
                            + S(v)
                            + " virüs dosyası da var. Önce Tara ve Temizle sayfasından temizleyin; yoksa dosyalar yeniden gizlenir. "
                        : ""
                ) + BakisNotu();
            Al<CheckBox>("AsiKutu").Visibility = gz || v == 0 && son.Bellekler.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            foreach (var g in gruplar)
                g.Acik = gruplar.Count == 1;
            DugmeTazele();
            ListeCiz();
            Goster("SBulgu");
        }

        /// Neye, ne kadar sürede bakıldığı ve neye bakılamadığı.
        string BakisNotu()
        {
            var n = new List<string>();
            if (son.Iptal)
                n.Add("Tarama yarıda kesildi, liste eksik olabilir.");
            foreach (var k in son.Acilamayan)
                n.Add(k.Yol + " " + Kucuk(k.Acilamadi) + ".");
            if (son.BellekteOkunamayan > 0)
                n.Add("Bellekteki " + S(son.BellekteOkunamayan) + " program dosyası okunamadı.");
            if (son.BellekteKapali > 0)
                n.Add("Bellekteki " + S(son.BellekteKapali) + " klasör açılamadı.");
            if (son.BulasmaTarihi != null)
                n.Add("Virüs bu bilgisayara " + son.BulasmaTarihi.Value.ToString("d MMMM yyyy", Tr) + " günü bulaşmış.");
            if (son.BilgisayarDa)
                n.Add("Bilgisayara da yerleştiği için belge klasörleriniz de tarandı.");
            if (son.Ramnit)
                n.Add(RamnitNotu);
            n.Add(S(son.DosyaSayisi) + " dosyaya " + Sure(son.Sure) + " içinde bakıldı.");
            return string.Join(" ", n);
        }

        const string RamnitNotu =
            "Ramnit virüsü de görüldü; o, programların içine girer. Temizlikten sonra antivirüsünüzle tam tarama yapın.";

        static string Kucuk(string s)
        {
            return string.IsNullOrEmpty(s) ? "açılamadı" : char.ToLower(s[0], Tr) + s.Substring(1).TrimEnd('.');
        }

        /// Liste boş: gerçekten bir şey yok mu, yoksa bakılamayan yer mi var?
        void BulguYok(bool gz, int virus)
        {
            StackPanel p;
            Action yeni = delegate
                {
                    Gec(mod);
                },
                ara = delegate
                {
                    Git("GKurtar", Mod.Kurtar);
                };
            if (virus > 0)
            {
                SonucAc(
                    Kirmizi,
                    "Virüs bulundu. Temizlenmeden bu belleği başka bilgisayara takmayın.",
                    "Gizlenmiş Dosya Yok, Ama Virüs Var",
                    "Bellekte " + S(virus) + " virüs dosyası görüldü."
                );
                SonucDugmeler(
                    "Virüsü Temizle",
                    delegate
                    {
                        Git("GTara", Mod.Tara);
                        TaramaBaslat();
                    },
                    "Yeni Tarama",
                    yeni
                );
                return;
            }
            if (!son.Eksiksiz)
            {
                bool hicbiri = !son.Iptal && son.DosyaSayisi == 0 && son.Acilamayan.Count > 0;
                p = SonucAc(
                    Mavi,
                    "Her yere bakılamadı; bu sonuç temiz demek değildir.",
                    son.Iptal ? "Tarama Yarıda Kesildi"
                        : hicbiri ? "Sürücü Açılamadı"
                        : "Her Yere Bakılamadı",
                    son.Iptal ? "Bakılan yerlerde virüs görülmedi ama tarama bitmedi." : ""
                );
                foreach (var k in son.Acilamayan)
                    Metin(p, k.Yol + "  " + Kucuk(k.Acilamadi), true);
                if (son.Acilamayan.Count > 0)
                    Metin(
                        p,
                        "Windows belleği biçimlendirmek isterse kabul etmeyin. Önce Silinenleri Ara düğmesiyle dosyalarınızı alın.",
                        false
                    );
                if (son.BellekteOkunamayan > 0)
                    Metin(
                        p,
                        "Bellekteki "
                            + S(son.BellekteOkunamayan)
                            + " program dosyası okunamadı. Antivirüsünüz kilitlemiş ya da bellek arızalanmış olabilir.",
                        true
                    );
                if (son.BellekteKapali > 0)
                    Metin(
                        p,
                        "Bellekteki "
                            + S(son.BellekteKapali)
                            + " klasör açılamadı; içlerinde virüs olup olmadığı bilinmiyor."
                            + (o.Yonetici ? "" : " Programı yönetici olarak açıp yeniden deneyin."),
                        true
                    );
                if (son.DosyaSayisi > 0)
                    Metin(p, S(son.DosyaSayisi) + " dosyaya bakıldı.", false);
                SonucDugmeler("Yeniden Tara", yeni, son.Acilamayan.Count > 0 ? "Silinenleri Ara" : null, ara);
                return;
            }
            p = SonucAc(
                Yesil,
                "MusaLLaT ve benzeri bellek virüsü bulunamadı.",
                gz ? "Gizlenmiş Dosya Yok" : "Virüs Bulunamadı",
                gz
                    ? "Aradığınız dosyalar burada da yoksa silinmiş olabilir; Silinenleri Kurtar sayfası onları diskten arar."
                    : "MusaLLaT ve benzeri bellek virüslerine, gizlenmiş dosyalara ve bozulmuş Windows ayarlarına bakıldı. Bu program antivirüsün yerini tutmaz; antivirüsünüz açık kalsın."
            );
            SatirEkle(p, son.DosyaSayisi, "dosyaya " + Sure(son.Sure) + " içinde bakıldı");
            if (son.OkunamayanKlasor > 0)
                Metin(
                    p,
                    S(son.OkunamayanKlasor)
                        + " klasör Windows tarafından korunduğu için açılamadı"
                        + (o.Yonetici ? "." : "; yönetici olarak açarsanız onlara da bakılır."),
                    false
                );
            Kisalt(p, son.Notlar, 8, false);
            SonucDugmeler("Yeni Tarama", yeni, "Silinenleri Ara", ara, !gz && son.Bellekler.Count > 0 ? "Belleği Aşıla" : null, AsiYap);
        }

        void ListeCiz()
        {
            var l = new List<Satir>();
            foreach (var g in gruplar)
            {
                l.Add(g);
                if (g.Acik)
                    l.AddRange(g.Cocuk);
            }
            var lb = Al<ListBox>("Liste");
            var sv = Bul<ScrollViewer>(lb);
            double y = sv == null ? 0 : sv.VerticalOffset;
            lb.ItemsSource = l;
            if (sv != null)
                sv.ScrollToVerticalOffset(y);
        }

        static T Bul<T>(DependencyObject d)
            where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                var r = c as T ?? Bul<T>(c);
                if (r != null)
                    return r;
            }
            return null;
        }

        void DugmeTazele()
        {
            bool virus = false,
                gizli = false,
                ayar = false;
            foreach (var b in son.Bulgular)
                if (b.Secili)
                {
                    if (TaramaSonucu.Gizleme(b.Tur))
                        gizli = true;
                    else if (TaramaSonucu.Zararli(b.Tur))
                        virus = true;
                    else
                        ayar = true;
                }
            D("Temizle").IsEnabled = virus || gizli || ayar;
            D("Temizle").Content =
                virus && gizli ? "Temizle ve Dosyaları Göster"
                : virus ? "Temizle"
                : gizli && ayar ? "Göster ve Onar"
                : gizli ? "Görünür Yap"
                : ayar ? "Ayarları Onar"
                : "Temizle";
        }

        // ============================================================ temizlik
        void TemizlikBaslat()
        {
            bool gz = mod == Mod.Gizli,
                asi = !gz && Al<CheckBox>("AsiKutu").IsVisible && Al<CheckBox>("AsiKutu").IsChecked == true;
            var s = son.Bulgular.Where(b => b.Secili).ToList();
            if (s.Count == 0)
                return;
            kapatmaNotu = "Temizlik sürüyor. Şimdi kapatılırsa yarım kalır; yapılan kısım Yapılanı Geri Al sayfasında durur.";
            var tarama = son;
            var ip = Basla(
                gz ? "Dosyalar Görünür Yapılıyor" : "Temizleniyor",
                "işlem tamamlandı",
                gz ? "" : "virüs dosyası",
                "gizlenmiş öge"
            );
            int asiSayi = 0;
            long sonHarita = 0;
            Arkada(
                delegate
                {
                    var t = new Temizleyici(o) { Iptal = ip };
                    t.Ilerledi = delegate(int i, int n, Bulgu b)
                    {
                        anYol = b.Yol;
                        Interlocked.Exchange(ref nBir, i);
                        if (TaramaSonucu.Gizleme(b.Tur))
                            nUc++;
                        else if (TaramaSonucu.Zararli(b.Tur))
                            nIki++;
                        long simdi = Environment.TickCount;
                        if (i == n || Math.Abs(simdi - sonHarita) > 60)
                        {
                            sonHarita = simdi;
                            harita.Iyilestir((double)i / n);
                        }
                    };
                    TemizlikSonucu r;
                    try
                    {
                        r = t.Temizle(s, tarama.Birimler);
                        if (asi && !ip.IsCancellationRequested)
                            asiSayi = t.Asila(tarama.Bellekler, true);
                    }
                    finally
                    {
                        t.Bitir();
                    }
                    if (ip.IsCancellationRequested)
                        return r;
                    W.Dispatcher.BeginInvoke(
                        new Action(
                            delegate
                            {
                                if (mesgul)
                                    Y("IsBaslik").Text = "Yeniden Bakılıyor";
                            }
                        )
                    );
                    var d = new Tarayici(o, tarama.Kokler)
                    {
                        Iptal = ip,
                        SistemDahil = !gz,
                        GizliKipi = gz,
                    };
                    d.Ilerledi = delegate(string yol, int a, int b, int c)
                    {
                        anYol = yol;
                    };
                    r.Dogrulama = d.Tara();
                    return r;
                },
                delegate(TemizlikSonucu r)
                {
                    IsBitti();
                    TemizlikGoster(r, asiSayi, gz);
                },
                Hata
            );
        }

        internal void TemizlikGoster(TemizlikSonucu r, int asi, bool gz)
        {
            // İşareti kullanıcının kaldırdığı ögeler "kaldı" sayılmaz; bilerek bırakılmıştır.
            var birakilan = new HashSet<string>(
                son == null ? new string[0] : son.Bulgular.Where(b => !b.Secili).Select(b => b.Tur + "|" + b.Yol),
                StringComparer.OrdinalIgnoreCase
            );
            var kalan =
                r.Dogrulama == null
                    ? new List<string>()
                    : r
                        .Dogrulama.Bulgular.Where(b =>
                            b.Secili && (!gz || TaramaSonucu.Gizleme(b.Tur)) && !birakilan.Contains(b.Tur + "|" + b.Yol)
                        )
                        .Select(b => "Kaldı: " + b.Yol)
                        .ToList();
            bool bakildi = r.Dogrulama != null && r.Dogrulama.Eksiksiz,
                ok = r.Kusursuz && kalan.Count == 0 && bakildi;
            int virus = r.Karantinada + r.AvSilinen + r.BaskasiKaldirdi + r.Surec + r.Html,
                dosya = r.Gorunur + r.Tasinan;
            bool virusDuruyor = gz && r.Dogrulama != null && r.Dogrulama.VirusVar;
            string oldu = virus > 0 && dosya > 0 ? "Virüs Temizlendi, Dosyalar Geri Geldi"
                : virus > 0 ? "Virüs Temizlendi"
                : dosya > 0 ? "Dosyalarınız Geri Geldi"
                : r.Ayar + r.HostsSatiri > 0 ? "Windows Ayarları Onarıldı"
                : "Yapılacak Bir Şey Kalmamış",
                baslik,
                durum,
                aciklama = "Yapılan her şey kayıtlı; Yapılanı Geri Al sayfasından eski hâline döndürülebilir.",
                renk = Kirmizi;
            if (r.YazmaKilitli.Count > 0)
            {
                baslik = "Bellek Yazmaya Karşı Kilitli";
                durum = "Bellekteki dosyalara dokunulamadı.";
                aciklama =
                    "Belleğin yanında küçük bir kilit anahtarı varsa açıp yeniden deneyin. Anahtar yoksa bellek arızalanıyor olabilir; dosyalarınızı bilgisayara kopyalayıp belleği değiştirin.";
            }
            else if (r.Iptal)
            {
                baslik = "Temizlik Yarıda Kesildi";
                durum = "Bazı ögeler kaldı. Yeniden tarayın.";
            }
            else if (r.Hatalar.Count > 0 || kalan.Count > 0 || r.Atlanan > 0)
            {
                baslik = "Bitti, " + S(Math.Max(kalan.Count, r.Hatalar.Count + r.Atlanan)) + " Öge Kaldı";
                durum = "Bazı ögeler kaldı, listeye bakın.";
            }
            else if (!bakildi)
            {
                baslik = "Bitti, Ama Doğrulanamadı";
                durum = "Yeniden bakılırken bir engel çıktı.";
                renk = Mavi;
            }
            else if (r.YoneticiGerek > 0)
            {
                baslik = oldu;
                durum = "Bu bilgisayardaki " + S(r.YoneticiGerek) + " öge için yönetici izni gerekiyor.";
                renk = Mavi;
            }
            else if (virusDuruyor)
            {
                baslik = oldu + ", Ama Virüs Duruyor";
                durum = "Virüs hâlâ bu bellekte. Temizlenmezse dosyalar yeniden gizlenir.";
            }
            else
            {
                baslik = oldu;
                durum = gz || virus == 0 ? "Yeniden bakılarak doğrulandı." : "Temizlendi ve yeniden taranarak doğrulandı.";
                renk = Yesil;
            }
            if (r.YenidenBaslat)
                aciklama = "Değişikliklerin tamamı için bilgisayarı yeniden başlatın. " + aciklama;

            var p = SonucAc(renk, durum, baslik, aciklama);
            SatirEkle(p, r.Gorunur, "dosya ve klasör yeniden görünür oldu");
            SatirEkle(p, r.Tasinan, "öge saklandığı klasörden çıkarıldı");
            SatirEkle(p, r.Karantinada, "dosya karantinaya alındı");
            SatirEkle(p, r.AvSilinen, "kilitli virüs dosyası silindi");
            SatirEkle(p, r.BaskasiKaldirdi, "dosyayı antivirüsünüz bizden önce kaldırdı");
            SatirEkle(p, r.Html, "web sayfasından virüs parçası çıkarıldı");
            SatirEkle(p, r.Surec, "çalışan virüs durduruldu");
            SatirEkle(p, r.Ayar, "Windows ayarı onarıldı");
            SatirEkle(p, r.HostsSatiri, "engellenen antivirüs ve güncelleme adresi açıldı");
            SatirEkle(p, asi, "noktaya aşı kondu; virüs bilinen adlarıyla buralara yerleşemez");
            SatirEkle(p, r.AcilistaSilinecek, "dosya bilgisayar yeniden başlarken silinecek");
            if (r.GizliBirakilan > 0)
                Metin(
                    p,
                    S(r.GizliBirakilan)
                        + " gizli program ya da betik, seçilmediği için gizli bırakıldı. Tanımıyorsanız yeniden tarayıp işaretleyin.",
                    false
                );
            if (r.DenetimliKlasor)
                Metin(
                    p,
                    "Windows'un \"Denetimli klasör erişimi\" koruması bu programı engelledi. Windows Güvenliği, Virüs ve tehdit koruması, Fidye yazılımı koruması bölümünden programa izin verip yeniden deneyin.",
                    true
                );
            if (r.YoneticiGerek > 0)
                Metin(p, S(r.YoneticiGerek) + " öge yönetici izni istiyor. Programı yönetici olarak açıp yeniden tarayın.", true);
            Kisalt(p, r.Hatalar, 30, true);
            Kisalt(p, kalan, 30, true);
            if (r.Dogrulama != null)
                foreach (var k in r.Dogrulama.Acilamayan)
                    Metin(p, k.Yol + "  " + Kucuk(k.Acilamadi), true);
            if (son != null && son.Ramnit)
                Metin(p, RamnitNotu, false);

            string ac = son == null ? null : son.Bellekler.FirstOrDefault() ?? son.Kokler.FirstOrDefault();
            Action yeni = delegate
            {
                Gec(mod);
            };
            if (virusDuruyor)
                SonucDugmeler(
                    "Virüsü Temizle",
                    delegate
                    {
                        Git("GTara", Mod.Tara);
                        TaramaBaslat();
                    },
                    ac != null ? "Dosyalarımı Aç" : null,
                    delegate
                    {
                        KlasoruAc(ac);
                    }
                );
            else if (r.YoneticiGerek > 0)
                SonucDugmeler(
                    "Yönetici Olarak Aç",
                    YoneticiAc,
                    ac != null ? "Dosyalarımı Aç" : null,
                    delegate
                    {
                        KlasoruAc(ac);
                    },
                    "Yeni Tarama",
                    yeni
                );
            else if (!ok)
                SonucDugmeler(
                    "Yeniden Tara",
                    yeni,
                    ac != null ? "Dosyalarımı Aç" : null,
                    delegate
                    {
                        KlasoruAc(ac);
                    }
                );
            else
                SonucDugmeler(
                    ac != null ? "Dosyalarımı Aç" : "Yeni Tarama",
                    delegate
                    {
                        if (ac != null)
                            KlasoruAc(ac);
                        else
                            yeni();
                    },
                    "Silinenleri de Ara",
                    delegate
                    {
                        Git("GKurtar", Mod.Kurtar);
                    },
                    ac != null ? "Yeni Tarama" : null,
                    yeni
                );
        }

        void AsiYap()
        {
            var yer = son.Bellekler.ToList();
            D("Sonuc3").IsEnabled = false;
            Arkada(
                delegate
                {
                    var t = new Temizleyici(o);
                    try
                    {
                        return t.Asila(yer, true);
                    }
                    finally
                    {
                        t.Bitir();
                    }
                },
                delegate(int n)
                {
                    D("Sonuc3").IsEnabled = true;
                    if (!Acik("SSonuc"))
                        return;
                    var p = Al<StackPanel>("SonucSatirlar");
                    p.Children.Clear();
                    if (n > 0)
                        SatirEkle(p, n, "noktaya aşı kondu; virüs bilinen adlarıyla buralara yerleşemez");
                    else
                        Metin(p, "Yeni aşı konmadı: bellek zaten aşılı ya da yazmaya karşı kilitli.", false);
                    SonucDugme(2, null, null);
                },
                delegate(Exception e)
                {
                    D("Sonuc3").IsEnabled = true;
                    Metin(Al<StackPanel>("SonucSatirlar"), "Aşı konamadı: " + e.Message, true);
                }
            );
        }

        void RaporKaydet()
        {
            var d = new Microsoft.Win32.SaveFileDialog
            {
                FileName = "Musallat Silici Raporu " + DateTime.Now.ToString("yyyy-MM-dd HH.mm", CultureInfo.InvariantCulture) + ".txt",
                Filter = "Metin dosyası|*.txt",
            };
            if (d.ShowDialog(W) != true)
                return;
            var s = new StringBuilder(
                "MUSALLAT SİLİCİ TARAMA RAPORU\r\n"
                    + DateTime.Now.ToString("d MMMM yyyy HH:mm", Tr)
                    + "\r\nBakılan yer: "
                    + string.Join(", ", son.Kokler)
                    + "\r\n"
                    + S(son.DosyaSayisi)
                    + " dosya, "
                    + S(son.KlasorSayisi)
                    + " klasör\r\n"
            );
            foreach (var k in son.Acilamayan)
                s.Append("Bakılamadı: " + k.Yol + "  " + k.Acilamadi + "\r\n");
            foreach (string n in son.Notlar)
                s.Append("Not: " + n + "\r\n");
            foreach (var g in gruplar)
            {
                s.Append("\r\n" + g.Ad + "\r\n");
                foreach (var c in g.Cocuk)
                    s.Append("  " + c.Ad + "\r\n      " + c.Alt + (c.B.Sha256 != null ? "\r\n      SHA-256 " + c.B.Sha256 : "") + "\r\n");
            }
            try
            {
                File.WriteAllText(d.FileName, s.ToString(), new UTF8Encoding(true));
            }
            catch (Exception e)
            {
                MessageBox.Show(W, "Liste kaydedilemedi: " + e.Message, Adi, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
    }
}

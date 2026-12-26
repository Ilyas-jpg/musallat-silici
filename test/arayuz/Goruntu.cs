using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MusallatSilici
{
    /// Pencerenin denemede kullanılan arka kapısı; dağıtılan programda yoktur.
    partial class Pencere
    {
        internal Harita HaritaAl
        {
            get { return harita; }
        }
        internal bool Mesgul
        {
            get { return mesgul; }
        }

        internal string Yazi(string ad)
        {
            return Y(ad).Text;
        }

        internal string DugmeYazi(string ad)
        {
            return D(ad).Visibility == Visibility.Visible ? D(ad).Content as string : null;
        }

        internal void HedefVer(string yol)
        {
            hedef = yol;
            hedefElle = true;
            KurtarCiz();
        }

        internal bool? Isaretli(string kutu)
        {
            return Al<System.Windows.Controls.CheckBox>(kutu).IsChecked;
        }

        internal void Kaynak(int i)
        {
            ((System.Windows.Controls.Primitives.ToggleButton)Al<System.Windows.Controls.WrapPanel>("KSuruculer").Children[i]).RaiseEvent(
                new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)
            );
        }

        internal void Mod_(string dugme)
        {
            Al<System.Windows.Controls.RadioButton>(dugme).IsChecked = true;
        }

        internal void Bas(string dugme)
        {
            D(dugme).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }

        internal void Dene(TaramaSonucu s)
        {
            son = s;
            BulguGoster();
        }

        internal void Sec(string yol)
        {
            secili.Clear();
            ekKlasor.Add(yol);
            secili.Add(yol);
            SurucuCiz();
        }

        internal void Ac(int g)
        {
            gruplar[g].Acik = true;
            ListeCiz();
        }

        internal List<Satir> Gruplar
        {
            get { return gruplar; }
        }

        internal string SonucMetni()
        {
            return string.Join(" / ", Metinler(Al<System.Windows.Controls.StackPanel>("SonucSatirlar")));
        }

        static IEnumerable<string> Metinler(System.Windows.Controls.Panel p)
        {
            foreach (var c in p.Children)
            {
                var t = c as System.Windows.Controls.TextBlock;
                if (t != null)
                    yield return t.Text;
                var q = c as System.Windows.Controls.Panel;
                if (q != null)
                    yield return string.Join(" ", Metinler(q));
            }
        }

        internal void IsOrnegi(string yol, long a, int b, int c)
        {
            IseBasla("Taranıyor", "dosyaya bakıldı", "virüs dosyası", "gizlenmiş öge");
            saat.Stop();
            anYol = yol;
            nBir = a;
            nIki = b;
            nUc = c;
            Tazele();
            if (b > 0 && !ornekKirmizi)
                Durum(Kirmizi, "Virüs bulundu. Tarama bitene kadar belleği çıkarmayın.");
            ornekKirmizi = b > 0;
        }

        bool ornekKirmizi;

        internal void TemizlikOrnegi(string yol, int a, int b, int c, double oran)
        {
            if (Yazi("IsBaslik") != "Temizleniyor")
                IseBasla("Temizleniyor", "işlem tamamlandı", "virüs dosyası", "gizlenmiş öge");
            saat.Stop();
            anYol = yol;
            nBir = a;
            nIki = b;
            nUc = c;
            harita.Iyilestir(oran);
            Tazele();
        }

        internal void IsOrnegiBitti()
        {
            mesgul = false;
            Kilitle(true);
        }

        internal string SonOturum()
        {
            var l = Temizleyici.Oturumlar(o.KarantinaBul());
            return l.Count == 0 ? null : l[0].Klasor;
        }

        /// Ekranda görünen ama pencerenin dışına taşan düğme ve yazılar.
        internal List<string> Tasanlar()
        {
            var l = new List<string>();
            var kok = (FrameworkElement)W.Content;
            var alan = new Rect(0, 0, kok.ActualWidth, kok.ActualHeight);
            foreach (
                string ad in new[]
                {
                    "Basla",
                    "KlasorEkle",
                    "Durdur",
                    "Temizle",
                    "Vazgec",
                    "RaporDugme",
                    "Sonuc1",
                    "Sonuc2",
                    "Sonuc3",
                    "HedefSec",
                    "KBasla",
                    "AsiKutu",
                    "DerinKutu",
                    "HepsiKutu",
                    "YanDurum",
                    "YoneticiDugme",
                    "GGeri",
                    "KNot",
                    "SecNot",
                }
            )
            {
                var e = Al<FrameworkElement>(ad);
                if (!e.IsVisible || e.ActualWidth < 1)
                    continue;
                var r = e.TransformToAncestor(kok).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
                if (r.Left < -0.5 || r.Top < -0.5 || r.Right > alan.Right + 0.5 || r.Bottom > alan.Bottom + 0.5)
                    l.Add(ad + " " + r);
            }
            return l;
        }
    }

    /// Kullanım: goruntu.exe suruculer <çıktı>                         gerçek sürücü kartlarını yazar
    ///           goruntu.exe sayfa <çıktı> <genişlik> <yükseklik> [kat] her sayfayı ekran dışında çizip PNG'ye kaydeder; kat 2 ise iki kat çözünürlükte
    ///           goruntu.exe akis <kök> <GTara|GGizli> [geri]           pencerenin gerçek düğmeleriyle uçtan uca akış
    ///           goruntu.exe kurtar <çıktı> <imaj> <hedef> [ms]         kurtarma sayfasının gerçek düğmeleriyle akış; ms verilirse o kadar sonra Durdur
    ///           goruntu.exe film <çıktı>                               tanıtım için tarama ve temizliği kare kare kaydeder (örnek verilerle)
    ///           goruntu.exe donma <kök>                                 büyük listede arayüzün en uzun takılmasını ölçer
    static class Goruntu
    {
        static void Bekle(int ms)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += delegate
            {
                t.Stop();
                f.Continue = false;
            };
            t.Start();
            Dispatcher.PushFrame(f);
        }

        static void IsiBekle(Pencere p)
        {
            Bekle(60);
            while (p.Mesgul)
                Bekle(40);
            Bekle(350);
        }

        static Pencere Ac(Ortam o, double g, double y)
        {
            var p = new Pencere(o);
            p.W.Left = -9000;
            p.W.Top = 0;
            p.W.WindowStartupLocation = WindowStartupLocation.Manual;
            p.W.ShowInTaskbar = false;
            p.W.ShowActivated = false;
            if (g > 0)
            {
                p.W.MinWidth = p.W.MinHeight = 0;
                p.W.Width = g;
                p.W.Height = y;
            }
            p.W.Show();
            Bekle(150);
            return p;
        }

        [STAThread]
        static void Main(string[] a)
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            int kod = 0;
            try
            {
                if (a[0] == "akis")
                    Akis(a);
                else if (a[0] == "donma")
                    Donma(a[1]);
                else if (a[0] == "kurtar")
                    Kurtar(a);
                else if (a[0] == "film")
                    Film(a[1]);
                else if (a[0] == "suruculer")
                    File.WriteAllLines(
                        a[1] + "\\suruculer.txt",
                        new Pencere(Ortam.Gercek())
                            .SurucuBul()
                            .Select(s => s.Kimlik.Replace("\n", " / ") + " | " + s.Ad + " | harici=" + s.Harici + " sabit=" + s.Sabit)
                    );
                else
                    Sayfa(a[1], int.Parse(a[2]), int.Parse(a[3]), a.Length > 4 ? int.Parse(a[4]) : 1);
            }
            catch (Exception e)
            {
                File.WriteAllText(a[1] + "\\hata.txt", e.ToString());
                kod = 9;
            }
            Environment.Exit(kod);
        }

        static void Akis(string[] a)
        {
            string k = a[1],
                f = k + "\\Flas";
            var o = Ortam.DenemeOrtami(k + "\\PC", @"Software\MusallatDeneme");
            o.BellekSay.Add(f);
            Pencere.OrnekSurucu = () => new List<Pencere.Sr>();
            var p = Ac(o, 0, 0);
            var w = new List<string>();
            p.Mod_(a[2]);
            p.Sec(f);
            Bekle(200);
            p.Bas("Basla");
            IsiBekle(p);
            Action<string> bulgu = ne =>
                w.Add(
                    ne
                        + " | "
                        + p.Yazi("BulguBaslik")
                        + " | "
                        + p.Yazi("BulguAciklama")
                        + " | "
                        + p.Yazi("YanDurum")
                        + " | ["
                        + p.DugmeYazi("Temizle")
                        + "] | "
                        + string.Join(
                            "; ",
                            p.Gruplar.Select(g =>
                                g.Ad
                                + (
                                    g.Secili == true ? " seçili"
                                    : g.Secili == false ? " seçili değil"
                                    : " kısmen"
                                )
                            )
                        )
                );
            Action<string> sonuc = ne =>
                w.Add(
                    ne
                        + " | "
                        + p.Yazi("SonucBaslik")
                        + " | "
                        + p.Yazi("SonucAciklama")
                        + " | "
                        + p.Yazi("YanDurum")
                        + " | "
                        + p.SonucMetni()
                        + " | ["
                        + string.Join("] [", new[] { "Sonuc1", "Sonuc2", "Sonuc3" }.Select(p.DugmeYazi).Where(x => x != null))
                        + "]"
                );
            bulgu("BULGU");
            p.Bas("Temizle");
            IsiBekle(p);
            sonuc("SONUC");
            if (a.Length > 3)
            {
                p.Mod_("GGeri");
                Bekle(400);
                p.GeriAlBasla(p.SonOturum());
                IsiBekle(p);
                sonuc("GERI");
            }
            File.WriteAllLines(k + "\\akis.txt", w);
        }

        static void Kurtar(string[] a)
        {
            Directory.CreateDirectory(a[1] + "\\sahte\\Users");
            var o = Ortam.DenemeOrtami(a[1] + "\\sahte", @"Software\MusallatDeneme3");
            if (a.Length > 5)
                o.Yonetici = false; // yönetici izni olmayan kullanıcı
            Pencere.OrnekSurucu = () =>
                new List<Pencere.Sr>
                {
                    new Pencere.Sr
                    {
                        Yol = "Y:\\",
                        Ad = "DENEME (Y:)",
                        Alt = "Flash bellek",
                        Seri = "1234ABCD",
                        Harici = true,
                        Ham = a[2],
                    },
                    new Pencere.Sr
                    {
                        Yol = "Z:\\",
                        Ad = "Yerel Disk (Z:)",
                        Alt = "Bu bilgisayarın diski",
                        Seri = "5678ABCD",
                        Sabit = true,
                        Ham = a[2],
                    },
                };
            var p = Ac(o, 0, 0);
            var w = new List<string>();
            p.Mod_("GKurtar");
            Bekle(200);
            w.Add("flashta derin arama " + p.Isaretli("DerinKutu"));
            p.Kaynak(1);
            Bekle(100);
            w.Add("bilgisayar diskinde derin arama " + p.Isaretli("DerinKutu"));
            p.Kaynak(0);
            Bekle(100);
            p.HedefVer(a[3]);
            w.Add(p.Yazi("HedefYazi") + " | " + p.Yazi("KNot"));
            Bekle(200);
            Kaydet(p, a[1] + "\\kurtar-once.png");
            p.Bas("KBasla");
            if (a.Length > 4 && a[4] != "0")
            {
                Bekle(int.Parse(a[4]));
                w.Add("once [" + p.DugmeYazi("Durdur") + "] " + p.Yazi("IsBaslik") + " | " + p.Yazi("IsYol"));
                p.Bas("Durdur");
                w.Add("sonra [" + p.DugmeYazi("Durdur") + "] " + p.Yazi("IsBaslik"));
            }
            IsiBekle(p);
            w.Add(
                p.Yazi("SonucBaslik")
                    + " | "
                    + p.Yazi("SonucAciklama")
                    + " | "
                    + p.Yazi("YanDurum")
                    + " | "
                    + p.SonucMetni()
                    + " | ["
                    + p.DugmeYazi("Sonuc1")
                    + "] ["
                    + p.DugmeYazi("Sonuc2")
                    + "]"
            );
            File.WriteAllLines(a[1] + "\\kurtar.txt", w);
            Bekle(400);
            Kaydet(p, a[1] + "\\kurtar-sonra.png");
        }

        static void Donma(string k)
        {
            string f = k;
            var o = Ortam.DenemeOrtami(Path.GetFullPath(k + "\\..\\bospc"), @"Software\MusallatDeneme4");
            o.BellekSay.Add(f);
            Pencere.OrnekSurucu = () => new List<Pencere.Sr>();
            var p = Ac(o, 0, 0);
            var w = new List<string>();
            p.Sec(f);
            Bekle(200);
            // Arayüz iş parçacığına 20 ms'de bir uğranır; iki uğrama arasındaki en uzun süre kullanıcının gördüğü donmadır.
            double enUzun = 0;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            double onceki = 0;
            var nabiz = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(20) };
            nabiz.Tick += delegate
            {
                double s = sw.Elapsed.TotalMilliseconds;
                enUzun = Math.Max(enUzun, s - onceki);
                onceki = s;
            };
            nabiz.Start();
            Action<string, Action> olc = (ne, is_) =>
            {
                enUzun = 0;
                onceki = sw.Elapsed.TotalMilliseconds;
                double bas = onceki;
                is_();
                IsiBekle(p);
                w.Add(
                    ne
                        + ": toplam "
                        + (sw.Elapsed.TotalMilliseconds - bas).ToString("0")
                        + " ms, en uzun takılma "
                        + enUzun.ToString("0")
                        + " ms"
                );
            };
            olc("tarama + liste", () => p.Bas("Basla"));
            w.Add(p.Yazi("BulguBaslik"));
            olc("ilk grubu aç", () => p.Ac(0));
            olc("gruptaki işareti kaldır", () => p.Gruplar[0].Secili = false);
            olc("geri işaretle", () => p.Gruplar[0].Secili = true);
            olc("tek satır", () => p.Gruplar[0].Cocuk[3].Secili = false);
            olc("temizlik", () => p.Bas("Temizle"));
            w.Add(p.Yazi("SonucBaslik") + " | " + p.SonucMetni());
            File.WriteAllLines(k + "\\..\\donma.txt", w);
        }

        static List<Pencere.Sr> Ornekler()
        {
            return new List<Pencere.Sr>
            {
                new Pencere.Sr
                {
                    Yol = "E:\\",
                    Ad = "KINGSTON (E:)",
                    Alt = "Flash bellek\n11,8 GB dolu, toplam 28,9 GB",
                    Harici = true,
                },
                new Pencere.Sr
                {
                    Yol = "F:\\",
                    Ad = "Flash Bellek (F:)",
                    Alt = "Windows açamıyor\nDosyaları almak için tıklayın",
                    Harici = true,
                    Hal = Pencere.SrHal.Bozuk,
                },
                new Pencere.Sr
                {
                    Yol = "C:\\",
                    Ad = "Yerel Disk (C:)",
                    Alt = "Windows'un kurulu olduğu disk\n212 GB dolu, toplam 476 GB",
                    Sabit = true,
                    Sistem = true,
                },
                new Pencere.Sr
                {
                    Yol = "D:\\",
                    Ad = "Arşiv (D:)",
                    Alt = "Bu bilgisayarın diski\n744 GB dolu, toplam 931 GB",
                    Sabit = true,
                },
            };
        }

        static void Kaydet(Pencere p, string yol, int bekle = 420, int kat = 1)
        {
            Bekle(bekle);
            var c = (FrameworkElement)p.W.Content;
            var r = new RenderTargetBitmap((int)c.ActualWidth * kat, (int)c.ActualHeight * kat, 96 * kat, 96 * kat, PixelFormats.Pbgra32);
            var v = new DrawingVisual();
            using (var d = v.RenderOpen())
                d.DrawRectangle(Brushes.White, null, new Rect(0, 0, c.ActualWidth, c.ActualHeight));
            r.Render(v);
            r.Render(c);
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(r));
            using (var f = File.Create(yol))
                e.Save(f);
        }

        /// Tanıtımdaki kayan görüntü. Ekranlar programın kendisidir; dosya adları ve sayılar örnektir.
        static void Film(string k)
        {
            Directory.CreateDirectory(k + "\\sahte\\Users");
            var o = Ortam.DenemeOrtami(k + "\\sahte", @"Software\MusallatDeneme3");
            Pencere.OrnekSurucu = () => Ornekler().Take(1).Concat(Ornekler().Skip(2)).ToList();
            var klasorler = new[]
            {
                "Ödevler",
                "Fotoğraflar",
                "Tez",
                "Müzik",
                "Staj Dosyaları",
                "Sunumlar",
                "Ders Notları",
                "Videolar",
                "Projeler",
                "Sınavlar",
                "Kitaplar",
                "Belgeler",
            };
            var belgeler = new[]
            {
                "Coğrafya Ödevi.docx",
                "Dönem Projesi.pptx",
                "Tez Taslağı.docx",
                "Bütçe.xlsx",
                "Mezuniyet.jpg",
                "Staj Defteri.pdf",
                "Sınav Soruları.pdf",
                "Ders Programı.xlsx",
            };
            var p = Ac(o, 1100, 740);
            int kare = 0;
            Action<int> cek = bekle => Kaydet(p, k + "\\kare-" + (kare++).ToString("0000") + ".png", bekle, 2);
            Action<int> tut = n => File.AppendAllText(k + "\\sureler.txt", (kare - 1) + "\t" + n + "\r\n");

            cek(500);
            tut(34);
            // Tarama: 14 virüs dosyası ve 38 gizlenmiş öge, 18.742 dosyanın içine serpilir.
            const int tarama = 88;
            var z = new Random(8);
            var isaret = new Dictionary<int, byte>();
            while (isaret.Count < 14)
                isaret[z.Next(390, 690)] = Harita.Virus;
            while (isaret.Count < 52)
            {
                int q = z.Next(60, 696);
                if (!isaret.ContainsKey(q))
                    isaret[q] = Harita.Gizli;
            }
            int sira = 0,
                virus = 0,
                gizli = 0;
            for (int i = 1; i <= tarama; i++)
            {
                for (int son = 700 * i / tarama; sira < son; sira++)
                {
                    byte d;
                    isaret.TryGetValue(sira, out d);
                    virus += d == Harita.Virus ? 1 : 0;
                    gizli += d == Harita.Gizli ? 1 : 0;
                    p.HaritaAl.Ekle(1, d == 0 ? Harita.Temiz : d);
                }
                string yol = "E:\\" + klasorler[i / 3 % klasorler.Length] + "\\" + belgeler[i / 2 % belgeler.Length];
                p.IsOrnegi(yol, 18742L * i / tarama, virus, gizli);
                cek(i < 3 ? 1 : 8);
            }
            tut(14);
            p.IsOrnegiBitti();

            var s = new TaramaSonucu
            {
                DosyaSayisi = 18742,
                KlasorSayisi = 1204,
                Sure = TimeSpan.FromSeconds(4),
                BulasmaTarihi = new DateTime(2026, 11, 14),
            };
            s.Kokler.Add("E:\\");
            s.Bellekler.Add("E:\\");
            const string imza = "Virüsü yazan kişinin dosyaya bıraktığı imza bulundu",
                gizliSistem = "Gizli ve sistem işaretli: Gizli kutusu soluk olduğu için elle açılamaz";
            foreach (string x in klasorler.Select(x => x + "\\" + x + ".exe").Concat(new[] { "MusaLLaT.exe", "Özel Dosyalar.exe" }))
                s.Bulgular.Add(
                    new Bulgu
                    {
                        Tur = Tur.VirusKopyasi,
                        Yol = "E:\\" + x,
                        Kanit = imza,
                        Secili = true,
                    }
                );
            foreach (string x in klasorler.Concat(Enumerable.Range(0, 26).Select(i => klasorler[i % 12] + "\\" + belgeler[i % 8])))
                s.Bulgular.Add(
                    new Bulgu
                    {
                        Tur = Tur.GizliOge,
                        Kesinlik = Kesinlik.Guclu,
                        Yol = "E:\\" + x,
                        Kanit = gizliSistem,
                        Secili = true,
                        Klasor = !x.Contains("."),
                    }
                );
            p.Dene(s);
            p.Ac(0);
            cek(500);
            tut(52);

            const int temizlik = 52;
            for (int i = 1; i <= temizlik; i++)
            {
                string yol = "E:\\" + klasorler[i / 3 % klasorler.Length] + "\\" + belgeler[i / 2 % belgeler.Length];
                p.TemizlikOrnegi(yol, i, Math.Min(14, i), Math.Max(0, i - 14), (double)i / temizlik);
                cek(i == 1 ? 400 : 1);
            }
            tut(12);
            p.IsOrnegiBitti();
            p.TemizlikGoster(
                new TemizlikSonucu
                {
                    Karantinada = 14,
                    Gorunur = 38,
                    Ayar = 4,
                    HostsSatiri = 161,
                    Surec = 1,
                    Dogrulama = new TaramaSonucu(),
                },
                3,
                false
            );
            cek(600);
            tut(96);
        }

        static void Sayfa(string k, int g, int y, int kat)
        {
            Directory.CreateDirectory(k + "\\sahte\\Users");
            var o = Ortam.DenemeOrtami(k + "\\sahte", @"Software\MusallatDeneme3");
            if (g < 1100)
                o.Yonetici = false;
            Pencere.OrnekSurucu = Ornekler;
            var tasan = new List<string>();
            foreach (int gun in new[] { 1, 9 })
            {
                string d = o.KarantinaAc() + "\\Oturumlar\\202612" + (10 + gun) + "-1" + gun + "4210";
                Directory.CreateDirectory(d);
                File.WriteAllLines(
                    d + "\\gunluk.tsv",
                    new[] { "BIRIM\tE\t1234ABCD\tKINGSTON" }
                        .Concat(
                            Enumerable
                                .Range(0, 14 * gun)
                                .Select(i =>
                                    "KARANTINA\ta\tE:\\Ödevler\\Klasör "
                                    + i
                                    + "\\Klasör "
                                    + i
                                    + ".exe\t0\tKesin\tVirüsü yazan kişinin dosyaya bıraktığı imza bulundu"
                                )
                        )
                        .Concat(Enumerable.Range(0, 38).Select(i => "OZNITELIK\ta\t6"))
                        .Concat(new[] { "KAYIT\ta\tb\tc\tYOK\t\t1", "HOSTS\ta\tb\t0" })
                );
            }
            var p = Ac(o, g, y);
            Action<string> cek = ad =>
            {
                Kaydet(p, k + "\\" + ad + "-" + g + ".png", 420, kat);
                foreach (string t in p.Tasanlar())
                    tasan.Add(ad + ": " + t);
            };
            cek("01-sec");
            p.Mod_("GGizli");
            cek("02-gizli");
            p.Mod_("GTara");
            p.IsOrnegi(@"E:\Ödevler\2. Sınıf\Coğrafya\Sunumlar ve Kaynaklar\Nüfusun Dağılışı", 12480, 14, 38);
            Bekle(100);
            var z = new Random(4);
            for (int i = 0; i < 520; i++)
                p.HaritaAl.Ekle(
                    z.Next(1, 60),
                    i > 60 && i % 37 == 0 ? Harita.Virus
                        : i > 60 && i % 11 == 0 ? Harita.Gizli
                        : Harita.Temiz
                );
            p.HaritaAl.InvalidateVisual();
            cek("03-tarama");
            p.IsOrnegiBitti();

            var s = new TaramaSonucu
            {
                DosyaSayisi = 18742,
                KlasorSayisi = 1204,
                Sure = TimeSpan.FromSeconds(23),
                BulasmaTarihi = new DateTime(2026, 11, 14),
                BilgisayarDa = true,
            };
            s.Kokler.Add("E:\\");
            s.Bellekler.Add("E:\\");
            foreach (string x in new[] { "Ödevler", "Fotoğraflar", "Tez", "Müzik", "Staj Dosyaları" })
            {
                s.Bulgular.Add(
                    new Bulgu
                    {
                        Tur = Tur.VirusKopyasi,
                        Yol = "E:\\" + x + "\\" + x + ".exe",
                        Kanit = "Virüsü yazan kişinin dosyaya bıraktığı imza bulundu",
                        Secili = true,
                    }
                );
                s.Bulgular.Add(
                    new Bulgu
                    {
                        Tur = Tur.GizliOge,
                        Kesinlik = Kesinlik.Guclu,
                        Yol = "E:\\" + x,
                        Kanit = "Gizli ve sistem işaretli: Gizli kutusu soluk olduğu için elle açılamaz",
                        Secili = true,
                        Klasor = true,
                    }
                );
            }
            s.Bulgular.Add(
                new Bulgu
                {
                    Tur = Tur.VirusKopyasi,
                    Yol = "E:\\MusaLLaT.exe",
                    Kanit = "Antivirüsünüz de bu dosyayı virüs olarak tanıyıp kilitlemiş",
                    Secili = true,
                    Kilitli = true,
                }
            );
            s.Bulgular.Add(
                new Bulgu
                {
                    Tur = Tur.Autorun,
                    Yol = "E:\\autorun.inf",
                    Kanit = "Bellek takılınca MusaLLaT.exe dosyasını kendiliğinden çalıştırmaya ayarlı",
                    Secili = true,
                }
            );
            s.Bulgular.Add(
                new Bulgu
                {
                    Tur = Tur.Kayit,
                    Kesinlik = Kesinlik.Guclu,
                    Yol = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System → DisableTaskMgr",
                    Kanit = "Görev Yöneticisi kapatılmış",
                    Secili = true,
                }
            );
            s.Bulgular.Add(
                new Bulgu
                {
                    Tur = Tur.SifreliSuphesi,
                    Kesinlik = Kesinlik.Bilgi,
                    Yol = "E:\\Bütçe.xlsx",
                    Kanit = "Belge başlığı yok, içerik rastgele: gerçek bir fidye yazılımı ya da parola koruması",
                }
            );
            p.Dene(s);
            p.Ac(0);
            cek("04-bulgu");
            p.TemizlikGoster(
                new TemizlikSonucu
                {
                    Karantinada = 6,
                    AvSilinen = 1,
                    Gorunur = 38,
                    Tasinan = 3,
                    Ayar = 4,
                    HostsSatiri = 161,
                    Surec = 1,
                    Dogrulama = new TaramaSonucu(),
                },
                5,
                false
            );
            cek("05-sonuc");
            p.TemizlikGoster(
                new TemizlikSonucu
                {
                    YazmaKilitli = { "E:" },
                    Atlanan = 44,
                    Dogrulama = new TaramaSonucu(),
                },
                0,
                false
            );
            cek("06-kilitli");
            p.TemizlikGoster(
                new TemizlikSonucu
                {
                    Karantinada = 6,
                    Gorunur = 38,
                    YoneticiGerek = 3,
                    Dogrulama = new TaramaSonucu(),
                },
                0,
                false
            );
            cek("07-yonetici");
            p.Dene(
                new TaramaSonucu
                {
                    DosyaSayisi = 18742,
                    Sure = TimeSpan.FromSeconds(23),
                    OkunamayanKlasor = 3,
                    Bellekler = { "E:\\" },
                }
            );
            cek("08-temiz");
            p.Dene(
                new TaramaSonucu
                {
                    DosyaSayisi = 0,
                    Acilamayan =
                    {
                        new Kok { Yol = "E:\\", Acilamadi = "Dosya sistemi bozuk" },
                    },
                }
            );
            cek("09-acilamadi");
            p.Mod_("GGizli");
            p.Dene(
                new TaramaSonucu
                {
                    DosyaSayisi = 420,
                    Sure = TimeSpan.FromSeconds(2),
                    Bulgular =
                    {
                        new Bulgu { Tur = Tur.VirusKopyasi, Yol = "E:\\MusaLLaT.exe" },
                    },
                }
            );
            cek("10-gizli-virus");
            p.Mod_("GKurtar");
            p.HedefVer("D:\\Kurtarılanlar");
            cek("11-kurtar");
            var kr = new KurtarmaSonucu
            {
                Yazilan = 160,
                Hedef = "D:\\",
                Bozuk = 21,
                Tekrar = 4,
            };
            kr.Durumlar[MusallatSilici.Durum.Saglam] = 147;
            kr.Durumlar[MusallatSilici.Durum.Denetlenemedi] = 3;
            kr.Durumlar[MusallatSilici.Durum.Kismi] = 10;
            kr.Turler[".docx"] = 80;
            kr.Turler[".pptx"] = 54;
            kr.Turler[".pdf"] = 17;
            kr.Notlar.Add("Belleğin klasör tablosu bozuk; duran dosyalar da klasör ağacı yeniden kurularak alındı");
            p.KurtarmaGoster(kr);
            cek("12-kurtarma-sonuc");
            p.Mod_("GGeri");
            Bekle(300);
            cek("13-geri");
            File.WriteAllLines(k + "\\tasan-" + g + ".txt", tasan);
        }
    }
}

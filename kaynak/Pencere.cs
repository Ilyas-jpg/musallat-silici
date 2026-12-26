using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MusallatSilici
{
    /// Ana pencere: sayfalar, sürücü kartları ve ortak parçalar.
    /// Tarama ile temizlik PencereTarama.cs, kurtarma ile geri alma PencereKurtarma.cs dosyasındadır.
    partial class Pencere
    {
        enum Mod
        {
            Tara,
            Gizli,
            Kurtar,
            Geri,
        }

        const string Mavi = "#1737FF",
            Kirmizi = "#D60F2B",
            Yesil = "#067A46",
            Adi = "Musallat Silici";
        static readonly CultureInfo Tr = new CultureInfo("tr-TR");
        static readonly string[] Sayfalar = { "SSec", "SIs", "SBulgu", "SSonuc", "SKurtar", "SGeri" };

        public readonly Window W;
        readonly Ortam o;
        readonly Harita harita = new Harita();
        readonly DispatcherTimer saat,
            surucuSaati;
        readonly Action[] sonucIs = new Action[3];
        Mod mod = Mod.Tara;
        bool mesgul;
        string kapatmaNotu;
        CancellationTokenSource iptal;

        // Çalışma sayfasındaki sayaçlar: arka plandaki iş yazar, saat ekrana taşır.
        volatile string anYol = "";
        long nBir;
        int nIki,
            nUc;

        T Al<T>(string ad)
            where T : class
        {
            return (T)W.FindName(ad);
        }

        TextBlock Y(string ad)
        {
            return Al<TextBlock>(ad);
        }

        Button D(string ad)
        {
            return Al<Button>(ad);
        }

        Brush Boya(string ad)
        {
            return (Brush)W.FindResource(ad);
        }

        public Pencere(Ortam ortam)
        {
            o = ortam;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Pencere.xaml"))
                W = (Window)XamlReader.Load(s);
            W.FontFamily = new FontFamily(new Uri("pack://application:,,,/"), "./font/#TeX Gyre Heros, Helvetica, Arial");
            try
            {
                W.Icon = BitmapFrame.Create(new Uri("pack://application:,,,/simge.ico"));
            }
            catch (Exception) { }
            EkranaSigdir();
            Al<Border>("HaritaYeri").Child = harita;
            saat = new DispatcherTimer(DispatcherPriority.Render, W.Dispatcher) { Interval = TimeSpan.FromMilliseconds(80) };
            saat.Tick += delegate
            {
                Tazele();
            };
            surucuSaati = new DispatcherTimer(DispatcherPriority.Background, W.Dispatcher) { Interval = TimeSpan.FromMilliseconds(600) };
            surucuSaati.Tick += delegate
            {
                surucuSaati.Stop();
                if (!mesgul)
                    SurucuTazele();
            };
            Bagla();
            if (!o.Yonetici)
                D("YoneticiDugme").Visibility = Visibility.Visible;
            Gec(Mod.Tara);
        }

        /// Yönetici olarak yeniden açılan program, kullanıcının bıraktığı sayfadan sürer.
        public void KurtarmayaGec()
        {
            Git("GKurtar", Mod.Kurtar);
        }

        /// Küçük ekranda ve yüksek ölçekte (%150, %200) bütün düğmeler görünür kalır: pencere çalışma alanına sığar, içerik gerekirse oranlı küçülür.
        /// Büyütülünce yazılar da büyür; tahtadan ve projeksiyondan okunur.
        void EkranaSigdir()
        {
            var alan = SystemParameters.WorkArea;
            W.MinWidth = Math.Min(760, alan.Width);
            W.MinHeight = Math.Min(470, alan.Height);
            W.Width = Math.Min(1100, alan.Width);
            W.Height = Math.Min(740, alan.Height);
            var govde = Al<Grid>("Govde");
            double simdiki = 1;
            Al<Grid>("Dis").SizeChanged += delegate(object s, SizeChangedEventArgs e)
            {
                double kucult = Math.Min(e.NewSize.Width / 928, e.NewSize.Height / 612),
                    buyut = Math.Min(e.NewSize.Width / 1100, e.NewSize.Height / 720);
                double y = kucult < 1 ? Math.Max(0.6, kucult) : Math.Max(1, Math.Min(1.35, buyut));
                if (Math.Abs(y - simdiki) < 0.004)
                    return;
                simdiki = y;
                govde.LayoutTransform = new ScaleTransform(y, y);
            };
        }

        void Bagla()
        {
            Al<RadioButton>("GTara").Checked += delegate
            {
                Gec(Mod.Tara);
            };
            Al<RadioButton>("GGizli").Checked += delegate
            {
                Gec(Mod.Gizli);
            };
            Al<RadioButton>("GKurtar").Checked += delegate
            {
                Gec(Mod.Kurtar);
            };
            Al<RadioButton>("GGeri").Checked += delegate
            {
                Gec(Mod.Geri);
            };
            D("Basla").Click += delegate
            {
                TaramaBaslat();
            };
            D("Durdur").Click += delegate
            {
                DurdurBas();
            };
            D("KlasorEkle").Click += delegate
            {
                KlasorEkle();
            };
            D("Temizle").Click += delegate
            {
                TemizlikBaslat();
            };
            D("Vazgec").Click += delegate
            {
                Gec(mod);
            };
            D("RaporDugme").Click += delegate
            {
                RaporKaydet();
            };
            D("HedefSec").Click += delegate
            {
                HedefSec();
            };
            D("KBasla").Click += delegate
            {
                KurtarmaBaslat();
            };
            Al<CheckBox>("DerinKutu").Click += delegate
            {
                derinElle = true;
            };
            D("YoneticiDugme").Click += delegate
            {
                YoneticiAc();
            };
            for (int i = 0; i < 3; i++)
            {
                int no = i;
                D("Sonuc" + (i + 1)).Click += delegate
                {
                    if (sonucIs[no] != null)
                        sonucIs[no]();
                };
            }
            Al<ListBox>("Liste")
                .AddHandler(
                    ButtonBase.ClickEvent,
                    new RoutedEventHandler(
                        delegate(object s, RoutedEventArgs e)
                        {
                            var b = e.OriginalSource as Button;
                            var x = b == null ? null : b.DataContext as Satir;
                            if (x == null)
                                return;
                            x.Acik = !x.Acik;
                            ListeCiz();
                            // Liste yeniden kurulunca klavyeyle gezinen kişi yerini kaybetmesin.
                            W.Dispatcher.BeginInvoke(
                                DispatcherPriority.Loaded,
                                new Action(
                                    delegate
                                    {
                                        var k = Al<ListBox>("Liste").ItemContainerGenerator.ContainerFromItem(x);
                                        var d = k == null ? null : Bul<Button>(k);
                                        if (d != null)
                                            d.Focus();
                                    }
                                )
                            );
                        }
                    )
                );
            W.SourceInitialized += delegate
            {
                ((HwndSource)PresentationSource.FromVisual(W)).AddHook(MesajGeldi);
            };
            W.Activated += delegate
            {
                if (!mesgul)
                {
                    surucuSaati.Stop();
                    surucuSaati.Start();
                }
            };
            W.Closing += Kapaniyor;
        }

        IntPtr MesajGeldi(IntPtr h, int mesaj, IntPtr w, IntPtr l, ref bool tamam)
        {
            // Bellek takılıp çıkarılırken Windows peş peşe onlarca bildirim yollar; ortalık durulunca bir kez bakılır.
            if (mesaj == 0x219 && !mesgul)
            {
                surucuSaati.Stop();
                surucuSaati.Start();
            }
            return IntPtr.Zero;
        }

        void Kapaniyor(object s, CancelEventArgs e)
        {
            if (
                mesgul
                && MessageBox.Show(W, kapatmaNotu + "\n\nYine de kapatılsın mı?", Adi, MessageBoxButton.YesNo, MessageBoxImage.Question)
                    != MessageBoxResult.Yes
            )
                e.Cancel = true;
            else if (iptal != null)
                iptal.Cancel();
        }

        /// İşi arka planda yapar, sonucu pencerenin kendi iş parçacığında verir. Bozuk bir bellek dakikalarca yanıt vermese de pencere donmaz.
        void Arkada<T>(Func<T> is_, Action<T> bitti, Action<Exception> hata)
        {
            var t = new Thread(
                delegate()
                {
                    T s = default(T);
                    Exception h = null;
                    try
                    {
                        s = is_();
                    }
                    catch (Exception e)
                    {
                        h = e;
                    }
                    W.Dispatcher.BeginInvoke(
                        new Action(
                            delegate
                            {
                                if (h != null)
                                    hata(h);
                                else
                                    bitti(s);
                            }
                        )
                    );
                }
            )
            {
                IsBackground = true,
            };
            t.Start();
        }

        // ============================================================ sayfalar
        void Goster(string sayfa)
        {
            foreach (string s in Sayfalar)
                Al<Grid>(s).Visibility = s == sayfa ? Visibility.Visible : Visibility.Collapsed;
        }

        bool Acik(string sayfa)
        {
            return Al<Grid>(sayfa).Visibility == Visibility.Visible;
        }

        void Durum(string renk, string yazi)
        {
            var b = Al<Border>("YanPanel");
            var f = new SolidColorBrush(((SolidColorBrush)b.Background).Color);
            b.Background = f;
            f.BeginAnimation(
                SolidColorBrush.ColorProperty,
                new ColorAnimation((Color)ColorConverter.ConvertFromString(renk), TimeSpan.FromMilliseconds(260))
            );
            Y("YanDurum").Text = yazi;
        }

        void Git(string dugme, Mod m)
        {
            var r = Al<RadioButton>(dugme);
            if (r.IsChecked == true)
                Gec(m);
            else
                r.IsChecked = true;
        }

        void Gec(Mod m)
        {
            if (mesgul)
                return;
            mod = m;
            cizilen = null;
            Durum(
                Mavi,
                m == Mod.Kurtar ? "Kaynak sürücü yalnız okunur, üzerine hiçbir şey yazılmaz."
                    : m == Mod.Geri ? "Karantinadaki dosyalar çalışamaz hâlde saklanır."
                    : o.Yonetici ? "Tarama hiçbir dosyayı değiştirmez. Temizlemeden önce size sorulur."
                    : "Bu bilgisayarın ayarlarını onarmak için yönetici izni gerekir. Flash bellek izinsiz de temizlenir."
            );
            if (m == Mod.Geri)
            {
                GeriCiz();
                Goster("SGeri");
                return;
            }
            if (m == Mod.Kurtar)
            {
                KurtarCiz();
                Goster("SKurtar");
                SurucuTazele();
                return;
            }
            Y("SecBaslik").Text = m == Mod.Tara ? "Hangi Sürücüye Bakalım?" : "Dosyalar Hangi Sürücüde Gizlendi?";
            Y("SecAciklama").Text =
                m == Mod.Tara
                    ? "Virüsler, gizlenmiş dosyalar ve bozulmuş Windows ayarları birlikte aranır."
                    : "Klasör boş görünüyor ama bellek doluysa dosyalar silinmemiş, gizlenmiştir. Virüs daha önce temizlenmiş olsa bile dosyalar gizli kalır.";
            D("Basla").Content = m == Mod.Tara ? "Taramayı Başlat" : "Gizlenenleri Bul";
            Goster("SSec");
            SurucuCiz();
            SurucuTazele();
        }

        // ============================================================ sürücüler
        internal enum SrHal
        {
            Acik,
            Bozuk,
            Kilitli,
        }

        internal class Sr
        {
            string ham;

            /// Kurtarmada okunacak birim; denemede yerine disk imajı konur.
            public string Ham
            {
                get { return ham ?? @"\\.\" + Yol.Substring(0, 2); }
                set { ham = value; }
            }
            public string Yol,
                Ad,
                Alt,
                Seri = "";
            public SrHal Hal;
            public bool Harici,
                Sabit,
                Sistem;
            public bool Hazir
            {
                get { return Hal == SrHal.Acik; }
            }
            public string Kimlik
            {
                get { return Yol + "|" + Seri + "|" + Hal + "|" + Alt; }
            }
        }

        internal static Func<List<Sr>> OrnekSurucu; // görüntü denetiminde gerçek sürücüler yerine
        List<Sr> suruculer = new List<Sr>();
        readonly List<string> ekKlasor = new List<string>();
        readonly HashSet<string> secili = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool surucuAraniyor,
            surucuYeniden;
        string cizilen;

        internal List<Sr> SurucuBul()
        {
            var l = new List<Sr>();
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed && d.DriveType != DriveType.Removable)
                    continue;
                var s = new Sr
                {
                    Yol = d.Name,
                    Harici = Surucu.Harici(d.Name),
                    Sabit = d.DriveType == DriveType.Fixed,
                    Sistem = o.WindowsKok.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase),
                };
                string etiket = "",
                    harf = " (" + d.Name.Substring(0, 2) + ")",
                    olagan = s.Harici ? "Flash Bellek" : "Yerel Disk";
                int hal = Surucu.Hal(d.Name);
                if (hal == 0)
                {
                    long toplam = 0,
                        bos = 0;
                    s.Seri = Surucu.Seri(d.Name) ?? "";
                    try
                    {
                        etiket = d.VolumeLabel;
                        toplam = d.TotalSize;
                        bos = d.TotalFreeSpace;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    s.Alt =
                        (
                            s.Harici ? "Flash bellek"
                            : s.Sistem ? "Windows'un kurulu olduğu disk"
                            : "Bu bilgisayarın diski"
                        )
                        + "\n"
                        + Boy(toplam - bos)
                        + " dolu, toplam "
                        + Boy(toplam);
                }
                else if (hal == Surucu.BitLockerKilidi)
                {
                    s.Hal = SrHal.Kilitli;
                    s.Alt = "BitLocker ile kilitli\nTıklayıp parolasını girin";
                }
                else if (YuvaBos.Contains(hal))
                    continue;
                else
                {
                    s.Hal = SrHal.Bozuk;
                    s.Alt = "Windows açamıyor\nDosyaları almak için tıklayın";
                }
                s.Ad = (etiket.Length > 0 ? etiket : olagan) + harf;
                l.Add(s);
            }
            return l.OrderByDescending(x => x.Harici).ThenBy(x => x.Yol, StringComparer.Ordinal).ToList();
        }

        /// Kart yuvasında bellek yok ya da aygıt o anda çıkarılıyor.
        static readonly HashSet<int> YuvaBos = new HashSet<int> { 2, 3, 15, 21, 55, 433, 1110, 1112, 1167 };

        void SurucuTazele()
        {
            if (OrnekSurucu != null)
            {
                SurucuGeldi(OrnekSurucu());
                return;
            }
            if (surucuAraniyor)
            {
                surucuYeniden = true;
                return;
            }
            surucuAraniyor = true;
            Arkada(
                SurucuBul,
                delegate(List<Sr> l)
                {
                    surucuAraniyor = false;
                    SurucuGeldi(l);
                    if (surucuYeniden)
                    {
                        surucuYeniden = false;
                        SurucuTazele();
                    }
                },
                delegate
                {
                    surucuAraniyor = false;
                }
            );
        }

        void SurucuGeldi(List<Sr> l)
        {
            // Yeni takılan bellek kendiliğinden seçilir; kullanıcının işaretini kaldırdığına bir daha dokunulmaz.
            foreach (var d in l)
                if (d.Harici && d.Hazir && !suruculer.Any(x => x.Yol == d.Yol && x.Seri == d.Seri && x.Hazir))
                    secili.Add(d.Yol);
            secili.RemoveWhere(y => !ekKlasor.Contains(y) && !l.Any(d => d.Hazir && d.Yol == y));
            suruculer = l;
            if (mesgul)
                return;
            string kimlik = string.Join("\n", l.Select(d => d.Kimlik));
            if (kimlik == cizilen)
                return;
            cizilen = kimlik;
            if (Acik("SKurtar"))
                KurtarCiz();
            else if (Acik("SSec"))
                SurucuCiz();
        }

        void SurucuCiz()
        {
            var w = Al<WrapPanel>("Suruculer");
            w.Children.Clear();
            foreach (var d in suruculer)
            {
                var q = d;
                w.Children.Add(
                    Kart(
                        d.Ad,
                        d.Alt,
                        secili.Contains(d.Yol),
                        delegate(bool v)
                        {
                            if (q.Hal == SrHal.Kilitli)
                            {
                                KlasoruAc(q.Yol);
                                SurucuCiz();
                                return;
                            }
                            if (q.Hal == SrHal.Bozuk)
                            {
                                kaynak = q.Yol;
                                Al<CheckBox>("HepsiKutu").IsChecked = true;
                                Git("GKurtar", Mod.Kurtar);
                                return;
                            }
                            if (v)
                                secili.Add(q.Yol);
                            else
                                secili.Remove(q.Yol);
                            SecNot();
                        }
                    )
                );
            }
            foreach (string k in ekKlasor)
            {
                string q = k;
                w.Children.Add(
                    Kart(
                        Dosya.AdAl(k).Length > 0 ? Dosya.AdAl(k) : k,
                        k,
                        secili.Contains(k),
                        delegate(bool v)
                        {
                            if (v)
                                secili.Add(q);
                            else
                                secili.Remove(q);
                            SecNot();
                        }
                    )
                );
            }
            SecNot();
        }

        void SecNot()
        {
            D("Basla").IsEnabled = secili.Count > 0;
            Y("SecNot").Text =
                !suruculer.Any(x => x.Harici) ? "Flash belleği takın, kendiliğinden burada görünür."
                : secili.Count == 0 ? "En az bir sürücü seçin."
                : "";
        }

        ToggleButton Kart(string ad, string alt, bool sec, Action<bool> tik, string kimlik = null)
        {
            var p = new StackPanel();
            p.Children.Add(
                new TextBlock
                {
                    Text = ad,
                    FontSize = 19,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                    MaxHeight = 48,
                    Margin = new Thickness(0, 0, 30, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                }
            );
            p.Children.Add(
                new TextBlock
                {
                    Text = alt,
                    FontSize = 14,
                    LineHeight = 20,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 6, 0, 0),
                }
            );
            var t = new ToggleButton
            {
                Style = (Style)W.FindResource("SurucuKarti"),
                Content = p,
                IsChecked = sec,
                ToolTip = ad,
                Tag = kimlik,
            };
            AutomationProperties.SetName(t, ad + ", " + alt.Replace("\n", ", "));
            t.Click += delegate
            {
                tik(t.IsChecked == true);
            };
            return t;
        }

        void KlasorEkle()
        {
            string k = KlasorSor("Taranacak klasörü seçin", null);
            if (k == null)
                return;
            if (!ekKlasor.Contains(k, StringComparer.OrdinalIgnoreCase))
                ekKlasor.Add(k);
            secili.Add(k);
            SurucuCiz();
        }

        class Sahip : System.Windows.Forms.IWin32Window
        {
            public IntPtr Handle { get; set; }
        }

        string KlasorSor(string baslik, string ilk)
        {
            using (
                var d = new System.Windows.Forms.FolderBrowserDialog
                {
                    Description = baslik,
                    ShowNewFolderButton = true,
                    SelectedPath = ilk ?? "",
                }
            )
                return
                    d.ShowDialog(new Sahip { Handle = new WindowInteropHelper(W).Handle }) == System.Windows.Forms.DialogResult.OK
                    && d.SelectedPath.Length > 2
                    ? d.SelectedPath
                    : null;
        }

        /// Gezgin tam yolundan açılır; aynı adla yana konmuş başka bir program çalışmasın.
        static void KlasoruAc(string yol)
        {
            try
            {
                Process.Start(
                    new ProcessStartInfo(
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"),
                        yol.Length <= 3 ? yol : "\"" + yol + "\""
                    )
                    {
                        UseShellExecute = false,
                    }
                );
            }
            catch (Win32Exception) { }
        }

        void YoneticiAc()
        {
            try
            {
                Process.Start(
                    new ProcessStartInfo(
                        Assembly.GetExecutingAssembly().Location,
                        Program.Devral + (mod == Mod.Kurtar ? " " + Program.KurtarSayfasi : "")
                    )
                    {
                        Verb = "runas",
                        UseShellExecute = true,
                    }
                );
                W.Close();
            }
            catch (Win32Exception) { } // kullanıcı izin penceresinde "Hayır" dedi
        }

        // ============================================================ çalışma sayfası
        [DllImport("kernel32")]
        static extern uint SetThreadExecutionState(uint d);

        void IseBasla(string baslik, string a1, string a2, string a3)
        {
            mesgul = true;
            iptal = new CancellationTokenSource();
            durdurIs = null;
            Y("IsBaslik").Text = baslik;
            Y("Alt1").Text = a1;
            Y("Alt2").Text = a2;
            Y("Alt3").Text = a3;
            Y("Sayi2").Visibility = a2.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            Y("Sayi3").Visibility = a3.Length > 0 ? Visibility.Visible : Visibility.Hidden;
            nBir = 0;
            nIki = nUc = 0;
            anYol = "";
            D("Durdur").IsEnabled = true;
            D("Durdur").Content = "Durdur";
            Kilitle(false);
            Goster("SIs");
            saat.Start();
            Tazele();
            SetThreadExecutionState(0x80000001); // uzun kurtarma sırasında dizüstü uykuya dalıp belleği kapatmasın
        }

        void IsBitti()
        {
            mesgul = false;
            saat.Stop();
            Kilitle(true);
            SetThreadExecutionState(0x80000000);
        }

        void Kilitle(bool acik)
        {
            foreach (string g in new[] { "GTara", "GGizli", "GKurtar", "GGeri" })
                Al<RadioButton>(g).IsEnabled = acik;
            D("YoneticiDugme").IsEnabled = acik;
        }

        void Tazele()
        {
            Y("Sayi1").Text = S(Interlocked.Read(ref nBir));
            Y("Sayi2").Text = S(nIki);
            Y("Sayi3").Text = S(nUc);
            Y("IsYol").Text = anYol;
            harita.InvalidateVisual();
        }

        Action durdurIs;

        void DurdurBas()
        {
            if (iptal != null)
                iptal.Cancel();
            if (durdurIs != null)
                durdurIs();
            else
                D("Durdur").IsEnabled = false;
        }

        // ============================================================ sonuç sayfası
        StackPanel SonucAc(string renk, string durum, string baslik, string aciklama)
        {
            Durum(renk, durum);
            Y("SonucBaslik").Text = baslik;
            Y("SonucAciklama").Text = aciklama;
            Y("SonucAciklama").Visibility = aciklama.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            var p = Al<StackPanel>("SonucSatirlar");
            p.Children.Clear();
            Al<ScrollViewer>("SonucKaydir").ScrollToTop();
            Goster("SSonuc");
            return p;
        }

        void SonucDugme(int no, string yazi, Action is_)
        {
            var d = D("Sonuc" + (no + 1));
            d.Content = yazi;
            d.Visibility = yazi == null ? Visibility.Collapsed : Visibility.Visible;
            sonucIs[no] = is_;
        }

        void SonucDugmeler(string a, Action ia, string b = null, Action ib = null, string c = null, Action ic = null)
        {
            SonucDugme(0, a, ia);
            SonucDugme(1, b, ib);
            SonucDugme(2, c, ic);
        }

        void Hata(Exception e)
        {
            IsBitti();
            SonucAc(Mavi, "", "İşlem Tamamlanamadı", e.Message);
            if (!(e is IOException) && !(e is UnauthorizedAccessException))
            {
                string y = Program.HataKaydi(e);
                if (y != null)
                    Metin(Al<StackPanel>("SonucSatirlar"), "Ayrıntı şu dosyaya yazıldı: " + y, false);
            }
            SonucDugmeler(
                "Başa Dön",
                delegate
                {
                    Gec(mod);
                }
            );
        }

        void SatirEkle(StackPanel p, long n, string ne)
        {
            if (n <= 0)
                return;
            var g = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            g.Children.Add(
                new TextBlock
                {
                    Text = S(n),
                    FontSize = 30,
                    FontWeight = FontWeights.Bold,
                    MinWidth = 92,
                    Margin = new Thickness(0, 0, 12, 0),
                    Foreground = Boya("Kobalt"),
                }
            );
            g.Children.Add(
                new TextBlock
                {
                    Text = ne,
                    FontSize = 17,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(0, 0, 0, 4),
                    TextWrapping = TextWrapping.Wrap,
                }
            );
            p.Children.Add(g);
        }

        void Metin(StackPanel p, string t, bool kirmizi)
        {
            p.Children.Add(
                new TextBlock
                {
                    Text = t,
                    FontSize = 15,
                    LineHeight = 21,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 5, 0, 0),
                    Foreground = Boya(kirmizi ? "Kirmizi" : "Ikincil"),
                }
            );
        }

        void Kisalt(StackPanel p, List<string> l, int enCok, bool kirmizi)
        {
            foreach (string x in l.Take(enCok))
                Metin(p, x, kirmizi);
            if (l.Count > enCok)
                Metin(p, "ve " + S(l.Count - enCok) + " tane daha", kirmizi);
        }

        static string S(long n)
        {
            return n.ToString("N0", Tr);
        }

        static string Boy(long b)
        {
            return b >= 1L << 40 ? (b / (double)(1L << 40)).ToString("0.#", Tr) + " TB"
                : b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.#", Tr) + " GB"
                : b >= 1 << 20 ? (b / (double)(1 << 20)).ToString("0.#", Tr) + " MB"
                : Math.Max(1, b / 1024) + " KB";
        }

        static string Sure(TimeSpan t)
        {
            return t.TotalHours >= 1 ? (int)t.TotalHours + " saat " + t.Minutes + " dakika"
                : t.TotalMinutes >= 1 ? (int)t.TotalMinutes + " dakika " + t.Seconds + " saniye"
                : Math.Max(1, (int)Math.Round(t.TotalSeconds)) + " saniye";
        }
    }
}

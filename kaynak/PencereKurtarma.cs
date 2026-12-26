using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace MusallatSilici
{
    /// Silinenleri kurtarma ve yapılanı geri alma.
    partial class Pencere
    {
        string kaynak,
            hedef;
        bool hedefElle,
            derinElle;

        // ============================================================ silinenleri kurtarma
        void KurtarCiz()
        {
            var w = Al<WrapPanel>("KSuruculer");
            var l = suruculer;
            if (kaynak == null || !l.Any(x => x.Yol == kaynak))
                kaynak = l.Where(x => x.Harici).Select(x => x.Yol).FirstOrDefault();
            // Sürücüler aynıysa kartlar yeniden kurulmaz; klavye odağı yerinde kalır.
            bool ayni = l.Count > 0 && w.Children.Cast<ToggleButton>().Select(t => t.Tag as string).SequenceEqual(l.Select(x => x.Kimlik));
            if (ayni)
                for (int i = 0; i < l.Count; i++)
                    ((ToggleButton)w.Children[i]).IsChecked = l[i].Yol == kaynak;
            else
                w.Children.Clear();
            if (!ayni)
                foreach (var d in l)
                {
                    var q = d;
                    string alt = d.Hal == SrHal.Bozuk ? "Windows açamıyor\nDosyaları okunarak aranır" : d.Alt;
                    w.Children.Add(
                        Kart(
                            d.Ad,
                            alt,
                            d.Yol == kaynak,
                            delegate
                            {
                                if (q.Hal == SrHal.Kilitli)
                                    KlasoruAc(q.Yol);
                                else
                                {
                                    kaynak = q.Yol;
                                    if (q.Hal == SrHal.Bozuk)
                                        Al<CheckBox>("HepsiKutu").IsChecked = true;
                                }
                                KurtarCiz();
                            },
                            d.Kimlik
                        )
                    );
                }
            var sec = l.FirstOrDefault(x => x.Yol == kaynak);
            if (!hedefElle || hedef == null || AyniSurucu(hedef, sec))
            {
                hedef = HedefBul(sec);
                hedefElle = false;
            }
            // Bilgisayarın kendi diskinde bütün boş alanı okumak saatler sürer; orada ancak istenirse yapılır.
            if (!derinElle)
                Al<CheckBox>("DerinKutu").IsChecked = sec == null || sec.Harici;
            Y("HedefYazi").Text =
                hedef == null ? "Kurtarılanların konacağı başka bir disk yok" : "Kurtarılanlar şuraya konur: " + hedef + BosYer(hedef);
            string n =
                sec == null ? (l.Count == 0 ? "" : "Bir sürücü seçin.")
                : sec.Hal == SrHal.Kilitli ? "Önce belleğin kilidini açın."
                : hedef == null ? "İkinci bir disk ya da flash bellek takın."
                : !o.Yonetici && sec.Sabit ? "Diskten kurtarmak için programı yönetici olarak açın."
                : "";
            Y("KNot").Text = n;
            D("KBasla").IsEnabled = sec != null && n.Length == 0;
        }

        /// Klasör, aranan sürücünün üstünde mi? Harfe bakmak yetmez; Masaüstü başka diske giden bir bağlantı olabilir.
        static bool AyniSurucu(string klasor, Sr s)
        {
            return klasor != null
                && s != null
                && klasor.Length > 1
                && (
                    klasor[1] == ':' && char.ToUpperInvariant(klasor[0]) == char.ToUpperInvariant(s.Yol[0])
                    || s.Seri.Length > 0 && Surucu.GercekSeri(klasor) == s.Seri
                );
        }

        static string BosYer(string yol)
        {
            try
            {
                return yol.Length > 2 && yol[1] == ':' ? " (" + Boy(new DriveInfo(yol.Substring(0, 3)).AvailableFreeSpace) + " boş)" : "";
            }
            catch (Exception)
            {
                return "";
            }
        }

        /// Masaüstü, OneDrive'a bağlı değilse. Bağlıysa gigabaytlarca dosya buluta yüklenmeye kalkardı; o zaman kullanıcı klasörü.
        string HedefBul(Sr sec)
        {
            string masa = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                ev = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (
                string y in new[]
                {
                    masa.IndexOf("OneDrive", StringComparison.OrdinalIgnoreCase) >= 0 || masa.StartsWith(@"\\", StringComparison.Ordinal)
                        ? ""
                        : masa,
                    ev,
                }
            )
                if (y.Length > 3 && !AyniSurucu(y, sec) && Dosya.KlasorVar(y))
                    return y;
            return suruculer.Where(x => x.Hazir && !AyniSurucu(x.Yol, sec)).OrderBy(x => x.Harici).Select(x => x.Yol).FirstOrDefault();
        }

        void HedefSec()
        {
            string k = KlasorSor("Kurtarılan dosyaların konacağı klasör", hedef);
            if (k == null)
                return;
            if (AyniSurucu(k, suruculer.FirstOrDefault(x => x.Yol == kaynak)))
            {
                MessageBox.Show(
                    W,
                    "Kurtarılanlar aranan sürücünün kendisine konamaz; silinen dosyaların üzerine yazılır. Başka bir disk seçin.",
                    Adi,
                    MessageBoxButton.OK,
                    MessageBoxImage.Information
                );
                return;
            }
            hedef = k;
            hedefElle = true;
            KurtarCiz();
        }

        void KurtarmaBaslat()
        {
            var sec = suruculer.FirstOrDefault(x => x.Yol == kaynak);
            if (sec == null || hedef == null)
                return;
            string h = Dosya.Birlestir(
                    hedef,
                    "Kurtarılan Dosyalar " + DateTime.Now.ToString("dd.MM.yyyy HH.mm", CultureInfo.InvariantCulture)
                ),
                k = sec.Ham;
            bool derin = Al<CheckBox>("DerinKutu").IsChecked == true,
                hepsi = Al<CheckBox>("HepsiKutu").IsChecked == true;
            var yazma = new CancellationTokenSource();
            kapatmaNotu = "Kurtarma sürüyor. Şimdi kapatılırsa henüz kaydedilmemiş dosyalar kurtarılmadan kalır.";
            var ip = Basla("Silinen Dosyalar Aranıyor", "dosya izi bulundu", "", "");
            harita.Sifirla();
            // İlk basışta diski okuma biter, o ana kadar görülenler denetlenip kaydedilir; ikincisinde kayıt da durur.
            durdurIs = delegate
            {
                if (D("Durdur").Content as string == "Durdur")
                {
                    D("Durdur").Content = "Kaydetmeyi de Durdur";
                    Y("IsBaslik").Text = "Bulunanlar Kaydediliyor";
                }
                else
                {
                    yazma.Cancel();
                    D("Durdur").IsEnabled = false;
                }
            };
            string asama = "";
            var sure = Stopwatch.StartNew();
            Arkada(
                delegate
                {
                    var q = new Kurtarici(k)
                    {
                        Iptal = ip,
                        YazmaIptal = yazma.Token,
                        DerinTarama = derin,
                        SaglamlarDa = hepsi,
                        HerTur = sec.Harici,
                    };
                    q.Ilerledi = delegate(string ne, double oran, int n)
                    {
                        if (ne != asama)
                        {
                            asama = ne;
                            sure.Restart();
                        }
                        string y = ne;
                        if (oran >= 0)
                        {
                            y += "  %" + (int)(oran * 100);
                            if (oran > 0.02 && sure.Elapsed.TotalSeconds > 6)
                                y += ", yaklaşık " + Kalan(sure.Elapsed.TotalSeconds * (1 - oran) / oran) + " kaldı";
                        }
                        anYol = y;
                        Interlocked.Exchange(ref nBir, n);
                        if (ne.EndsWith("izi aranıyor", StringComparison.Ordinal))
                            harita.Doldur(oran);
                    };
                    return q.Calistir(h);
                },
                delegate(KurtarmaSonucu r)
                {
                    IsBitti();
                    KurtarmaGoster(r);
                },
                KurtarmaHatasi
            );
        }

        /// Diskin kendisini okumak Windows'ta yönetici işidir. Okul ve iş yeri bilgisayarında izin yoksa kullanıcı çıkmazda bırakılmaz.
        void KurtarmaHatasi(Exception e)
        {
            Hata(e);
            var d = e as DosyaHatasi;
            if (e is HedefKapali)
            {
                Y("SonucBaslik").Text = "Bu Klasöre Yazılamıyor";
                Y("SonucAciklama").Text =
                    "Kurtarılanların konacağı klasöre yazmaya Windows ya da antivirüs izin vermiyor. Başka bir klasör seçip yeniden deneyin.";
                SonucDugmeler(
                    "Klasörü Değiştir",
                    delegate
                    {
                        Gec(mod);
                        HedefSec();
                    },
                    "Başa Dön",
                    delegate
                    {
                        Gec(mod);
                    }
                );
                return;
            }
            if (d == null || d.Kod != 5)
                return;
            if (o.Yonetici)
            {
                Y("SonucBaslik").Text = "Bu Sürücü Doğrudan Okunamıyor";
                Y("SonucAciklama").Text =
                    "Windows ya da antivirüs izin vermiyor. Kurum bilgisayarlarında bu yasağı bilgi işlem koyar; belleği başka bir bilgisayarda deneyin.";
                return;
            }
            Y("SonucBaslik").Text = "Yönetici İzni Gerekiyor";
            Y("SonucAciklama").Text =
                "Silinen dosyalar, sürücünün kendisi okunarak aranır; Windows buna yalnız yönetici izniyle izin verir. Parolasını bilmiyorsanız belleği kendi bilgisayarınızda deneyin.";
            SonucDugmeler(
                "Yönetici Olarak Aç",
                YoneticiAc,
                "Başa Dön",
                delegate
                {
                    Gec(mod);
                }
            );
        }

        static string Kalan(double saniye)
        {
            return saniye < 60 ? "bir dakikadan az"
                : saniye < 5400 ? (int)Math.Ceiling(saniye / 60) + " dakika"
                : (saniye / 3600).ToString("0.#", Tr) + " saat";
        }

        internal void KurtarmaGoster(KurtarmaSonucu r)
        {
            Func<Durum, int> say = d =>
            {
                int n;
                r.Durumlar.TryGetValue(d, out n);
                return n;
            };
            bool yarim = r.Koptu || r.YazmaIptal || r.YerYok > 0 || r.Yazilamayan > 0;
            string aciklama =
                r.Koptu ? "Bellek kayıt sürerken çıkarıldı. "
                : r.YazmaIptal ? "Kayıt yarıda kesildi. "
                : r.Iptal ? "Arama yarıda kesildi; o ana kadar bulunanlar kaydedildi. "
                : "";
            aciklama +=
                r.Yazilan > 0 ? "Dosyalar türüne göre açılıp denetlendi. Tam liste, klasördeki Kurtarma Listesi dosyasında."
                : r.SsdSilmis || yarim || r.Iptal ? ""
                : "Silinen dosyaların yerine yenileri yazılmış olabilir.";
            string bos =
                r.YerYok > 0 ? "Hedef Diskte Yer Yok"
                : r.Koptu ? "Bellek Çıkarıldı"
                : r.YazmaIptal ? "Kayıt Durduruldu"
                : r.Yazilamayan > 0 ? "Dosyalar Kaydedilemedi"
                : r.Iptal ? "Arama Durduruldu"
                : "Kurtarılabilecek Dosya Bulunamadı";
            var p = SonucAc(
                r.Yazilan > 0 && !yarim && !r.Iptal ? Yesil : Mavi,
                yarim ? "Bütün dosyalar kaydedilemedi, notlara bakın."
                    : r.Iptal ? "Arama yarıda kesildi; belleğin kalanına bakılmadı."
                    : r.Yazilan > 0 ? "Kurtarma bitti."
                    : "Kurtarılabilecek dosya çıkmadı.",
                r.Yazilan > 0 ? S(r.Yazilan) + " Dosya Kurtarıldı" : bos,
                aciklama
            );
            SatirEkle(p, say(MusallatSilici.Durum.Saglam), "dosya sağlam");
            SatirEkle(p, say(MusallatSilici.Durum.Denetlenemedi), "dosya geldi ama türü denetlenemiyor; açıp bakın");
            SatirEkle(p, say(MusallatSilici.Durum.Kismi), "dosya yarım olabilir; Yarım Kalanlar klasöründe");
            SatirEkle(p, say(MusallatSilici.Durum.Bozuk), "duran dosya açılmayabilir; ayrı klasörde");
            foreach (string n in r.Notlar.Take(12))
                Metin(p, n, yarim);
            if (r.Bozuk > 0)
                Metin(p, S(r.Bozuk) + " silinmiş dosyanın yerine başka veri yazılmış; içerikleri kalmamış, adları listede.", false);
            if (r.Tekrar > 0)
                Metin(p, S(r.Tekrar) + " dosya, aynı içerikte başka bir kopyası alındığı için yeniden kaydedilmedi.", false);
            if (r.Turler.Count > 0)
                Metin(
                    p,
                    "Türler: "
                        + string.Join(
                            ", ",
                            r.Turler.OrderByDescending(x => x.Value).Take(12).Select(x => S(x.Value) + " " + x.Key.TrimStart('.'))
                        ),
                    false
                );
            Action basa = delegate
            {
                Git("GKurtar", Mod.Kurtar);
            };
            if (r.Yazilan > 0)
                SonucDugmeler(
                    "Klasörü Aç",
                    delegate
                    {
                        KlasoruAc(r.Hedef);
                    },
                    "Yeni Arama",
                    basa
                );
            else
                SonucDugmeler("Başa Dön", basa);
        }

        // ============================================================ yapılanı geri alma
        void GeriCiz()
        {
            var p = Al<StackPanel>("Oturumlar");
            p.Children.Clear();
            Metin(p, "Kayıtlar okunuyor.", false);
            Arkada(
                delegate
                {
                    return Temizleyici.Oturumlar(o.KarantinaBul());
                },
                delegate(List<Temizleyici.Oturum> l)
                {
                    p.Children.Clear();
                    if (l.Count == 0)
                        Metin(p, "Henüz bir temizlik yapılmadı.", false);
                    foreach (var x in l)
                        p.Children.Add(OturumKarti(x));
                    if (o.OtekiYetkideKayitVar)
                        Metin(
                            p,
                            o.Yonetici
                                ? "Yönetici izni olmadan yapılmış temizlikler burada görünmez; onlar için programı normal açın."
                                : "Yönetici olarak yapılmış temizlikler burada görünmez; onlar için programı yönetici olarak açın.",
                            false
                        );
                },
                delegate(Exception e)
                {
                    p.Children.Clear();
                    Metin(p, "Kayıtlar okunamadı: " + e.Message, true);
                }
            );
        }

        Border OturumKarti(Temizleyici.Oturum x)
        {
            var geri = new Button
            {
                Style = (Style)W.FindResource("YanDugme"),
                Background = Brushes.White,
                Content = x.GeriAlindi ? "Geri Alındı" : "Geri Al",
                IsEnabled = !x.GeriAlindi,
                Margin = new Thickness(8, 0, 0, 0),
            };
            geri.Click += delegate
            {
                GeriAl(x);
            };
            var dugme = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(16, 0, 0, 0),
            };
            DockPanel.SetDock(dugme, Dock.Right);
            var dosyalar = new StackPanel { Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };
            if (x.Dosyalar.Count > 0)
            {
                var ac = new Button
                {
                    Style = (Style)W.FindResource("YanDugme"),
                    Background = Brushes.White,
                    Content = "Karantinayı Göster",
                };
                ac.Click += delegate
                {
                    bool gizle = dosyalar.Visibility == Visibility.Visible;
                    dosyalar.Visibility = gizle ? Visibility.Collapsed : Visibility.Visible;
                    ac.Content = gizle ? "Karantinayı Göster" : "Karantinayı Gizle";
                    if (dosyalar.Children.Count == 0)
                        DosyalariDiz(dosyalar, x);
                };
                dugme.Children.Add(ac);
            }
            dugme.Children.Add(geri);

            var n = new List<string>();
            if (x.Karantina > 0)
                n.Add(S(x.Karantina) + " dosya karantinada");
            if (x.Silinen > 0)
                n.Add(S(x.Silinen) + " kilitli virüs silindi");
            if (x.Gorunur > 0)
                n.Add(S(x.Gorunur) + " öge görünür yapıldı");
            if (x.Tasinan > 0)
                n.Add(S(x.Tasinan) + " öge taşındı");
            if (x.Ayar > 0)
                n.Add(S(x.Ayar) + " ayar onarıldı");
            var yazi = new StackPanel();
            yazi.Children.Add(
                new TextBlock
                {
                    Text = x.Tarih.ToString("d MMMM yyyy HH:mm", Tr) + (string.IsNullOrEmpty(x.Bellek) ? "" : "  " + x.Bellek),
                    FontSize = 18,
                    FontWeight = FontWeights.Bold,
                    TextWrapping = TextWrapping.Wrap,
                }
            );
            yazi.Children.Add(
                new TextBlock
                {
                    Text = n.Count > 0 ? string.Join(", ", n) : "Yalnız aşı kondu",
                    FontSize = 15,
                    Foreground = Boya("Ikincil"),
                    Margin = new Thickness(0, 4, 0, 0),
                    TextWrapping = TextWrapping.Wrap,
                }
            );
            var ust = new DockPanel();
            ust.Children.Add(dugme);
            ust.Children.Add(yazi);
            var hepsi = new StackPanel();
            hepsi.Children.Add(ust);
            hepsi.Children.Add(dosyalar);
            return new Border
            {
                Background = Boya("Yuzey"),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 15, 14, 15),
                Margin = new Thickness(0, 0, 0, 10),
                Child = hepsi,
            };
        }

        void DosyalariDiz(StackPanel p, Temizleyici.Oturum x)
        {
            foreach (var d in x.Dosyalar.Take(200))
            {
                var q = d;
                var satir = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var b = new Button
                {
                    Style = (Style)W.FindResource("YanDugme"),
                    Background = Brushes.White,
                    FontSize = 14,
                    Padding = new Thickness(12, 6, 12, 6),
                    Content = "Yerine Koy",
                };
                DockPanel.SetDock(b, Dock.Right);
                b.Click += delegate
                {
                    YerineKoy(x, q, b);
                };
                var y = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
                y.Children.Add(
                    new TextBlock
                    {
                        Text = d.Yol,
                        FontSize = 15,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        ToolTip = d.Yol,
                    }
                );
                y.Children.Add(
                    new TextBlock
                    {
                        Text = d.Kanit,
                        FontSize = 14,
                        Foreground = Boya("Ikincil"),
                        TextWrapping = TextWrapping.Wrap,
                    }
                );
                satir.Children.Add(b);
                satir.Children.Add(y);
                p.Children.Add(satir);
            }
            if (x.Dosyalar.Count > 200)
                Metin(p, "ve " + S(x.Dosyalar.Count - 200) + " dosya daha", false);
        }

        void YerineKoy(Temizleyici.Oturum x, Temizleyici.Kayitli d, Button b)
        {
            if (
                MessageBox.Show(
                    W,
                    d.Yol
                        + "\n\n"
                        + (
                            d.Kesin
                                ? "Bu dosya kesin virüs olarak tanındı. Yerine konursa yeniden çalışabilir; yalnız yanlışlıkla alındığından eminseniz sürdürün."
                                : "Dosya karantinadan çıkarılıp yerine konacak."
                        )
                        + "\n\nDevam edilsin mi?",
                    Adi,
                    MessageBoxButton.YesNo,
                    d.Kesin ? MessageBoxImage.Warning : MessageBoxImage.Question
                ) != MessageBoxResult.Yes
            )
                return;
            b.IsEnabled = false;
            Arkada(
                delegate
                {
                    return new Temizleyici(o).TekGeriKoy(x.Klasor, d);
                },
                delegate(string y)
                {
                    b.Content = "Yerine Kondu";
                    b.ToolTip = y;
                },
                delegate(Exception e)
                {
                    b.IsEnabled = true;
                    MessageBox.Show(W, "Dosya yerine konamadı: " + e.Message, Adi, MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            );
        }

        void GeriAl(Temizleyici.Oturum x)
        {
            if (
                MessageBox.Show(
                    W,
                    x.Tarih.ToString("d MMMM yyyy HH:mm", Tr)
                        + " temizliği geri alınacak:\n\nGörünür yapılan dosyalar yeniden gizlenir, taşınanlar eski yerine döner, ayarlar önceki değerini alır. Kesin virüsler karantinada kalır.\n\nDevam edilsin mi?",
                    Adi,
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question
                ) != MessageBoxResult.Yes
            )
                return;
            GeriAlBasla(x.Klasor);
        }

        internal void GeriAlBasla(string klasor)
        {
            kapatmaNotu = "Geri alma sürüyor. Şimdi kapatılırsa yarım kalır; aynı sayfadan yeniden başlatıp tamamlayabilirsiniz.";
            Basla("Geri Alınıyor", "adım tamamlandı", "", "");
            harita.Sifirla();
            D("Durdur").IsEnabled = false; // yarıda kesmek dosyaları karışık bırakır
            Arkada(
                delegate
                {
                    var t = new Temizleyici(o);
                    t.Ilerledi = delegate(int i, int n, Bulgu b)
                    {
                        Interlocked.Exchange(ref nBir, i);
                        if (i % 32 == 0 || i == n)
                            harita.Doldur((double)i / n);
                    };
                    return t.GeriAl(klasor, false);
                },
                delegate(GeriAlmaSonucu h)
                {
                    IsBitti();
                    bool yok = h.TakiliDegil.Count > 0;
                    var p = SonucAc(
                        h.Tamam ? Yesil : Mavi,
                        h.Tamam ? "Temizlikten önceki hâline döndü." : "Geri alma tamamlanmadı; yeniden denenebilir.",
                        h.Tamam ? "Geri Alındı"
                            : yok ? "Bellek Takılı Değil"
                            : S(h.Hatalar.Count) + " Öge Geri Alınamadı",
                        yok
                            ? "Temizlik şu bellekte yapılmıştı: "
                                + string.Join(", ", h.TakiliDegil)
                                + ". Belleği takıp yeniden deneyin; bilgisayardaki değişiklikler geri alındı."
                            : ""
                    );
                    SatirEkle(p, h.Yapilan, "değişiklik geri alındı");
                    SatirEkle(p, h.KarantinadaKalan, "kesin virüs karantinada bırakıldı");
                    Kisalt(p, h.Notlar, 10, false);
                    Kisalt(p, h.Hatalar, 20, true);
                    SonucDugmeler(
                        "Kayıtlara Dön",
                        delegate
                        {
                            Git("GGeri", Mod.Geri);
                        }
                    );
                },
                Hata
            );
        }
    }
}

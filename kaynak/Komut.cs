using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace MusallatSilici
{
    /// Penceresiz kullanım: sınıf ve ofis bilgisayarlarında betikle çalıştırmak ve denemek için.
    /// Çıkış kodu: 0 temiz, 1 virüs var ya da kaldı, 2 yanlış kullanım, 3 hata, 4 bakılamayan yer var.
    static class Komut
    {
        const string Yardim =
            "Kullanım:\r\n  MusallatSilici tara <sürücü ya da klasör>...\r\n  MusallatSilici temizle <sürücü ya da klasör>... [--asi]\r\n  MusallatSilici goster <sürücü ya da klasör>...   (yalnız gizlenenleri görünür yapar)\r\n  MusallatSilici geri-al <oturum klasörü>\r\n  MusallatSilici geri-koy <oturum klasörü> <dosyanın eski yolu>   (karantinadaki tek dosyayı yerine koyar)\r\n  MusallatSilici kurtar \\\\.\\E: <hedef klasör> [--hizli] [--belgeler] [--hepsi]";

        public static int Calistir(string[] a, TextWriter w)
        {
            string komut = a[0].TrimStart('/', '-').ToLowerInvariant(),
                dk = null,
                dr = null,
                liste = null,
                engel = null;
            int kes = 0,
                kes2 = 0;
            var yol = new List<string>();
            var b = new HashSet<string>();
            for (int i = 1; i < a.Length; i++)
            {
                if (a[i] == "--deneme" && i + 2 < a.Length)
                {
                    dk = a[++i];
                    dr = a[++i];
                }
                else if (a[i] == "--liste" && i + 1 < a.Length)
                    liste = a[++i];
                else if (a[i] == "--engel" && i + 1 < a.Length)
                    engel = a[++i]; // yalnız denemede: bu desene uyan dosyalar antivirüs kilidindeymiş gibi davranır
                else if (a[i] == "--kes" && i + 1 < a.Length)
                    kes = int.Parse(a[++i], CultureInfo.InvariantCulture); // yalnız denemede: temizlikte bu kadar ögeden, kurtarmada bu kadar milisaniyeden sonra Durdur
                else if (a[i] == "--kes2" && i + 1 < a.Length)
                    kes2 = int.Parse(a[++i], CultureInfo.InvariantCulture); // yalnız denemede: ikinci Durdur
                else if (a[i].StartsWith("--", StringComparison.Ordinal))
                    b.Add(a[i]);
                else
                    yol.Add(a[i]);
            }
            var o = dk != null ? Ortam.DenemeOrtami(dk, dr) : Ortam.Gercek();
            if (o.Deneme && engel != null)
            {
                var r = new Regex(engel, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                o.OkumaEngeli = y => r.IsMatch(y) ? 225 : 0;
            }
            var iptal = new CancellationTokenSource();
            if (kes > 0 && komut != "temizle")
                iptal.CancelAfter(kes);

            switch (komut)
            {
                case "tara":
                case "temizle":
                case "goster":
                    if (yol.Count == 0)
                    {
                        w.WriteLine(Yardim);
                        return 2;
                    }
                    yol = yol.Select(y =>
                            y.Length == 2 && y[1] == ':' ? y + "\\"
                            : y.StartsWith(@"\\?\", StringComparison.Ordinal) ? y.Substring(4)
                            : Path.GetFullPath(y)
                        )
                        .ToList();
                    foreach (string y in yol)
                        if (y.Length > 3 && !Dosya.KlasorVar(y))
                        {
                            w.WriteLine("HATA bulunamadı: " + y);
                            return 4;
                        }
                    return komut == "tara" ? Tara(o, yol, b, liste, w, iptal.Token)
                        : komut == "goster" ? Goster(o, yol, b, w)
                        : Temizle(o, yol, b, liste, w, iptal, kes);
                case "geri-al":
                    if (yol.Count != 1)
                    {
                        w.WriteLine(Yardim);
                        return 2;
                    }
                    var g = new Temizleyici(o).GeriAl(yol[0], b.Contains("--virusler-de"));
                    foreach (string x in g.Hatalar)
                        w.WriteLine("HATA " + x);
                    foreach (string x in g.Notlar)
                        w.WriteLine("NOT " + x);
                    foreach (string x in g.TakiliDegil)
                        w.WriteLine("TAKILI DEGIL " + x);
                    w.WriteLine(
                        "GERIALINDI yapilan={0} karantinada={1} hata={2} tamam={3}",
                        g.Yapilan,
                        g.KarantinadaKalan,
                        g.Hatalar.Count,
                        g.Tamam
                    );
                    return g.Tamam ? 0 : 3;
                case "geri-koy":
                    if (yol.Count != 2)
                    {
                        w.WriteLine(Yardim);
                        return 2;
                    }
                    var ot = Temizleyici
                        .Oturumlar(o.KarantinaBul())
                        .FirstOrDefault(x => x.Klasor.Equals(yol[0], StringComparison.OrdinalIgnoreCase));
                    var ds = ot == null ? null : ot.Dosyalar.FirstOrDefault(x => x.Yol.Equals(yol[1], StringComparison.OrdinalIgnoreCase));
                    if (ds == null)
                    {
                        w.WriteLine("HATA karantinada yok");
                        return 3;
                    }
                    w.WriteLine("KONDU " + new Temizleyici(o).TekGeriKoy(ot.Klasor, ds));
                    return 0;
                case "kurtar":
                    if (yol.Count != 2)
                    {
                        w.WriteLine(Yardim);
                        return 2;
                    }
                    var iptal2 = new CancellationTokenSource();
                    if (kes2 > 0)
                        iptal2.CancelAfter(kes2);
                    return Kurtar(yol, b, w, iptal.Token, iptal2.Token);
                case "denet":
                    return Denetle(yol, w);
                default:
                    w.WriteLine(Yardim);
                    return 2;
            }
        }

        static TaramaSonucu Tara(Ortam o, List<string> y, HashSet<string> b, bool gizli, CancellationToken ip)
        {
            return new Tarayici(o, y)
            {
                FlashGibi = b.Contains("--flas"),
                SistemDahil = !gizli && !b.Contains("--sistemsiz"),
                GizliKipi = gizli,
                Iptal = ip,
            }.Tara();
        }

        static int Tara(Ortam o, List<string> yol, HashSet<string> b, string liste, TextWriter w, CancellationToken ip)
        {
            var s = Tara(o, yol, b, b.Contains("--gizli"), ip);
            Yaz(w, s, liste);
            return s.VirusVar ? 1
                : s.Eksiksiz ? 0
                : 4;
        }

        static int Temizle(Ortam o, List<string> yol, HashSet<string> b, string liste, TextWriter w, CancellationTokenSource iptal, int kes)
        {
            var s = Tara(o, yol, b, false, CancellationToken.None);
            Yaz(w, s, liste);
            var t = new Temizleyici(o) { Iptal = iptal.Token };
            if (kes > 0)
                t.Ilerledi = (i, n, x) =>
                {
                    if (i >= kes)
                        iptal.Cancel();
                };
            TemizlikSonucu r;
            int asi = 0;
            var sw = Stopwatch.StartNew();
            try
            {
                r = t.Temizle(s.Bulgular.Where(x => x.Secili), s.Birimler);
                if (b.Contains("--asi"))
                    asi = t.Asila(b.Contains("--flas") ? yol : s.Bellekler, true);
            }
            finally
            {
                t.Bitir();
            }
            w.WriteLine(
                "TEMIZLIK karantina={0} gorunur={1} tasinan={2} ayar={3} surec={4} html={5} hosts={6} asi={7} acilista={8} hata={9} avsilinen={10} baskasi={11} yonetici={12} atlanan={13} iptal={14} sure={15:0.0}sn",
                r.Karantinada,
                r.Gorunur,
                r.Tasinan,
                r.Ayar,
                r.Surec,
                r.Html,
                r.HostsSatiri,
                asi,
                r.AcilistaSilinecek,
                r.Hatalar.Count,
                r.AvSilinen,
                r.BaskasiKaldirdi,
                r.YoneticiGerek,
                r.Atlanan,
                r.Iptal,
                sw.Elapsed.TotalSeconds
            );
            foreach (string h in r.Hatalar.Take(50))
                w.WriteLine("HATA " + h);
            foreach (string h in r.YazmaKilitli)
                w.WriteLine("YAZMA KILITLI " + h);
            w.WriteLine("OTURUM " + r.OturumKlasoru);
            var d = Tara(o, yol, b, false, CancellationToken.None);
            var kalan = d.Bulgular.Where(x => x.Secili).ToList();
            w.WriteLine("DOGRULAMA kalan={0}", kalan.Count);
            foreach (var x in kalan.Take(50))
                w.WriteLine("KALAN " + x.Tur + "\t" + x.Yol);
            return d.VirusVar ? 1
                : d.Eksiksiz && r.Kusursuz ? 0
                : 4;
        }

        static int Goster(Ortam o, List<string> yol, HashSet<string> b, TextWriter w)
        {
            var s = Tara(o, yol, b, true, CancellationToken.None);
            var l = s.Bulgular.Where(x => x.Secili && TaramaSonucu.Gizleme(x.Tur)).ToList();
            var t = new Temizleyici(o);
            TemizlikSonucu r;
            try
            {
                r = t.Temizle(l, s.Birimler);
            }
            finally
            {
                t.Bitir();
            }
            w.WriteLine(
                "GOSTER bulunan={0} gorunur={1} tasinan={2} hata={3} virus={4}",
                l.Count,
                r.Gorunur,
                r.Tasinan,
                r.Hatalar.Count,
                s.VirusVar
            );
            foreach (string h in r.Hatalar.Take(50))
                w.WriteLine("HATA " + h);
            w.WriteLine("OTURUM " + r.OturumKlasoru);
            return s.VirusVar ? 1
                : r.Kusursuz && s.Eksiksiz ? 0
                : 4;
        }

        static int Kurtar(List<string> yol, HashSet<string> b, TextWriter w, CancellationToken ip, CancellationToken ip2)
        {
            var sw = Stopwatch.StartNew();
            var k = new Kurtarici(yol[0])
            {
                YazmaIptal = ip2,
                HerTur = !b.Contains("--belgeler"),
                DerinTarama = !b.Contains("--hizli"),
                SaglamlarDa = b.Contains("--hepsi"),
                Iptal = ip,
            };
            var r = k.Calistir(Path.GetFullPath(yol[1]));
            w.WriteLine(
                "KURTARMA sistem={0} bulunan={1} yazilan={2} tekrar={3} bozuk={4} yazilamayan={5} yeryok={6} program={7} okunamayan={8} iptal={9} sure={10:0.0}sn",
                r.DosyaSistemi,
                r.Bulunan,
                r.Yazilan,
                r.Tekrar,
                r.Bozuk,
                r.Yazilamayan,
                r.YerYok,
                r.ProgramAtlanan,
                r.OkunamayanBayt,
                r.Iptal,
                sw.Elapsed.TotalSeconds
            );
            w.WriteLine("DURUM " + string.Join(" ", r.Durumlar.Select(x => x.Key + "=" + x.Value)));
            w.WriteLine("TUR " + string.Join(" ", r.Turler.OrderByDescending(x => x.Value).Select(x => x.Key + "=" + x.Value)));
            foreach (string n in r.Notlar)
                w.WriteLine("NOT " + n);
            return r.Koptu || r.YerYok > 0 || r.Yazilamayan > 0 ? 3 : 0;
        }

        /// Yalnız denemede: içerik denetçisini duran gerçek dosyalarda ölçer. Sağlam dosyaya "yarım" demesi de bir kusurdur.
        static int Denetle(List<string> yol, TextWriter w)
        {
            var say = new SortedDictionary<string, int[]>();
            var yigin = new Stack<string>(yol);
            while (yigin.Count > 0)
            {
                string k = yigin.Pop();
                Exception h;
                foreach (var g in Dosya.Listele(k, out h))
                {
                    if (g.Klasor)
                    {
                        if (!g.Baglanti)
                            yigin.Push(g.Yol);
                        continue;
                    }
                    string u = Dosya.Uzanti(g.Ad);
                    if (
                        !Kurtarici.Belgeler.Contains(u)
                        || g.Boyut == 0
                        || g.Boyut > 300 << 20
                        || g.Bulutta
                        || g.Ad.StartsWith("~$", StringComparison.Ordinal)
                    )
                        continue;
                    Hukum d;
                    try
                    {
                        using (var f = Dosya.OkuAc(g.Yol))
                            d = Denet.Bak(f, u);
                    }
                    catch (IOException)
                    {
                        continue;
                    }
                    int[] n;
                    if (!say.TryGetValue(u, out n))
                        say[u] = n = new int[4];
                    n[(int)d.D]++;
                    if (d.D > Durum.Denetlenemedi)
                    {
                        w.WriteLine(d.D + "\t" + g.Boyut + "\t" + g.Yol);
                        w.Flush();
                    }
                }
            }
            foreach (var x in say)
                w.WriteLine(
                    "{0,-7} sağlam={1} denetlenemedi={2} yarım={3} bozuk={4}",
                    x.Key,
                    x.Value[0],
                    x.Value[1],
                    x.Value[2],
                    x.Value[3]
                );
            return 0;
        }

        static void Yaz(TextWriter w, TaramaSonucu s, string liste)
        {
            w.WriteLine(
                "TARAMA dosya={0} klasor={1} sure={2:0.0}sn virus={3} bulasma={4} okunamayanklasor={5} okunamayanprogram={6} eksiksiz={7} kapali={8}",
                s.DosyaSayisi,
                s.KlasorSayisi,
                s.Sure.TotalSeconds,
                s.VirusVar,
                s.BulasmaTarihi == null ? "-" : s.BulasmaTarihi.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                s.OkunamayanKlasor,
                s.OkunamayanProgram,
                s.Eksiksiz,
                s.BellekteKapali
            );
            foreach (
                var g in s.Bulgular.GroupBy(x =>
                    x.Tur + "/" + x.Kesinlik + (x.Kilitli ? "/kilitli" : "") + (x.Secili ? "" : " (seçili değil)")
                )
            )
                w.WriteLine("  " + g.Key + " = " + g.Count());
            foreach (var k in s.Acilamayan)
                w.WriteLine("  BAKILAMADI " + k.Yol + " " + k.Acilamadi);
            foreach (string n in s.Notlar)
                w.WriteLine("  NOT " + n);
            if (liste != null)
                File.WriteAllLines(
                    liste,
                    s.Bulgular.Select(x => x.Tur + "\t" + x.Kesinlik + "\t" + x.Secili + "\t" + x.Yol + "\t" + x.Kanit),
                    new UTF8Encoding(false)
                );
        }
    }

    /// Denemeler için ayrı konsol programının girişi (asıl program Program.cs'den başlar).
    static class KomutGiris
    {
        static int Main(string[] a)
        {
            Console.OutputEncoding = new UTF8Encoding(false);
            string k = Environment.GetEnvironmentVariable("MUSALLAT_KULTUR");
            if (k != null)
                CultureInfo.DefaultThreadCurrentCulture = Thread.CurrentThread.CurrentCulture = new CultureInfo(k);
            try
            {
                return Komut.Calistir(a.Length == 0 ? new[] { "yardim" } : a, Console.Out);
            }
            catch (IOException e)
            {
                Console.WriteLine("HATA " + e.Message);
                return 3;
            }
        }
    }
}

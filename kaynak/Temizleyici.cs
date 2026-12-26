using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace MusallatSilici
{
    /// Yapılan her değişikliğin geri alınabilir kaydı. Satır, işlem yapılmadan önce yazılır.
    class Gunluk : IDisposable
    {
        public readonly string Klasor,
            Dosyasi;
        readonly FileStream f;
        int bekleyen;

        public Gunluk(string kok)
        {
            string ad = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            Klasor = Path.Combine(kok, "Oturumlar", ad);
            for (int i = 2; Dosya.Var(Klasor); i++)
                Klasor = Path.Combine(kok, "Oturumlar", ad + "-" + i);
            Dosya.KlasorAc(Klasor);
            Dosyasi = Path.Combine(Klasor, "gunluk.tsv");
            f = new FileStream(Dosyasi, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
        }

        static string K(object o)
        {
            return (o == null ? "" : o.ToString()).Replace("%", "%25").Replace("\t", "%09").Replace("\r", "%0D").Replace("\n", "%0A");
        }

        static string C(string x)
        {
            return x.Replace("%0A", "\n").Replace("%0D", "\r").Replace("%09", "\t").Replace("%25", "%");
        }

        /// Her satır hemen Windows'a verilir. "hemen" istenirse diske de zorlanır; binlerce küçük işlemde bu topluca yapılır, yoksa eski disklerde dakikalar sürer.
        public void Yaz(bool hemen, params object[] p)
        {
            byte[] b = new UTF8Encoding(false).GetBytes(string.Join("\t", p.Select(K)) + "\r\n");
            f.Write(b, 0, b.Length);
            if (hemen || ++bekleyen >= 256)
            {
                f.Flush(true);
                bekleyen = 0;
            }
            else
                f.Flush();
        }

        public void Dispose()
        {
            try
            {
                f.Flush(true);
            }
            catch (IOException) { }
            f.Dispose();
        }

        public static List<string[]> Oku(string dosya)
        {
            var l = new List<string[]>();
            using (var g = new FileStream(dosya, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var o = new StreamReader(g, Encoding.UTF8))
            {
                string s;
                while ((s = o.ReadLine()) != null)
                    if (s.Length > 0)
                        l.Add(s.Split('\t').Select(C).ToArray());
            }
            return l;
        }
    }

    /// Şüpheli dosyalar silinmez: çalışamayacak biçimde kodlanıp saklanır, geri okunup doğrulanır, ondan sonra yerinden kaldırılır.
    class Karantina
    {
        readonly string kok;
        const byte Anahtar = 0xA7;

        public Karantina(string k)
        {
            kok = Path.Combine(k, "Karantina");
            Dosya.KlasorAc(kok);
        }

        string Yer(string sha)
        {
            return Path.Combine(kok, sha + ".karantina");
        }

        /// Açık tutamaçtaki dosyanın yedeğini alır. Taramadan sonra içerik değişmişse dokunmaz.
        public string Al(SafeFileHandle h, string beklenen)
        {
            // Akış burada kapatılmaz, tutamaç çağıranındır; sonlandırıcı da araya girip kapatmasın.
            var g = new FileStream(h, FileAccess.Read, 1);
            GC.SuppressFinalize(g);
            string sha;
            using (var o = Dosya.Ozetci())
            {
                g.Position = 0;
                sha = Dosya.Onalti(o.ComputeHash(g));
            }
            if (beklenen != null && sha != beklenen)
                throw new IOException("Dosya taramadan sonra değişmiş, dokunulmadı");
            string y = Yer(sha);
            if (!Dosya.DosyaVar(y) || Coz(sha, null) != sha)
            {
                using (var c = Dosya.YazAc(y))
                {
                    g.Position = 0;
                    Cevir(g, c);
                    c.Flush(true);
                } // yedek diske inmeden asıl dosya silinmez
                if (Coz(sha, null) != sha)
                {
                    try
                    {
                        Dosya.Sil(y);
                    }
                    catch (IOException) { }
                    throw new IOException("Karantina kopyası doğrulanamadı, dosyaya dokunulmadı");
                }
            }
            return sha;
        }

        public string Al(string yol)
        {
            using (var f = Dosya.OkuAc(yol))
                return Al(f.SafeFileHandle, null);
        }

        static void Cevir(Stream g, Stream c)
        {
            var b = new byte[65536];
            int n;
            while ((n = g.Read(b, 0, b.Length)) > 0)
            {
                for (int i = 0; i < n; i++)
                    b[i] ^= Anahtar;
                c.Write(b, 0, n);
            }
        }

        /// Kopyayı çözer; hedef verilirse oraya yazar. Çözülen içeriğin özetini döndürür.
        public string Coz(string sha, Stream hedef)
        {
            using (var h = Dosya.Ozetci())
            using (var g = Dosya.OkuAc(Yer(sha)))
            {
                var b = new byte[65536];
                int n;
                while ((n = g.Read(b, 0, b.Length)) > 0)
                {
                    for (int i = 0; i < n; i++)
                        b[i] ^= Anahtar;
                    h.TransformBlock(b, 0, n, b, 0);
                    if (hedef != null)
                        hedef.Write(b, 0, n);
                }
                h.TransformFinalBlock(b, 0, 0);
                return Dosya.Onalti(h.Hash);
            }
        }

        /// Özeti tutmayan kopyadan asla dosya üretilmez.
        public byte[] Icerik(string sha)
        {
            using (var m = new MemoryStream())
            {
                if (Coz(sha, m) != sha)
                    throw new IOException("Karantinadaki kopya bozulmuş");
                return m.ToArray();
            }
        }
    }

    class TemizlikSonucu
    {
        public int Karantinada,
            AvSilinen,
            BaskasiKaldirdi,
            Gorunur,
            Tasinan,
            Ayar,
            Surec,
            Html,
            HostsSatiri,
            AcilistaSilinecek,
            YoneticiGerek,
            Atlanan,
            GizliBirakilan;
        public string OturumKlasoru;
        public bool YenidenBaslat,
            Iptal,
            DenetimliKlasor;
        public List<string> Hatalar = new List<string>(),
            YazmaKilitli = new List<string>();
        public TaramaSonucu Dogrulama;
        public bool Kusursuz
        {
            get { return Hatalar.Count == 0 && YazmaKilitli.Count == 0 && Atlanan == 0 && !Iptal; }
        }
    }

    class GeriAlmaSonucu
    {
        public int Yapilan,
            KarantinadaKalan;
        public List<string> Hatalar = new List<string>(),
            Notlar = new List<string>(),
            TakiliDegil = new List<string>();
        public bool Tamam
        {
            get { return Hatalar.Count == 0 && TakiliDegil.Count == 0; }
        }
    }

    class Temizleyici
    {
        /// Bayt kaybı olmayan tek baytlık kodlama: hosts dosyasındaki yabancı harfli notlar hangi dilde olursa olsun aynen kalır.
        public static readonly Encoding HostsKod = Encoding.GetEncoding(28591);
        readonly Ortam o;
        public Action<int, int, Bulgu> Ilerledi = delegate { };
        public CancellationToken Iptal;
        Gunluk g;
        Karantina kar;
        TemizlikSonucu r;
        Dictionary<char, string> birimler;

        public Temizleyici(Ortam ortam)
        {
            o = ortam;
        }

        static char Harf(string yol)
        {
            return yol != null && yol.Length > 2 && yol[1] == ':' ? char.ToUpperInvariant(yol[0]) : '\0';
        }

        void OturumAc()
        {
            if (g != null)
                return;
            g = new Gunluk(o.KarantinaAc());
            r.OturumKlasoru = g.Klasor;
            g.Yaz(true, "SURUM", "2");
        }

        void BirimYaz(char h)
        {
            if (h == '\0' || !yazilanBirim.Add(h))
                return;
            string et = "";
            try
            {
                et = new DriveInfo(h + ":\\").VolumeLabel;
            }
            catch (Exception) { }
            g.Yaz(true, "BIRIM", h, Surucu.Seri(h + ":\\"), et);
        }

        readonly HashSet<char> yazilanBirim = new HashSet<char>();

        public TemizlikSonucu Temizle(IEnumerable<Bulgu> secili, Dictionary<char, string> taramadakiBirimler)
        {
            r = new TemizlikSonucu();
            birimler = taramadakiBirimler ?? new Dictionary<char, string>();
            OturumAc();
            kar = new Karantina(o.KarantinaAc());
            // Sıra önemli: virüs çalışırken silinirse kendini geri kopyalar; Kayıt Defteri açılınca da başlangıç kaydını geçici olarak saklar.
            var l = secili.OrderBy(b => Sira(b.Tur)).ThenByDescending(b => TaramaSonucu.Gizleme(b.Tur) ? b.Yol.Length : 0).ToList();
            int i = 0;
            var kapali = new HashSet<char>();
            foreach (char h in l.Where(b => b.Kovan == null).Select(b => Harf(b.Yol)).Where(h => h != '\0').Distinct())
            {
                if (!AyniBirim(h))
                {
                    kapali.Add(h);
                    r.Hatalar.Add(
                        h + ": sürücüsündeki bellek taramadan sonra çıkarılmış ya da değiştirilmiş; dokunulmadı. Yeniden tarayın."
                    );
                }
                else if (Surucu.YazmaKilitli(h + ":\\"))
                {
                    kapali.Add(h);
                    r.YazmaKilitli.Add(h + ":");
                }
                else
                    BirimYaz(h);
            }
            foreach (var b in l)
            {
                if (Iptal.IsCancellationRequested)
                {
                    r.Iptal = true;
                    r.Atlanan += l.Count - i;
                    break;
                }
                char h = b.Kovan == null ? Harf(b.Yol) : '\0';
                i++;
                Ilerledi(i, l.Count, b);
                if (kapali.Contains(h))
                {
                    r.Atlanan++;
                    continue;
                }
                try
                {
                    Uygula(b);
                }
                catch (UnauthorizedAccessException e)
                {
                    if (!o.Yonetici)
                        r.YoneticiGerek++;
                    else
                        Hata(b, e.Message);
                }
                catch (DosyaHatasi e)
                {
                    if (h != '\0' && !AyniBirim(h))
                    {
                        kapali.Add(h);
                        r.Hatalar.Add(h + ": sürücüsü temizlik sürerken çıkarıldı; kalan ögelere bakılamadı");
                        r.Atlanan++;
                        continue;
                    }
                    if (e.Kod == 19)
                    {
                        kapali.Add(h);
                        if (!r.YazmaKilitli.Contains(h + ":"))
                            r.YazmaKilitli.Add(h + ":");
                        r.Atlanan++;
                        continue;
                    }
                    bool denetimli = (e.Kod == 5 || e.Kod == 2) && o.DenetimliKlasor();
                    if (denetimli)
                        r.DenetimliKlasor = true;
                    if (e.Kod == 5 && !denetimli && !o.Yonetici && o.WindowsKok.Length > 0 && h == Harf(o.WindowsKok))
                    {
                        r.YoneticiGerek++;
                        continue;
                    }
                    Hata(b, e.Message);
                }
                catch (Exception e)
                {
                    Hata(b, e.Message);
                }
            }
            Kabuk.Yenile();
            return r;
        }

        void Hata(Bulgu b, string m)
        {
            if (r.Hatalar.Count < 500)
                r.Hatalar.Add(b.Yol + ": " + m);
            else
                r.Atlanan++;
        }

        bool AyniBirim(char h)
        {
            string s;
            return !birimler.TryGetValue(h, out s) || Surucu.Seri(h + ":\\") == s;
        }

        static int Sira(Tur t)
        {
            switch (t)
            {
                case Tur.Surec:
                    return 0;
                case Tur.VirusKopyasi:
                    return 1;
                case Tur.RamnitExe:
                    return 2;
                case Tur.RamnitHtml:
                    return 4;
                case Tur.Kayit:
                    return 5;
                case Tur.Hosts:
                    return 6;
                case Tur.GizliOge:
                case Tur.SaltOkunur:
                    return 7;
                case Tur.AdsizKlasor:
                case Tur.KilikKlasor:
                    return 8;
                default:
                    return 3;
            }
        }

        void Uygula(Bulgu b)
        {
            switch (b.Tur)
            {
                case Tur.Surec:
                    SurecBitir(b);
                    break;
                case Tur.VirusKopyasi:
                case Tur.RamnitExe:
                case Tur.Autorun:
                case Tur.SahteKisayol:
                case Tur.Betik:
                case Tur.Kalinti:
                    KarantinayaAl(b, true);
                    break;
                case Tur.Kilik:
                    KarantinayaAl(b, true);
                    Goster(Dosya.Ust(b.Yol));
                    break;
                case Tur.KilikKlasor:
                    KimlikSok(b.Yol);
                    break;
                case Tur.SaltOkunur:
                    Goster(b.Yol);
                    break;
                case Tur.RamnitHtml:
                    HtmlOnar(b);
                    break;
                case Tur.Kayit:
                    KayitOnar(b);
                    break;
                case Tur.Hosts:
                    HostsOnar(b);
                    break;
                case Tur.GizliOge:
                    if (Goster(b.Yol))
                        r.Gorunur++;
                    break;
                case Tur.AdsizKlasor:
                    Bosalt(b.Yol);
                    break;
            }
        }

        void SurecBitir(Bulgu b)
        {
            Process p;
            try
            {
                p = Process.GetProcessById(b.SurecNo);
            }
            catch (ArgumentException)
            {
                return;
            } // kendiliğinden kapanmış
            using (p)
            {
                string y = Tarayici.SurecYolu(b.SurecNo);
                if (y == null || !y.Equals(b.Yol, StringComparison.OrdinalIgnoreCase))
                    return; // numara başka sürece geçmiş
                g.Yaz(false, "SUREC", y);
                p.Kill();
                p.WaitForExit(4000);
                r.Surec++;
            }
        }

        void KarantinayaAl(Bulgu b, bool say)
        {
            uint oz = Dosya.Oznitelik(b.Yol);
            if (oz == Dosya.Yok)
            {
                Yok(b);
                return;
            }
            if (b.Kilitli)
            {
                KilitliyiKaldir(b, oz);
                return;
            }
            for (int deneme = 0; ; deneme++)
                try
                {
                    using (var h = Dosya.SilmekIcinAc(b.Yol))
                    {
                        string sha = kar.Al(h, b.Sha256);
                        g.Yaz(b.Kesinlik != Kesinlik.Kesin, "KARANTINA", sha, b.Yol, oz, b.Kesinlik, b.Kanit);
                        Dosya.TutamactanSil(h, b.Yol, oz);
                    }
                    if (say)
                        r.Karantinada++;
                    return;
                }
                catch (DosyaHatasi e)
                {
                    // Kilit asıl dosyadaysa: karantina kopyası kilitlenmişse asıl dosyaya dokunulmaz.
                    if (e.Kod == 225 || e.Kod == 226)
                    {
                        if (!b.Yol.Equals(e.Yol, StringComparison.OrdinalIgnoreCase))
                            throw;
                        KilitliyiKaldir(b, oz);
                        return;
                    }
                    if ((e.Kod == 2 || e.Kod == 3) && Dosya.Oznitelik(b.Yol) == Dosya.Yok)
                    {
                        Yok(b);
                        return;
                    }
                    if (e.Kod != 5 && e.Kod != 32)
                        throw;
                    if (deneme == 0 && TutaniBitir(b.Yol))
                        continue;
                    string s = kar.Al(b.Yol);
                    if (b.Sha256 != null && s != b.Sha256)
                        throw;
                    g.Yaz(true, "ACILISTA", s, b.Yol, oz, b.Kesinlik, b.Kanit);
                    if (!Dosya.AcilistaSil(b.Yol))
                        throw;
                    r.AcilistaSilinecek++;
                    r.YenidenBaslat = true;
                    return;
                }
        }

        /// Dosya artık yok: bellek hâlâ takılıysa antivirüs bizden önce kaldırmıştır, değilse bu bir hatadır.
        void Yok(Bulgu b)
        {
            char h = Harf(b.Yol);
            if (h != '\0' && !Dosya.KlasorVar(h + ":\\"))
                throw new DosyaHatasi(3, "Bellek çıkarılmış ya da bağlantısı kopmuş", b.Yol);
            r.BaskasiKaldirdi++;
        }

        /// Antivirüsün kilitlediği dosyanın içi okunamadığı için yedeği alınamaz. Listede ayrıca belirtilir ve doğrudan silinir.
        void KilitliyiKaldir(Bulgu b, uint oz)
        {
            g.Yaz(false, "AVSILINDI", b.Yol, b.Kanit);
            try
            {
                if ((oz & 1) != 0)
                    Dosya.OzYaz(b.Yol, 0x80);
                Dosya.Sil(b.Yol);
                r.AvSilinen++;
            }
            catch (DosyaHatasi)
            {
                if (Dosya.Oznitelik(b.Yol) != Dosya.Yok)
                    throw;
                r.BaskasiKaldirdi++;
            }
        }

        /// Silinemeyen virüs dosyası o anda çalışıyordur; yalnız tam olarak o dosyadan başlamış süreçler kapatılır.
        bool TutaniBitir(string yol)
        {
            bool v = false;
            foreach (var p in Process.GetProcesses())
                using (p)
                    try
                    {
                        string y = Tarayici.SurecYolu(p.Id);
                        if (y == null || !y.Equals(yol, StringComparison.OrdinalIgnoreCase))
                            continue;
                        g.Yaz(false, "SUREC", y);
                        p.Kill();
                        p.WaitForExit(4000);
                        r.Surec++;
                        v = true;
                    }
                    catch (Exception) { }
            return v;
        }

        void HtmlOnar(Bulgu b)
        {
            byte[] v = Dosya.Oku(b.Yol, 64 * 1024 * 1024),
                t = Imza.RamnitAyikla(v);
            if (t == null)
                return;
            uint oz = Dosya.Oznitelik(b.Yol);
            string sha = kar.Al(b.Yol);
            if (sha != Dosya.OzetSha256(v))
                throw new IOException("Sayfa bu sırada değişti, dokunulmadı");
            g.Yaz(true, "HTML", sha, b.Yol, oz, Dosya.OzetSha256(t));
            Dosya.GuvenliYaz(b.Yol, t, oz);
            r.Html++;
        }

        void KayitYaz(string kovan, string anahtar, string deger, object yeni, RegistryValueKind tur)
        {
            string eskiTur = "YOK",
                eski = "";
            using (var a = o.Ac(kovan, anahtar, false))
            {
                object v = a == null ? null : a.GetValue(deger, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                if (v != null)
                {
                    eskiTur = a.GetValueKind(deger).ToString();
                    eski =
                        v is byte[] ? Convert.ToBase64String((byte[])v)
                        : v is string[] ? string.Join("\n", (string[])v)
                        : Convert.ToString(v, CultureInfo.InvariantCulture);
                }
            }
            using (var a = o.Ac(kovan, anahtar, true))
            {
                g.Yaz(true, "KAYIT", kovan, anahtar, deger, eskiTur, eski);
                if (yeni == null)
                    a.DeleteValue(deger, false);
                else
                    a.SetValue(deger, yeni, tur);
            }
        }

        void KayitOnar(Bulgu b)
        {
            KayitYaz(b.Kovan, b.Anahtar, b.Deger, b.DegerSil ? null : b.YeniDeger, b.YeniTur);
            r.Ayar++;
            if (YenidenBaslatan.Contains(b.Deger))
                r.YenidenBaslat = true;
        }

        // Bu ayarlar ancak Windows yeniden başlayınca geçerli olur.
        static readonly string[] YenidenBaslatan = { ImzaListesi.Tablo("hesap-denetimi")[0][1], ImzaListesi.Tablo("guncelleme")[0][1] };

        const string BosHosts =
            "# Copyright (c) 1993-2009 Microsoft Corp.\r\n#\r\n# This is a sample HOSTS file used by Microsoft TCP/IP for Windows.\r\n#\r\n#\t127.0.0.1       localhost\r\n#\t::1             localhost\r\n";

        void HostsOnar(Bulgu b)
        {
            byte[] v = Dosya.Oku(b.Yol, 64 * 1024 * 1024);
            uint oz = Dosya.Oznitelik(b.Yol);
            string sha = kar.Al(b.Yol);
            if (sha != Dosya.OzetSha256(v))
                throw new IOException("Dosya bu sırada değişti ya da çok büyük, dokunulmadı");
            var satir = HostsKod.GetString(v).Split('\n');
            var kalan = satir.Where(x => !Imza.VirusunHostsSatiri(x.Trim('\r'))).ToList();
            int n = satir.Length - kalan.Count;
            if (n == 0)
                return;
            string metin = kalan.All(x =>
            {
                string t = x.Trim();
                return t.Length == 0
                    || t[0] != '#'
                        && t.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Skip(1).All(q => q == "localhost");
            })
                ? BosHosts
                : string.Join("\n", kalan);
            byte[] yeni = HostsKod.GetBytes(metin);
            g.Yaz(true, "HOSTS", sha, b.Yol, oz, Dosya.OzetSha256(yeni));
            Dosya.GuvenliYaz(b.Yol, yeni, oz & ~7u); // salt okunur ve gizli işaretleri de kalkar
            r.HostsSatiri += n;
        }

        /// Gizli, sistem ve salt okunur işaretlerini kaldırır. Değişikliğin tuttuğunu geri okuyarak doğrular.
        bool Goster(string yol)
        {
            uint oz = Dosya.Oznitelik(yol);
            if (oz == Dosya.Yok)
                throw new DosyaHatasi(2, "Artık yerinde değil", yol);
            if ((oz & 7) == 0)
                return false;
            g.Yaz(false, "OZNITELIK", yol, oz);
            Dosya.OzYaz(yol, (oz & ~7u) & 0x31A7);
            if ((Dosya.Oznitelik(yol) & 6) != 0)
                throw new IOException("Gizli işareti kaldırılamadı");
            return true;
        }

        static string BosAd(string ust, string ad, bool klasor)
        {
            string h = Dosya.Birlestir(ust, ad),
                gv = klasor ? ad : Dosya.Govde(ad);
            for (int i = 2; Dosya.Var(h); i++)
                h = Dosya.Birlestir(ust, gv + " (" + i.ToString(CultureInfo.InvariantCulture) + ")" + ad.Substring(gv.Length));
            return h;
        }

        void KimlikSok(string yol)
        {
            string ad = Imza.KimlikEki.Replace(Dosya.AdAl(yol), "");
            if (ad.Trim().Length == 0)
                ad = "Kurtarılan Klasör";
            string h = BosAd(Dosya.Ust(yol), ad, true);
            Goster(yol);
            g.Yaz(true, "TASI", yol, h);
            Dosya.Tasi(yol, h);
            r.Tasinan++;
        }

        /// Adı görünmeyen klasörün içindekileri bir üst klasöre çıkarır. Aynı adda dosya varsa üzerine yazmaz, numara verir.
        void Bosalt(string klasor)
        {
            string ust = Dosya.Ust(klasor);
            Goster(klasor);
            foreach (var x in Dosya.Listele(klasor))
            {
                if (
                    !x.Klasor
                    && (
                        x.Ad.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)
                        || x.Ad.Equals("IndexerVolumeGuid", StringComparison.OrdinalIgnoreCase)
                        || x.Ad.Equals("Thumbs.db", StringComparison.OrdinalIgnoreCase)
                    )
                )
                {
                    KarantinayaAl(
                        new Bulgu
                        {
                            Yol = x.Yol,
                            Kesinlik = Kesinlik.Guclu,
                            Kanit = "Adsız klasörün görünüm dosyası",
                        },
                        false
                    );
                    continue;
                }
                if (
                    x.Ad.StartsWith("S-1-5-", StringComparison.OrdinalIgnoreCase)
                    || x.Ad.Equals("INFO2", StringComparison.OrdinalIgnoreCase)
                )
                    continue;
                bool adsiz = Tarayici.AdsizMi(x.Ad);
                if (x.Klasor && adsiz)
                {
                    Bosalt(x.Yol);
                    if (!Dosya.Var(x.Yol))
                        continue;
                }
                string h = BosAd(ust, adsiz ? "Adsız Klasör" : x.Ad, x.Klasor);
                g.Yaz(true, "TASI", x.Yol, h);
                Dosya.Tasi(x.Yol, h);
                r.Tasinan++;
                // Seçilmemiş gizli program ya da betik belgelerin arasına görünür olarak çıkarılmaz; gizli kalır ve yeniden taramada şüpheli olarak anılır.
                string uz = x.Klasor ? "" : Dosya.Uzanti(x.Ad);
                if (x.Gizli && (uz == ".lnk" || Imza.CalisanUzanti.Contains(uz) || Imza.BetikUzanti.Contains(uz)))
                    r.GizliBirakilan++;
                else
                    Goster(h);
            }
            if (Dosya.Listele(klasor).Count == 0)
            {
                g.Yaz(true, "BOSKLASOR", klasor);
                Dosya.KlasorSil(klasor);
            }
        }

        // ============================================================ aşı
        /// Aşı eklenmese de temizlik başarılıdır; bu yüzden buradaki sorunlar hata sayılmaz.
        public int Asila(IEnumerable<string> bellekler, bool bilgisayar)
        {
            int n = 0;
            if (r == null)
                r = new TemizlikSonucu();
            OturumAc();
            foreach (string f in bellekler)
            {
                if (Surucu.YazmaKilitli(f))
                    continue;
                BirimYaz(Harf(f));
                foreach (string ad in Asi.FlasAdlari)
                    n += Yap(Dosya.Birlestir(f, ad));
            }
            if (bilgisayar)
            {
                string ben = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (o.WindowsKok.Length > 2)
                    BirimYaz(Harf(o.WindowsKok));
                foreach (var p in o.Profiller)
                    if (
                        (o.Yonetici || p.Yol.Equals(ben, StringComparison.OrdinalIgnoreCase))
                        && Dosya.KlasorVar(p.Yol + @"\AppData\Roaming")
                    )
                        n += Yap(p.Yol + @"\AppData\Roaming\" + Asi.FlasAdlari[0]);
            }
            return n;
        }

        int Yap(string yol)
        {
            if (Dosya.Var(yol))
                return 0;
            try
            {
                g.Yaz(true, "ASI", yol);
                Asi.Kur(yol);
                return 1;
            }
            catch (IOException)
            {
                return 0;
            }
        }

        public void Bitir()
        {
            if (g != null)
                g.Dispose();
            g = null;
        }

        // ============================================================ geri alma
        public class Kayitli
        {
            public string Ozet,
                Yol,
                Kanit;
            public uint Oz;
            public bool Kesin;
        }

        public class Oturum
        {
            public string Klasor,
                Bellek;
            public DateTime Tarih;
            public int Karantina,
                KesinVirus,
                Gorunur,
                Tasinan,
                Ayar,
                Silinen;
            public bool GeriAlindi;
            public List<Kayitli> Dosyalar = new List<Kayitli>();
        }

        public static List<Oturum> Oturumlar(string kok)
        {
            var l = new List<Oturum>();
            if (kok == null)
                return l;
            string y = Path.Combine(kok, "Oturumlar");
            if (!Dosya.KlasorVar(y))
                return l;
            foreach (var k in Dosya.Listele(y).Where(x => x.Klasor && !x.Baglanti).OrderByDescending(x => x.Ad, StringComparer.Ordinal))
                try
                {
                    string f = Path.Combine(k.Yol, "gunluk.tsv");
                    DateTime t;
                    if (
                        !File.Exists(f)
                        || k.Ad.Length < 15
                        || !DateTime.TryParseExact(
                            k.Ad.Substring(0, 15),
                            "yyyyMMdd-HHmmss",
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.None,
                            out t
                        )
                    )
                        continue;
                    var q = new Oturum
                    {
                        Klasor = k.Yol,
                        Tarih = t,
                        GeriAlindi = File.Exists(Path.Combine(k.Yol, "geri-alindi.txt")),
                    };
                    int anlamli = 0;
                    var bellek = new List<string>();
                    foreach (var x in Gunluk.Oku(f))
                        switch (x[0])
                        {
                            case "KARANTINA":
                            case "ACILISTA":
                                q.Karantina++;
                                anlamli++;
                                if (x.Length > 5)
                                {
                                    bool kesin = x[4] == "Kesin";
                                    if (kesin)
                                        q.KesinVirus++;
                                    q.Dosyalar.Add(
                                        new Kayitli
                                        {
                                            Ozet = x[1],
                                            Yol = x[2],
                                            Oz = uint.Parse(x[3], CultureInfo.InvariantCulture),
                                            Kesin = kesin,
                                            Kanit = x[5],
                                        }
                                    );
                                }
                                break;
                            case "OZNITELIK":
                                q.Gorunur++;
                                anlamli++;
                                break;
                            case "TASI":
                                q.Tasinan++;
                                anlamli++;
                                break;
                            case "KAYIT":
                            case "HOSTS":
                            case "HTML":
                                q.Ayar++;
                                anlamli++;
                                break;
                            case "ASI":
                                anlamli++;
                                break;
                            case "AVSILINDI":
                                q.Silinen++;
                                anlamli++;
                                break;
                            case "BIRIM":
                                if (x.Length > 3 && x[1] != "C")
                                    bellek.Add((x[3].Length > 0 ? x[3] + " " : "") + "(" + x[1] + ":)");
                                break;
                        }
                    q.Bellek = string.Join(", ", bellek);
                    if (anlamli > 0)
                        l.Add(q);
                }
                catch (Exception) { }
            return l;
        }

        /// Oturumu tersten geri alır. Bellek başka harfte takılıysa onu bulur; takılı değilse o belleğe ait satırlara dokunmaz. Kesin virüsler ancak açıkça istenirse yerine döner.
        public GeriAlmaSonucu GeriAl(string oturum, bool kesinVirusler)
        {
            var c = new GeriAlmaSonucu();
            var k = new Karantina(o.KarantinaAc());
            var s = Gunluk.Oku(Path.Combine(oturum, "gunluk.tsv"));
            var Y = YolCevir(s, c.TakiliDegil);
            s.Reverse();
            int i = 0;
            foreach (var x in s)
            {
                Ilerledi(++i, s.Count, null);
                try
                {
                    string y;
                    switch (x[0])
                    {
                        case "KARANTINA":
                        case "ACILISTA":
                            if ((y = Y(x[2])) == null)
                                break;
                            if (x[4] == "Kesin" && !kesinVirusler)
                            {
                                c.KarantinadaKalan++;
                                break;
                            }
                            if (x[0] == "ACILISTA")
                                AcilisSilmesiniIptalEt(y);
                            if (YerineKoy(k, x[1], y, uint.Parse(x[3], CultureInfo.InvariantCulture)) != null)
                                c.Yapilan++;
                            break;
                        case "HTML":
                        case "HOSTS":
                            if ((y = Y(x[2])) == null)
                                break;
                            if (x[0] == "HTML" && !kesinVirusler)
                            {
                                c.KarantinadaKalan++;
                                break;
                            } // virüslü sayfa geri konmaz
                            if (!Dosya.DosyaVar(y) || Dosya.Sha256(y) == x[4])
                            {
                                Dosya.GuvenliYaz(y, k.Icerik(x[1]), uint.Parse(x[3], CultureInfo.InvariantCulture));
                                c.Yapilan++;
                            }
                            else if (Dosya.Sha256(y) != x[1])
                                c.Notlar.Add(y + " temizlikten sonra değişmiş; sizin değişikliğiniz korundu, eski hâli geri konmadı");
                            break;
                        case "OZNITELIK":
                            if ((y = Y(x[1])) != null && Dosya.Var(y))
                            {
                                Dosya.OzYaz(y, uint.Parse(x[2], CultureInfo.InvariantCulture) & 0x31A7);
                                c.Yapilan++;
                            }
                            break;
                        case "BOSKLASOR":
                            if ((y = Y(x[1])) != null)
                            {
                                Dosya.KlasorAc(y);
                                c.Yapilan++;
                            }
                            break;
                        case "TASI":
                            string z = Y(x[2]);
                            if ((y = Y(x[1])) != null && Dosya.Var(z) && !Dosya.Var(y))
                            {
                                Dosya.Tasi(z, y);
                                c.Yapilan++;
                            }
                            break;
                        case "ASI":
                            if ((y = Y(x[1])) != null)
                            {
                                Asi.Kaldir(y);
                                c.Yapilan++;
                            }
                            break;
                        case "KAYIT":
                            KayitGeri(x);
                            c.Yapilan++;
                            break;
                    }
                }
                catch (Exception e)
                {
                    c.Hatalar.Add(
                        (
                            x.Length > 2 && x[0] != "OZNITELIK" ? x[2]
                            : x.Length > 1 ? x[1]
                            : x[0]
                        )
                            + ": "
                            + e.Message
                    );
                }
            }
            // Yarım kalan geri alma "bitti" sayılmaz; bellek takılınca ya da sorun giderilince yeniden denenebilir. Adımlar tekrarlanınca zarar vermez.
            if (c.Tamam)
                File.WriteAllText(
                    Path.Combine(oturum, "geri-alindi.txt"),
                    DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture),
                    new UTF8Encoding(true)
                );
            Kabuk.Yenile();
            return c;
        }

        /// Karantinadaki tek dosyayı yerine koyar ve konduğu yolu döndürür.
        public string TekGeriKoy(string oturum, Kayitli d)
        {
            var yok = new List<string>();
            var s = Gunluk.Oku(Path.Combine(oturum, "gunluk.tsv"));
            string yol = d.Yol;
            bool sonra = false,
                acilista = false;
            foreach (var x in s)
            {
                if ((x[0] == "KARANTINA" || x[0] == "ACILISTA") && x[2] == d.Yol)
                {
                    sonra = true;
                    acilista = x[0] == "ACILISTA";
                } // içinde durduğu klasör sonradan taşındıysa yeni yerine konur
                else if (sonra && x[0] == "TASI" && yol.StartsWith(x[1] + "\\", StringComparison.OrdinalIgnoreCase))
                    yol = x[2] + yol.Substring(x[1].Length);
            }
            string y = YolCevir(s, yok)(yol);
            if (y == null)
                throw new IOException("Dosyanın alındığı bellek takılı değil: " + string.Join(", ", yok));
            if (acilista)
                AcilisSilmesiniIptalEt(y); // yoksa yerine konan dosya bilgisayar yeniden açılınca silinirdi
            y = YerineKoy(new Karantina(o.KarantinaAc()), d.Ozet, y, d.Oz) ?? y;
            Kabuk.Yenile();
            return y;
        }

        /// Yerinde aynı dosya zaten varsa null; başka bir dosya varsa onun üzerine yazmaz, yanına numarayla koyar.
        static string YerineKoy(Karantina k, string ozet, string y, uint oz)
        {
            if (Dosya.Var(y))
            {
                if (Dosya.DosyaVar(y) && Dosya.Sha256(y) == ozet)
                    return null;
                y = BosAd(Dosya.Ust(y), Dosya.AdAl(y), false);
            }
            Dosya.YeniYaz(y, k.Icerik(ozet), oz);
            return y;
        }

        /// Kayıttaki yolları bugünkü yerlerine çevirir: bellek başka harfte takılıysa onu bulur, takılı değilse o yol için null verir.
        static Func<string, string> YolCevir(List<string[]> s, List<string> takiliDegil)
        {
            var yeniHarf = new Dictionary<char, char>();
            var yokHarf = new HashSet<char>();
            foreach (var x in s.Where(x => x[0] == "BIRIM" && x.Length > 3 && x[1].Length == 1))
            {
                char h = x[1][0];
                if (Surucu.Seri(h + ":\\") == x[2])
                {
                    yeniHarf[h] = h;
                    continue;
                }
                char bulunan = '\0';
                foreach (var d in DriveInfo.GetDrives())
                    if (Surucu.Seri(d.Name) == x[2] && x[2].Length > 0)
                        bulunan = d.Name[0];
                if (bulunan != '\0')
                    yeniHarf[h] = bulunan;
                else
                {
                    yokHarf.Add(h);
                    takiliDegil.Add((x[3].Length > 0 ? x[3] + " " : "") + "(" + h + ":)");
                }
            }
            return yol =>
            {
                char h = Harf(yol),
                    n;
                if (h != '\0' && !yeniHarf.ContainsKey(h) && !yokHarf.Contains(h))
                    return yol;
                return yeniHarf.TryGetValue(h, out n) ? n + yol.Substring(1) : null;
            };
        }

        void KayitGeri(string[] x)
        {
            using (var a = o.Ac(x[1], x[2], true))
            {
                if (x[4] == "YOK")
                {
                    a.DeleteValue(x[3], false);
                    return;
                }
                var t = (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), x[4]);
                object v = x[5];
                if (t == RegistryValueKind.DWord)
                    v = int.Parse(x[5], CultureInfo.InvariantCulture);
                else if (t == RegistryValueKind.QWord)
                    v = long.Parse(x[5], CultureInfo.InvariantCulture);
                else if (t == RegistryValueKind.Binary || t == RegistryValueKind.None)
                    v = Convert.FromBase64String(x[5]);
                else if (t == RegistryValueKind.MultiString)
                    v = x[5].Split('\n');
                a.SetValue(x[3], v, t);
            }
        }

        /// Açılışta silinmek üzere sıraya konmuş dosyayı sıradan çıkarır.
        void AcilisSilmesiniIptalEt(string yol)
        {
            var s = ImzaListesi.Tablo("acilis-sirasi")[0];
            using (var a = o.Ac("HKLM", s[0], true))
            {
                var v = a.GetValue(s[1]) as string[];
                if (v == null)
                    return;
                var yeni = new List<string>();
                for (int i = 0; i < v.Length; i += 2)
                {
                    string hedef = i + 1 < v.Length ? v[i + 1] : "";
                    if (hedef.Length == 0 && v[i].EndsWith("\\" + yol, StringComparison.OrdinalIgnoreCase))
                        continue;
                    yeni.Add(v[i]);
                    yeni.Add(hedef);
                }
                if (yeni.Count == v.Length)
                    return;
                if (yeni.Count == 0)
                    a.DeleteValue(s[1], false);
                else
                    a.SetValue(s[1], yeni.ToArray(), RegistryValueKind.MultiString);
            }
        }
    }

    /// Virüs kendini hep aynı adlarla kopyalar. O adlarda dolu bir klasör varsa kopyalama başarısız olur.
    static class Asi
    {
        public static readonly string[] FlasAdlari = ImzaListesi.Al("asi-ad");
        const string Not = "Musallat Silici aşısı - silmeyin.txt";

        public static bool AsiMi(Giris g)
        {
            return g.Klasor && FlasAdlari.Contains(g.Ad, StringComparer.OrdinalIgnoreCase) && Asili(g.Yol);
        }

        public static bool Asili(string yol)
        {
            return Dosya.DosyaVar(Dosya.Birlestir(yol, Not));
        }

        public static void Kur(string yol)
        {
            Dosya.KlasorAc(yol);
            string n = Dosya.Birlestir(yol, Not);
            Dosya.YeniYaz(
                n,
                new UTF8Encoding(true).GetBytes(
                    "Bu bir virüs değil, boş bir klasördür. "
                        + Imza.VirusAdi
                        + ".exe virüsü kendini bu adla kopyalayamasın diye buradadır.\r\nMusallat Silici tarafından "
                        + DateTime.Now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture)
                        + " tarihinde konuldu. Kaldırmak için programdaki \"Yapılanı Geri Al\" sayfasını kullanın.\r\n"
                ),
                7
            );
            Dosya.OzYaz(yol, 7);
        }

        public static void Kaldir(string yol)
        {
            if (!Asili(yol))
                return;
            string n = Dosya.Birlestir(yol, Not);
            Dosya.OzYaz(n, 0x80);
            Dosya.Sil(n);
            Dosya.OzYaz(yol, 0x10);
            Dosya.KlasorSil(yol);
        }
    }

    static class Kabuk
    {
        [System.Runtime.InteropServices.DllImport("shell32")]
        static extern void SHChangeNotify(int o, int b, IntPtr a, IntPtr c);

        public static void Yenile()
        {
            try
            {
                SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception) { }
        }
    }
}

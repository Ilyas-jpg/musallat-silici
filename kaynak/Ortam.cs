using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace MusallatSilici
{
    /// Bir kullanıcının profil klasörü ve belgelerinin gerçekten durduğu yerler.
    /// OneDrive yedeği açıksa Masaüstü ve Belgeler profil klasörünün dışına taşınmıştır.
    class Profil
    {
        public string Yol,
            Sid;
        public List<string> Belgeler = new List<string>();
    }

    /// Programın baktığı bilgisayar. Denemelerde gerçek kayıt defteri ve hosts yerine sahtesi konur.
    class Ortam
    {
        public string HostsYolu,
            WindowsKok;
        public List<Profil> Profiller = new List<Profil>();
        public List<string> Kullanicilar = new List<string>(); // HKU altındaki SID'ler
        public bool Deneme,
            Yonetici,
            SurecBak = true;
        public HashSet<string> BellekSay = new HashSet<string>(StringComparer.OrdinalIgnoreCase); // denemede flaş yerine geçen klasörler
        public Func<string, int> OkumaEngeli; // denemede antivirüs kilidini taklit eder
        string denemeKayit,
            karantina;

        static string YerelKok
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusallatSilici"); }
        }
        static string OrtakKok
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MusallatSilici"); }
        }

        /// Karantina ve işlem kayıtlarının klasörü. Yalnız tarayan bilgisayarda hiçbir şey bırakmasın diye ilk temizlikte açılır.
        public string KarantinaAc()
        {
            if (karantina == null)
                karantina = Yonetici ? GuvenliKok(true) : YerelKok;
            return karantina;
        }

        /// Daha önce açılmış karantina klasörü; hiç açılmadıysa null.
        public string KarantinaBul()
        {
            if (karantina != null)
                return karantina;
            string y = Yonetici ? GuvenliKok(false) : YerelKok;
            return y != null && Dosya.KlasorVar(y) ? y : null;
        }

        /// Kayıtlar öteki yetkiyle yapılmış bir temizlikte olabilir: yönetici olarak yapılan yöneticide, yapılmayan kullanıcıda saklanır.
        public bool OtekiYetkideKayitVar
        {
            get { return !Deneme && Dosya.KlasorVar(Yonetici ? YerelKok + "\\Oturumlar" : OrtakKok); }
        }

        static bool KullaniciSid(string s)
        {
            return (s.StartsWith("S-1-5-21-", StringComparison.Ordinal) || s.StartsWith("S-1-12-1-", StringComparison.Ordinal))
                && !s.EndsWith("_Classes", StringComparison.Ordinal);
        }

        public static Ortam Gercek()
        {
            var o = new Ortam();
            o.WindowsKok = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            o.HostsYolu = Path.Combine(Environment.SystemDirectory, @"drivers\etc\hosts");
            using (var ben = WindowsIdentity.GetCurrent())
                o.Yonetici = new WindowsPrincipal(ben).IsInRole(WindowsBuiltInRole.Administrator);
            if (o.Yonetici)
                try
                {
                    Ayricalik.Ac("SeBackupPrivilege", "SeRestorePrivilege");
                }
                catch { }
            using (var l = o.Ac("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList", false))
                if (l != null)
                    foreach (string s in l.GetSubKeyNames().Where(KullaniciSid))
                        using (var k = l.OpenSubKey(s))
                        {
                            string p = k == null ? null : k.GetValue("ProfileImagePath") as string;
                            if (!string.IsNullOrEmpty(p))
                                o.ProfilEkle(p, s);
                        }
            o.ProfilEkle(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), null);
            foreach (string s in Registry.Users.GetSubKeyNames())
                if (KullaniciSid(s))
                    o.Kullanicilar.Add(s);
            foreach (var p in o.Profiller)
                o.BelgeleriBul(p);
            return o;
        }

        public static Ortam DenemeOrtami(string kok, string kayit)
        {
            var o = new Ortam
            {
                Deneme = true,
                Yonetici = true,
                SurecBak = false,
                denemeKayit = kayit,
            };
            o.WindowsKok = Path.Combine(kok, "Windows");
            o.HostsYolu = Path.Combine(kok, @"Windows\System32\drivers\etc\hosts");
            o.karantina = Path.Combine(kok, "_karantina");
            o.Kullanicilar.Add("S-1-5-21-DENEME");
            string u = Path.Combine(kok, "Users");
            if (Dosya.KlasorVar(u))
                foreach (var g in Dosya.Listele(u))
                    if (g.Klasor)
                        o.ProfilEkle(g.Yol, o.Profiller.Count == 0 ? "S-1-5-21-DENEME" : null);
            foreach (var p in o.Profiller)
                o.BelgeleriBul(p);
            return o;
        }

        void ProfilEkle(string yol, string sid)
        {
            yol = (yol ?? "").TrimEnd('\\');
            if (yol.Length < 4 || !Dosya.KlasorVar(yol))
                return;
            if (!Profiller.Any(p => p.Yol.Equals(yol, StringComparison.OrdinalIgnoreCase)))
                Profiller.Add(new Profil { Yol = yol, Sid = sid });
        }

        static readonly string[] BelgeAdlari =
        {
            "Desktop",
            "Documents",
            "Downloads",
            "Pictures",
            "Music",
            "Videos",
            "Masaüstü",
            "Belgeler",
            "Belgelerim",
            "Resimler",
            "İndirilenler",
        };

        /// Önce kayıt defterindeki gerçek yerler, sonra olağan adlar, sonra OneDrive içindeki karşılıkları.
        public void BelgeleriBul(Profil p)
        {
            Action<string> ekle = y =>
            {
                if (string.IsNullOrEmpty(y) || y.StartsWith(@"\\", StringComparison.Ordinal))
                    return; // ağ klasörü taranmaz
                y = y.TrimEnd('\\');
                var g = y.Length < 4 ? null : Dosya.Bak(y);
                if (g != null && g.Klasor && !g.Baglanti && !p.Belgeler.Contains(y, StringComparer.OrdinalIgnoreCase))
                    p.Belgeler.Add(y);
            };
            if (p.Sid != null)
                using (var k = Ac("HKU\\" + p.Sid, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders", false))
                    if (k != null)
                        foreach (
                            string ad in new[]
                            {
                                "Desktop",
                                "Personal",
                                "My Pictures",
                                "My Music",
                                "My Video",
                                "{374DE290-123F-4565-9164-39C4925E467B}",
                            }
                        )
                        {
                            string v = k.GetValue(ad, null, RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                            if (v == null)
                                continue;
                            int i = v.IndexOf("%USERPROFILE%", StringComparison.OrdinalIgnoreCase);
                            if (i >= 0)
                                v = v.Substring(0, i) + p.Yol + v.Substring(i + 13);
                            if (v.IndexOf('%') < 0)
                                ekle(v);
                        }
            foreach (string ad in BelgeAdlari)
                ekle(p.Yol + "\\" + ad);
            try
            {
                foreach (var g in Dosya.Listele(p.Yol))
                    if (g.Klasor && g.Ad.StartsWith("OneDrive", StringComparison.OrdinalIgnoreCase))
                        foreach (string ad in BelgeAdlari)
                            ekle(g.Yol + "\\" + ad);
            }
            catch (IOException) { }
        }

        /// Karantina ve günlük yönetici haklarıyla geri yüklenir. Başka bir kullanıcının araya sahte günlük koyamaması için klasöre yalnız yönetici yazabilir.
        static string GuvenliKok(bool olustur)
        {
            string ortak = OrtakKok;
            var yonetici = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var sistem = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
            var izin = new DirectorySecurity();
            izin.SetAccessRuleProtection(true, false);
            izin.SetOwner(yonetici);
            foreach (var s in new[] { yonetici, sistem })
                izin.AddAccessRule(
                    new FileSystemAccessRule(
                        s,
                        FileSystemRights.FullControl,
                        InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
                        PropagationFlags.None,
                        AccessControlType.Allow
                    )
                );
            for (int i = 1; i < 50; i++)
            {
                string y = i == 1 ? ortak : ortak + "-" + i;
                var g = Dosya.Bak(y);
                if (g == null)
                {
                    if (!olustur)
                        return null;
                    Directory.CreateDirectory(y, izin);
                    return y;
                }
                if (!g.Klasor || g.Baglanti)
                    continue;
                IdentityReference sahip;
                try
                {
                    sahip = Directory.GetAccessControl(y, AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier));
                }
                catch
                {
                    continue;
                }
                if (!sahip.Equals(yonetici) && !sahip.Equals(sistem))
                    continue; // başkası önceden açmış, güvenilmez
                if (olustur)
                    Directory.SetAccessControl(y, izin);
                return y;
            }
            if (!olustur)
                return null;
            throw new IOException("Karantina klasörü açılamadı: " + ortak);
        }

        /// kovan: "HKLM" ya da "HKU\SID"
        public RegistryKey Ac(string kovan, string alt, bool yaz)
        {
            try
            {
                if (Deneme)
                {
                    string y = denemeKayit + "\\" + kovan + "\\" + alt;
                    return yaz ? Registry.CurrentUser.CreateSubKey(y) : Registry.CurrentUser.OpenSubKey(y);
                }
                using (
                    var k = RegistryKey.OpenBaseKey(
                        kovan == "HKLM" ? RegistryHive.LocalMachine : RegistryHive.Users,
                        Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default
                    )
                )
                {
                    string y = kovan == "HKLM" ? alt : kovan.Substring(4) + "\\" + alt;
                    return yaz ? k.CreateSubKey(y) : k.OpenSubKey(y);
                }
            }
            catch (UnauthorizedAccessException)
            {
                if (yaz)
                    throw;
                return null;
            }
            catch (System.Security.SecurityException)
            {
                if (yaz)
                    throw new UnauthorizedAccessException("Yönetici izni gerekiyor");
                return null;
            }
            catch (IOException)
            {
                if (yaz)
                    throw;
                return null;
            }
        }

        public IEnumerable<string> Kovanlar
        {
            get
            {
                yield return "HKLM";
                foreach (string s in Kullanicilar)
                    yield return "HKU\\" + s;
            }
        }

        /// Windows'un "Denetimli klasör erişimi" açıksa tanımadığı programların Belgeler ve Masaüstü'ne yazmasını engeller.
        public bool DenetimliKlasor()
        {
            using (
                var k = Ac("HKLM", @"SOFTWARE\Microsoft\Windows Defender\Windows Defender Exploit Guard\Controlled Folder Access", false)
            )
            {
                object v = k == null ? null : k.GetValue("EnableControlledFolderAccess");
                return v != null && v.ToString() == "1";
            }
        }
    }
}

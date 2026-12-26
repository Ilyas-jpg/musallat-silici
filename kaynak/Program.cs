using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MusallatSilici
{
    static class Program
    {
        const string Adi = "Musallat Silici";

        /// Yönetici olarak yeniden açılırken verilir: yeni kopya, eskisi kapanana kadar kısa süre bekler.
        public const string Devral = "--devral",
            KurtarSayfasi = "kurtar";

        [DllImport("kernel32")]
        static extern bool AttachConsole(int p);

        [DllImport("kernel32")]
        static extern uint SetErrorMode(uint m);

        [DllImport("kernel32", SetLastError = true)]
        static extern bool SetDefaultDllDirectories(uint b);

        [DllImport("user32", CharSet = CharSet.Unicode)]
        static extern int MessageBoxW(IntPtr h, string metin, string baslik, uint tur);

        [DllImport("user32")]
        static extern bool SetForegroundWindow(IntPtr h);

        [DllImport("user32")]
        static extern bool ShowWindow(IntPtr h, int n);

        [STAThread]
        static int Main(string[] a)
        {
            SetErrorMode(0x8001); // boş kart yuvasında "Sürücüde disk yok" kutusu çıkmasın
            try
            {
                SetDefaultDllDirectories(0x800);
            }
            catch (EntryPointNotFoundException) { } // indirilenler klasörüne konmuş sahte bir kitaplık yüklenmesin
            if (!CatiYeterli())
            {
                MessageBoxW(
                    IntPtr.Zero,
                    "Bu program için .NET Framework 4.5 ya da üstü gerekiyor.\n\nMicrosoft'un sitesinden ücretsiz \".NET Framework 4.8\" paketini kurup programı yeniden açın.",
                    Adi,
                    0x30
                );
                return 4;
            }
            if (a.Length > 0 && a[0] == Devral)
                return Pencereyle(8000, a.Length > 1 && a[1] == KurtarSayfasi);
            return a.Length > 0 ? Komutla(a) : Pencereyle(0, false);
        }

        /// Windows 8 ve sonrasında hep vardır; güncellenmemiş bir Windows 7'de yalnız 4.0 bulunabilir ve program yarıda çökerdi.
        static bool CatiYeterli()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full"))
                {
                    object v = k == null ? null : k.GetValue("Release");
                    return v is int && (int)v >= 378389;
                }
            }
            catch (Exception)
            {
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Komutla(string[] a)
        {
            AttachConsole(-1);
            try
            {
                using (var w = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true })
                    return Komut.Calistir(a, w);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e.Message);
                return 3;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Pencereyle(int bekle, bool kurtar)
        {
            Mutex tek = null;
            bool ilk = false;
            try
            {
                // İki kopya aynı anda aynı belleği temizlemeye kalkmasın.
                tek = new Mutex(false, @"Local\MusallatSilici");
                try
                {
                    ilk = tek.WaitOne(bekle);
                }
                catch (AbandonedMutexException)
                {
                    ilk = true;
                }
            }
            catch (UnauthorizedAccessException) { } // ilk kopya yönetici olarak açık
            if (!ilk)
            {
                OncekiniGoster();
                return 0;
            }

            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                HataKaydi(e.ExceptionObject as Exception);
            };
            try
            {
                var u = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                u.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
                {
                    string y = HataKaydi(e.Exception);
                    e.Handled = true;
                    MessageBox.Show(
                        "Beklenmeyen bir hata oldu:\n\n" + e.Exception.Message + (y == null ? "" : "\n\nAyrıntı şu dosyaya yazıldı:\n" + y),
                        Adi,
                        MessageBoxButton.OK,
                        MessageBoxImage.Error
                    );
                };
                var p = new Pencere(Ortam.Gercek());
                if (kurtar)
                    p.KurtarmayaGec();
                u.Run(p.W);
                return 0;
            }
            catch (Exception e)
            {
                string y = HataKaydi(e);
                while (e.InnerException != null)
                    e = e.InnerException;
                MessageBoxW(
                    IntPtr.Zero,
                    "Program açılamadı:\n\n" + e.Message + (y == null ? "" : "\n\nAyrıntı şu dosyaya yazıldı:\n" + y),
                    Adi,
                    0x10
                );
                return 3;
            }
            finally
            {
                try
                {
                    tek.ReleaseMutex();
                }
                catch (Exception) { }
            }
        }

        static void OncekiniGoster()
        {
            try
            {
                // Dosyanın adı "MusallatSilici (1).exe" olabilir; bu yüzden ada değil pencere başlığına bakılır. Aynı adlı klasörü gösteren Gezgin penceresi sayılmaz.
                foreach (var p in Process.GetProcesses())
                    using (p)
                        if (p.MainWindowTitle == Adi && !p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                        {
                            ShowWindow(p.MainWindowHandle, 9);
                            SetForegroundWindow(p.MainWindowHandle);
                        }
            }
            catch (Exception) { }
        }

        /// Beklenmeyen hatayı geçici klasördeki dosyaya ekler; hiçbir yere gönderilmez. Dosyanın yolunu döndürür.
        public static string HataKaydi(Exception e)
        {
            try
            {
                string y = Path.Combine(Path.GetTempPath(), "Musallat Silici hata kaydı.txt");
                File.AppendAllText(
                    y,
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                        + "  sürüm "
                        + Assembly.GetExecutingAssembly().GetName().Version
                        + "  "
                        + Environment.OSVersion
                        + "  .NET "
                        + Environment.Version
                        + "  "
                        + (Environment.Is64BitProcess ? "64" : "32")
                        + " bit  "
                        + CultureInfo.CurrentCulture.Name
                        + "\r\n"
                        + e
                        + "\r\n\r\n",
                    new UTF8Encoding(true)
                );
                return y;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}

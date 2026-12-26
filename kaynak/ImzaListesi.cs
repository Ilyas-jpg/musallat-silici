using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;

namespace MusallatSilici
{
    /// imza.txt dosyasındaki adlar, adresler ve kayıt yolları. Program bunları içinde sıkıştırılmış taşır; nedeni dosyanın başında yazıyor.
    static class ImzaListesi
    {
        static readonly Dictionary<string, List<string>> bolumler = Oku();

        static Dictionary<string, List<string>> Oku()
        {
            var d = new Dictionary<string, List<string>>();
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("imza"))
            using (var o = new StreamReader(new DeflateStream(s, CompressionMode.Decompress), Encoding.UTF8))
            {
                List<string> bolum = null;
                for (string x; (x = o.ReadLine()) != null; )
                {
                    if (x.Length == 0 || x[0] == '#')
                        continue;
                    if (x[0] == '[')
                        d.Add(x.Trim('[', ']'), bolum = new List<string>());
                    else
                        bolum.Add(x);
                }
            }
            return d;
        }

        // Bölüm yoksa program hata verip durur: eksik listeyle tarayıp "virüs yok" demek daha kötü olurdu.
        public static string[] Al(string bolum)
        {
            return bolumler[bolum].ToArray();
        }

        public static string Tek(string bolum)
        {
            return bolumler[bolum].Single();
        }

        public static HashSet<string> Kume(string bolum)
        {
            return new HashSet<string>(bolumler[bolum], StringComparer.OrdinalIgnoreCase);
        }

        public static string[][] Tablo(string bolum)
        {
            return bolumler[bolum].Select(x => x.Split('|')).ToArray();
        }
    }
}

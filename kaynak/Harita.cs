using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace MusallatSilici
{
    /// Disk haritası: her kare bakılan bir dosya öbeğidir. Harita dolunca kareler ikişer ikişer birleşir;
    /// böylece toplam sayı baştan bilinmeden de ilerleme görünür.
    class Harita : FrameworkElement
    {
        public const byte Bos = 0,
            Temiz = 1,
            Gizli = 2,
            Virus = 3,
            Onarildi = 4;
        const double Kare = 15,
            Ara = 4;
        static readonly Brush[] Renkler = { Firca("#EFF2FF"), Firca("#8FA2FF"), Firca("#FFB000"), Firca("#D60F2B"), Firca("#0BA95F") };

        readonly object kilit = new object();
        byte[] h = new byte[0];
        int sutun = 1,
            dolu;
        double pay,
            birim = 1;

        static Brush Firca(string renk)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(renk));
            b.Freeze();
            return b;
        }

        protected override Size MeasureOverride(Size s)
        {
            return new Size(double.IsInfinity(s.Width) ? 600 : s.Width, double.IsInfinity(s.Height) ? 260 : s.Height);
        }

        protected override Size ArrangeOverride(Size s)
        {
            int su = Math.Max(2, (int)((s.Width + Ara) / (Kare + Ara))),
                sa = Math.Max(2, (int)((s.Height + Ara) / (Kare + Ara)));
            lock (kilit)
                if (su * sa != h.Length)
                {
                    var y = new byte[su * sa];
                    while (dolu > y.Length)
                        Birlestir();
                    Array.Copy(h, y, Math.Min(h.Length, y.Length));
                    h = y;
                    sutun = su;
                }
            return s;
        }

        void Birlestir()
        {
            for (int i = 0; i < dolu; i += 2)
                h[i / 2] = Math.Max(h[i], i + 1 < dolu ? h[i + 1] : (byte)0);
            int n = (dolu + 1) / 2;
            Array.Clear(h, n, h.Length - n);
            dolu = n;
            birim *= 2;
        }

        public void Sifirla()
        {
            lock (kilit)
            {
                Array.Clear(h, 0, h.Length);
                dolu = 0;
                pay = 0;
                birim = 1;
            }
            InvalidateVisual();
        }

        public void Ekle(int adet, byte tur)
        {
            lock (kilit)
            {
                if (h.Length < 4)
                    return;
                pay += Math.Max(adet, 0.2) / birim;
                while (pay >= 1)
                {
                    pay -= 1;
                    if (dolu >= h.Length)
                    {
                        Birlestir();
                        pay /= 2;
                    }
                    h[dolu++] = Temiz;
                }
                if (dolu == 0)
                {
                    dolu = 1;
                    h[0] = Temiz;
                }
                if (tur > Temiz)
                    h[dolu - 1] = Math.Max(h[dolu - 1], tur);
            }
        }

        /// Kurtarmada okunan yer kadar kare dolar.
        public void Doldur(double oran)
        {
            lock (kilit)
            {
                int n = (int)(h.Length * Math.Max(0, Math.Min(1, oran)));
                for (int i = dolu; i < n; i++)
                    h[i] = Temiz;
                dolu = Math.Max(dolu, n);
            }
        }

        /// Temizlikte kırmızı ve sarı kareler sırayla yeşile döner.
        public void Iyilestir(double oran)
        {
            lock (kilit)
            {
                int toplam = 0;
                for (int i = 0; i < dolu; i++)
                    if (h[i] >= Gizli)
                        toplam++;
                int hedef = (int)Math.Ceiling(toplam * Math.Min(1, oran));
                for (int i = 0; i < dolu && hedef > 0; i++)
                    if (h[i] >= Gizli)
                    {
                        h[i] = Onarildi;
                        hedef--;
                    }
            }
        }

        protected override void OnRender(DrawingContext d)
        {
            lock (kilit)
                for (int i = 0; i < h.Length; i++)
                    d.DrawRoundedRectangle(
                        Renkler[h[i]],
                        null,
                        new Rect(i % sutun * (Kare + Ara), i / sutun * (Kare + Ara), Kare, Kare),
                        3,
                        3
                    );
        }
    }

    /// Bulgu listesinin bir satırı: ya bir grup başlığı ya da o gruptaki tek öge.
    class Satir : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;
        public bool Grup { get; set; }
        public string Ad { get; set; }
        public string Alt { get; set; }
        public bool Secilebilir { get; set; }
        public Bulgu B;
        public Satir Ust;
        public List<Satir> Cocuk = new List<Satir>();
        public Action Degisti;
        bool acik;
        bool? secili;

        public void Bildir(string ad)
        {
            var p = PropertyChanged;
            if (p != null)
                p(this, new PropertyChangedEventArgs(ad));
        }

        /// On binlerce satırlık listede her satır kurulurken sayım yapılmasın diye ilk değer sessizce verilir.
        public static Satir Tekil(Bulgu b, Satir ust, Action degisti)
        {
            return new Satir
            {
                Ad = b.Yol,
                Alt = b.Kanit,
                B = b,
                Ust = ust,
                Secilebilir = ust.Secilebilir,
                Degisti = degisti,
                secili = b.Secili,
            };
        }

        public bool? Secili
        {
            get
            {
                if (!Grup)
                    return secili;
                int n = Cocuk.Count(c => c.secili == true);
                return n == 0 ? false
                    : n == Cocuk.Count ? true
                    : (bool?)null;
            }
            set
            {
                if (Grup)
                {
                    bool v = value ?? false;
                    foreach (var c in Cocuk)
                    {
                        c.secili = v;
                        c.B.Secili = v;
                        c.Bildir("Secili");
                    }
                }
                else
                {
                    secili = value;
                    if (B != null)
                        B.Secili = value == true;
                    if (Ust != null)
                        Ust.Bildir("Secili");
                }
                Bildir("Secili");
                if (Degisti != null)
                    Degisti();
            }
        }

        public bool Acik
        {
            get { return acik; }
            set
            {
                acik = value;
                Bildir("AcYazi");
                Bildir("AcAdi");
            }
        }
        public string AcYazi
        {
            get { return acik ? "Gizle" : "Göster"; }
        }

        /// Ekran okuyucu için: hangi grubun açılıp kapandığı da söylenir.
        public string AcAdi
        {
            get { return Ad + ", " + AcYazi; }
        }
        public Visibility KutuGorunur
        {
            get { return Secilebilir ? Visibility.Visible : Visibility.Collapsed; }
        }
        public Visibility AcGorunur
        {
            get { return Grup ? Visibility.Visible : Visibility.Collapsed; }
        }
        public Visibility AltGorunur
        {
            get { return string.IsNullOrEmpty(Alt) ? Visibility.Collapsed : Visibility.Visible; }
        }
        public Thickness Girinti
        {
            get { return new Thickness(Grup ? 0 : 22, 1, 0, 0); }
        }
    }
}

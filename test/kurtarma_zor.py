"""Kurtarma motorunun ikinci takımı: çakışan, çok parçalı, Geri Dönüşüm Kutusu'ndan geçmiş, yarım yazılmış ve yeniden biçimlenmiş dosyalar.
Kullanım: python kurtarma_zor.py <çalışma klasörü> <musallat-komut.exe> [ad parçası]"""

import sys, os, struct, random, hashlib, io, subprocess, csv, shutil, time, ctypes

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import imaj
from datetime import datetime

K = os.path.abspath(sys.argv[1])
E = os.path.abspath(sys.argv[2])
SEC = sys.argv[3] if len(sys.argv) > 3 else ""
w = "\\\\?\\"
R = random.Random(4)
C = 4096
T = datetime(2026, 11, 20, 14, 30)
kotu = []
shutil.rmtree(w + K, ignore_errors=True)
os.makedirs(K)
k32 = ctypes.WinDLL("kernel32")
k32.CreateFileW.restype = ctypes.c_void_p
H = ctypes.c_void_p


class N:
    """Küçük NTFS birimi."""

    def __init__(s, n=9000):
        s.D = bytearray(n * C)
        s.n = n
        s.bit = bytearray(n // 8 + 8)
        s.k = {}
        s.dolu(0, 2)
        s.dolu(100, 64)
        s.c = 300

    def dolu(s, c, n):
        for i in range(c, c + n):
            s.bit[i >> 3] |= 1 << (i & 7)

    def oz(s, t, ic):
        vo = 24
        l = (vo + len(ic) + 7) & ~7
        return struct.pack("<IIBBHHHIHBB", t, l, 0, 0, 24, 0, 0, len(ic), vo, 0, 0) + ic + b"\0" * (l - vo - len(ic))

    def uz(s, t, kos, boy, bayrak=0, vcn=0, init=None):
        r = b""
        on = 0
        for c, n in kos:
            r += bytes([0x32]) + n.to_bytes(2, "little") + (c - on).to_bytes(3, "little", signed=True)
            on = c
        r += b"\0"
        top = sum(n for _, n in kos)
        l = (64 + len(r) + 7) & ~7
        return (
            struct.pack(
                "<IIBBHHHQQHHIQQQ",
                t,
                l,
                1,
                0,
                64,
                bayrak,
                0,
                vcn,
                vcn + top - 1,
                64,
                4 if bayrak & 1 else 0,
                0,
                top * C,
                boy,
                boy if init is None else init,
            )
            + r
            + b"\0" * (l - 64 - len(r))
        )

    def ad(s, ust, us, ad, boy, kl=0):
        t = imaj.ft(T)
        return s.oz(
            0x30,
            struct.pack("<QQQQQQQII", ust | us << 48, t, t, t, t, (boy + C - 1) // C * C, boy, 0x10000000 if kl else 0x20, 0)
            + bytes([len(ad), 1])
            + ad.encode("utf-16le"),
        )

    def kay(s, no, seq, bayrak, oz, taban=0):
        g = b"".join(oz) + struct.pack("<I", 0xFFFFFFFF) + b"\0" * 4
        b = bytearray(1024)
        b[0:4] = b"FILE"
        struct.pack_into("<HHQHHHHIIQHHI", b, 4, 48, 3, 0, seq, 1, 56, bayrak, 56 + len(g), 1024, taban, 9, 0, no)
        assert 56 + len(g) < 1000
        b[56 : 56 + len(g)] = g
        u = b"\x07\0"
        b[48:50] = u
        b[50:52] = b[510:512]
        b[52:54] = b[1022:1024]
        b[510:512] = u
        b[1022:1024] = u
        s.k[no] = bytes(b)

    std = property(lambda s: s.oz(0x10, struct.pack("<QQQQ", *[imaj.ft(T)] * 4) + b"\0" * 16))

    def koy(s, v):
        n = (len(v) + C - 1) // C
        c = s.c
        s.D[c * C : c * C + len(v)] = v
        s.c += n + 3
        return c, n

    def dosya(s, no, ust, us, ad, v, duran=0, **kw):
        c, m = s.koy(v)
        duran and s.dolu(c, m)
        s.kay(no, 2, duran, [s.std, s.ad(ust, us, ad, len(v)), s.uz(0x80, [(c, m)], len(v), **kw)])
        return c, m

    def bitir(s, yol):
        s.kay(0, 1, 1, [s.std, s.ad(5, 5, "$MFT", 64 * C), s.uz(0x80, [(100, 64)], 64 * C)])
        s.kay(5, 5, 3, [s.std, s.ad(5, 5, ".", 0, 1)])
        s.dolu(20, 1)
        s.kay(6, 6, 1, [s.std, s.ad(5, 5, "$Bitmap", s.n // 8), s.uz(0x80, [(20, 1)], s.n // 8)])
        s.D[20 * C : 20 * C + s.n // 8] = s.bit[: s.n // 8]
        for no, b in s.k.items():
            s.D[100 * C + no * 1024 : 100 * C + no * 1024 + 1024] = b
        bs = bytearray(512)
        bs[0:3] = b"\xeb\x52\x90"
        bs[3:11] = b"NTFS    "
        struct.pack_into("<HB", bs, 11, 512, 8)
        bs[21] = 0xF8
        struct.pack_into("<QQQ", bs, 40, s.n * C // 512 - 1, 100, 170)
        bs[64] = 0xF6
        bs[68] = 1
        bs[510:512] = b"\x55\xaa"
        s.D[0:512] = bs
        assert s.c < s.n - 10
        open(yol, "wb").write(s.D)


class X:
    """Küçük exFAT birimi."""

    def __init__(s, C=4096, N=4000, veri=None):
        s.C = C
        s.N = N
        s.fatO = 64
        s.veri = veri or max(256, (64 * 512 + (N + 2) * 4 + C) // 512 // (C // 512 or 1) * (C // 512 or 1) + C // 512)
        s.D = bytearray(s.veri * 512 + N * C)
        s.fat = [0] * (N + 2)
        s.fat[0] = 0xFFFFFFF8
        s.fat[1] = 0xFFFFFFFF
        s.bit = bytearray((N + 7) // 8)
        s.kok = b""
        s.bk = (len(s.bit) + C - 1) // C
        for c in range(2, 2 + s.bk + 1):
            s.dolu(c)
            s.fat[c] = c + 1 if c < 1 + s.bk else 0xFFFFFFFF
        s.k = 2 + s.bk
        s.fat[s.k] = 0xFFFFFFFF
        s.c = s.k + 8

    def yer(s, c):
        return s.veri * 512 + (c - 2) * s.C

    def dolu(s, c):
        s.bit[(c - 2) >> 3] |= 1 << ((c - 2) & 7)

    def gir(s, ad, oz, ilk, boy, nc, sil, vdl=None):
        a = ad.encode("utf-16le")
        ns = (len(ad) + 14) // 15
        t = (T.year - 1980) << 25 | T.month << 21 | T.day << 16 | T.hour << 11 | T.minute << 5
        e = bytearray(32)
        e[0] = 0x85
        e[1] = 1 + ns
        struct.pack_into("<H", e, 4, oz)
        struct.pack_into("<III", e, 8, t, t, t)
        q = bytearray(32)
        q[0] = 0xC0
        q[1] = 1 | (2 if nc else 0)
        q[3] = len(ad)
        struct.pack_into("<Q", q, 8, boy if vdl is None else vdl)
        struct.pack_into("<IQ", q, 20, ilk, boy)
        r = [e, q]
        for i in range(ns):
            x = bytearray(32)
            x[0] = 0xC1
            p = a[i * 30 : i * 30 + 30]
            x[2 : 2 + len(p)] = p
            r.append(x)
        if sil:
            for x in r:
                x[0] &= 0x7F
        return b"".join(r)

    def yaz(s, v, kl=None):
        n = (len(v) + s.C - 1) // s.C
        kl = kl or list(range(s.c, s.c + n))
        for j, q in enumerate(kl):
            p = v[j * s.C : j * s.C + s.C]
            s.D[s.yer(q) : s.yer(q) + len(p)] = p
        s.c = max(s.c, max(kl) + 2)
        return kl

    def zincir(s, kl):
        for i, q in enumerate(kl):
            s.fat[q] = kl[i + 1] if i + 1 < len(kl) else 0xFFFFFFFF

    def bitir(s, yol):
        s.D[s.yer(2) : s.yer(2) + len(s.bit)] = s.bit
        b = bytearray(32)
        b[0] = 0x81
        struct.pack_into("<IQ", b, 20, 2, len(s.bit))
        k = bytes(b) + s.kok
        assert len(k) <= s.C
        s.D[s.yer(s.k) : s.yer(s.k) + len(k)] = k
        s.D[s.fatO * 512 : s.fatO * 512 + len(s.fat) * 4] = struct.pack("<%dI" % len(s.fat), *s.fat)
        b = bytearray(512)
        b[0:3] = b"\xeb\x76\x90"
        b[3:11] = b"EXFAT   "
        struct.pack_into("<QIIIII", b, 72, len(s.D) // 512, s.fatO, s.veri - s.fatO, s.veri, s.N, s.k)
        b[108] = 9
        b[109] = (s.C // 512).bit_length() - 1
        b[110] = 1
        b[510:512] = b"\x55\xaa"
        s.D[0:512] = b
        open(yol, "wb").write(s.D)


class S:
    """Bir kurtarmanın sonucu: listedeki satırlar ve dosyaların içeriği."""

    def __init__(s, img, ad, *a, sure=60, klasor=None):
        s.h = klasor or K + "\\cikan-" + ad
        t = time.time()
        r = subprocess.run([E, "kurtar", img, s.h, *a], capture_output=True, stdin=subprocess.DEVNULL, timeout=sure)
        s.t = time.time() - t
        s.kod = r.returncode
        s.c = r.stdout.decode("utf-8", "replace") + r.stderr.decode("utf-8", "replace")
        s.L = []
        for f in sorted(os.listdir(s.h)) if os.path.isdir(s.h) else []:
            if f.startswith("Kurtarma Listesi"):
                s.L += list(csv.DictReader(open(s.h + "\\" + f, encoding="utf-8-sig"), delimiter=";"))

    def ic(s, x):
        y = w + s.h + "\\" + x["Dosya"]
        return open(y, "rb").read() if os.path.isfile(y) else None

    def bul(s, ad):
        return next((x for x in s.L if x["Dosya"].split("\\")[-1] == ad), None)

    def durum(s, ad):
        x = s.bul(ad)
        return x and x["Durum"]

    def ayni(s, ad, v):
        x = s.bul(ad)
        return bool(x) and s.ic(x) == v

    def yalan(s, asil):
        return [x["Dosya"] for x in s.L if x["Durum"] == "Sağlam" and s.ic(x) is not None and s.ic(x) not in asil]


def bek(ad, ne, k, s=None):
    print("%-7s %s: %s" % ("gecti" if k else "KALDI", ad, ne))
    if not k:
        kotu.append(ad)
        s and print(
            "         "
            + s.c.strip()[:900].replace("\n", "\n         ")
            + "\n         "
            + "\n         ".join("%s | %s | %s" % (x["Durum"], x["Dosya"], x["Not"]) for x in s.L[:25])
        )


B = imaj.belgeler()
dx = B["Tez Taslağı 0.docx"]
dx2 = B["Tez Taslağı 2.docx"]
j0 = B["Düğün Fotoğrafı 0.jpg"]


def pdf_yap():
    from reportlab.pdfgen import canvas

    b = io.BytesIO()
    c = canvas.Canvas(b, pageCompression=0)
    [(c.drawString(50, 700 - i % 40 * 10, "Sayfa %d %s" % (i, R.random())), i % 40 == 39 and c.showPage()) for i in range(4000)]
    c.save()
    return b.getvalue()


def kucuk_jpg():
    from PIL import Image

    g = Image.effect_noise((300, 200), 40).convert("RGB")
    b = io.BytesIO()
    g.save(b, "JPEG")
    return b.getvalue()


def cakisma_ntfs():
    bpdf = pdf_yap()
    kj = kucuk_jpg()
    n = N()
    A = {}
    tx = "Günlük notlar. ".encode() * 2000
    c, m = n.dosya(40, 5, 5, "Tez.pdf", bpdf)
    q = c + m // 2
    n.D[q * C : q * C + 8 * C] = bytes(R.getrandbits(8) for _ in range(8 * C))
    n.dolu(q, 8)
    n.kay(41, 2, 1, [n.std, n.ad(5, 5, "Duran.bin", 8 * C), n.uz(0x80, [(q, 8)], 8 * C)])
    c, m = n.dosya(42, 5, 5, "Eski Rapor.pdf", bpdf + b"\n")
    q = c + m // 2
    k = (len(dx) + C - 1) // C
    n.D[q * C : q * C + len(dx)] = dx
    n.kay(43, 2, 0, [n.std, n.ad(5, 5, "Yeni Belge.docx", len(dx)), n.uz(0x80, [(q, k)], len(dx))])
    c, m = n.dosya(44, 5, 5, "Düğün.jpg", j0)
    n.D[c * C : c * C + len(kj)] = kj
    n.kay(45, 2, 0, [n.std, n.ad(5, 5, "Simge.jpg", len(kj)), n.uz(0x80, [(c, (len(kj) + C - 1) // C)], len(kj))])
    c, m = n.koy(b"\xff" * len(tx))
    n.kay(46, 2, 0, [n.std, n.ad(5, 5, "Günlük.txt", len(tx)), n.uz(0x80, [(c, m)], len(tx))])
    v = dx2
    m = (len(v) + C - 1) // C
    c1 = n.c
    a = m // 2
    n.D[c1 * C : c1 * C + a * C] = v[: a * C]
    n.D[(c1 + a + 7) * C : (c1 + a + 7) * C + len(v) - a * C] = v[a * C :]
    n.c += m + 12
    gir = lambda t, no, seq: struct.pack("<IHBBQQH", t, 32, 0, 26, 0, no | seq << 48, 0).ljust(32, b"\0")
    for no, ad, bay in ((47, "Çok Parçalı.docx", 1), (49, "Çok Parçalı Silinmiş.docx", 0)):
        n.kay(no, 2, bay, [n.std, n.oz(0x20, gir(0x10, no, 2) + gir(0x30, no, 2) + gir(0x80, no + 1, 2)), n.ad(5, 5, ad, len(v))])
        n.kay(no + 1, 2, bay, [n.uz(0x80, [(c1, a), (c1 + a + 7, m - a)], len(v))], taban=no | 2 << 48)
    n.dosya(51, 5, 5, "Sıkışık.txt", tx, bayrak=1)
    v7 = b"yeni kayit satiri\r\n" * 200
    ham = v7 + ("eski dosyadan kalan satir\r\n" * 4000).encode()[: 60000 - len(v7)]
    n.dosya(52, 5, 5, "Kayıt.txt", ham, 1, init=len(v7))
    n.dosya(64, 5, 5, "Posta.pst", tx, 1)
    n.dosya(65, 5, 5, "ödev.js", tx + b"x")
    u16 = "\ufeffİki baytlı yazı, ğüşiöç.\r\n".encode("utf-16le") * 300
    n.dosya(53, 5, 5, "İki Baytlı.txt", u16)
    tara = bpdf.replace(b"xref\n0 ", b"xref\n1 ", 1)
    assert tara != bpdf
    n.dosya(54, 5, 5, "Taranmış.pdf", tara)
    n.bitir(K + "\\t1.img")
    s = S(K + "\\t1.img", "flas", "--hepsi")
    asil = {tara, bpdf, bpdf + b"\n", dx, j0, kj, dx2, tx, tx + b"x", u16, v7 + b"\0" * (60000 - len(v7))}
    bek("çakışma", '"sağlam" denip içeriği yanlış olan dosya yok: %r' % s.yalan(asil), not s.yalan(asil), s)
    bek(
        "çakışma",
        "ortası ezilen PDF yarım sayılmalı",
        s.durum("Tez.pdf") == "Yarım olabilir" and s.durum("Eski Rapor.pdf") == "Yarım olabilir",
        s,
    )
    bek("çakışma", "ezen belge sağlam gelmeli", s.durum("Yeni Belge.docx") == "Sağlam" and s.ayni("Yeni Belge.docx", dx), s)
    bek(
        "çakışma",
        "başına başka fotoğraf yazılan yarım, yazılan sağlam",
        s.durum("Düğün.jpg") == "Yarım olabilir" and s.durum("Simge.jpg") == "Sağlam",
        s,
    )
    bek(
        "metin",
        "FF dolu dosya sağlam sayılmamalı, iki baytlı yazı sayılmalı",
        s.durum("Günlük.txt") != "Sağlam" and s.durum("İki Baytlı.txt") == "Sağlam",
        s,
    )
    bek(
        "çok parçalı",
        "yeri ek kayıtta duran dosya gelmeli (duran ve silinmiş)",
        s.ayni("Çok Parçalı.docx", dx2) and s.ayni("Çok Parçalı Silinmiş.docx", dx2),
        s,
    )
    bek("yarım yazılmış", "yazılmamış son bölüm sıfır olmalı", s.ayni("Kayıt.txt", v7 + b"\0" * (60000 - len(v7))), s)
    bek("söylenmeyen kalmamalı", "sıkıştırılmış ve betik sayılmalı", "sıkıştırılmış" in s.c and "betik" in s.c, s)
    bek("tarayıcı PDF'i", "dizini 1'den başlatan tarayıcının dosyası sağlam sayılmalı", s.durum("Taranmış.pdf") == "Sağlam", s)
    s = S(K + "\\t1.img", "disk", "--belgeler", "--hepsi")
    bek("bilgisayar diski", "posta kutusu alınmalı", s.ayni("Posta.pst", tx), s)


def geri_donusum():
    n = N()
    r1 = "Çöpe atılan not. ".encode() * 900
    r2 = B["Bütçe Çizelgesi.xlsx"]
    bilgi2 = lambda y, b: struct.pack("<qqqi", 2, b, imaj.ft(T), len(y) + 1) + (y + "\0").encode("utf-16le")
    bilgi1 = lambda y, b: struct.pack("<qqq", 1, b, imaj.ft(T)) + y.encode("utf-16le").ljust(520, b"\0")
    n.kay(60, 2, 3, [n.std, n.ad(5, 5, "$Recycle.Bin", 0, 1)])
    n.kay(61, 2, 3, [n.std, n.ad(60, 2, "S-1-5-21-1000", 0, 1)])
    n.dosya(62, 61, 2, "$RAB12CD.txt", r1)
    n.kay(
        63,
        2,
        0,
        [n.std, n.ad(61, 2, "$IAB12CD.txt", 100), n.oz(0x80, bilgi2("C:\\Users\\ali\\Desktop\\Market Listesi.txt", len(r1)))],
    )
    n.dosya(64, 61, 2, "$REF34GH.xlsx", r2)
    n.kay(65, 2, 0, [n.std, n.ad(61, 2, "$IEF34GH.xlsx", 544), n.oz(0x80, bilgi1("C:\\Users\\ali\\Documents\\Bütçe.xlsx", len(r2)))])
    n.kay(66, 3, 2, [n.std, n.ad(61, 2, "$RKLMNOP", 0, 1)])
    n.kay(67, 2, 0, [n.std, n.ad(61, 2, "$IKLMNOP", 100), n.oz(0x80, bilgi2("C:\\Users\\ali\\Documents\\Proje", 0))])
    n.dosya(68, 66, 2, "Rapor.docx", dx)
    n.dosya(69, 61, 2, "$RZZZZZZ.pdf", B["Sözleşme.pdf"])
    n.bitir(K + "\\g1.img")
    s = S(K + "\\g1.img", "kutu", "--belgeler")
    y = {x["Dosya"] for x in s.L if x["Durum"] == "Sağlam"}
    bek(
        "geri dönüşüm",
        "adı ve klasörü geri gelmeli",
        {
            "Silinmiş Dosyalar\\Users\\ali\\Desktop\\Market Listesi.txt",
            "Silinmiş Dosyalar\\Users\\ali\\Documents\\Bütçe.xlsx",
            "Silinmiş Dosyalar\\Users\\ali\\Documents\\Proje\\Rapor.docx",
        }
        <= y,
        s,
    )
    bek("geri dönüşüm", "kaydı kalmayan da alınmalı", s.ayni("$RZZZZZZ.pdf", B["Sözleşme.pdf"]), s)


def exfat_klasor():
    x = X()
    A = {}
    ic = b""
    adlar = []
    kl = [x.c, x.c + 40]
    x.c += 60
    i = 0
    while len(ic) < 2 * x.C - 200:
        v = ("ders notu %d " % i).encode() * 30
        k = x.yaz(v)
        ad = "Ders Notu %03d.txt" % i
        A[ad] = v
        adlar.append(ad)
        ic += x.gir(ad, 0x20, k[0], len(v), True, True)
        i += 1
    x.yaz(ic, kl)
    x.zincir(kl)
    x.kok += x.gir("Dersler", 0x10, kl[0], 2 * x.C, False, True)
    v = b"yeni kayit\r\n" * 100
    ham = v + (b"ESKI DOSYANIN IZI\r\n" * 4000)[: 60000 - len(v)]
    k = x.yaz(ham)
    [x.dolu(q) for q in k]
    x.kok += x.gir("Kayıt.txt", 0x20, k[0], 60000, True, False, vdl=len(v))
    k = x.yaz(b"\xff" * 30000)
    x.kok += x.gir("Günlük.txt", 0x20, k[0], 30000, True, True)
    x.bitir(K + "\\x1.img")
    s = S(K + "\\x1.img", "x1", "--hepsi")
    bek("exFAT", "iki kopuk kümedeki silinmiş klasörün %d dosyası da gelmeli" % len(adlar), all(s.ayni(a, A[a]) for a in adlar), s)
    bek(
        "exFAT",
        "yazılmamış bölüm sıfır, FF dolu dosya sağlam değil",
        s.ayni("Kayıt.txt", v + b"\0" * (60000 - len(v))) and s.durum("Günlük.txt") != "Sağlam",
        s,
    )


def buyuk_zincir():
    mb = 50
    x = X(C=512, N=mb * 2048 + 3000)
    v = os.urandom(1 << 20) * mb
    n = len(v) // 512
    bas = x.c
    kl = list(range(bas, bas + n // 2)) + list(range(bas + n // 2 + 1, bas + n + 1))
    x.yaz(v, kl)
    x.zincir(kl)
    x.kok += x.gir("Film.bin", 0x20, kl[0], len(v), False, True)
    x.bitir(K + "\\x2.img")
    s = S(K + "\\x2.img", "x2", "--hizli")
    bek("büyük zincir", "%d kümelik dosya %.1f sn" % (n, s.t), s.t < 8 and s.ayni("Film.bin", v), s)


def yeniden_bicim():
    ad = [a for a in B if not a.endswith(".txt")]
    x = X(C=32768, N=400, veri=1024)
    o = x.veri * 512 + 40 * 32768
    n = 0
    for a in ad * 3:
        v = B[a]
        o = (o + 4095) // 4096 * 4096 + 4096
        x.D[o : o + len(v)] = v
        o += len(v)
        n += 1
    x.D[600 * 512 + 3584 : 600 * 512 + 3584 + len(B["Şema.png"])] = B["Şema.png"][: (x.veri - 600) * 512 - 3584]
    x.bitir(K + "\\b1.img")
    s = S(K + "\\b1.img", "b1")
    m = int(s.c.split("bulunan=")[1].split()[0])
    bek(
        "yeniden biçimlenmiş",
        "başka küme boyuyla biçimlenen bellekte %d eski dosyadan %d bulundu" % (n, m),
        m >= n and all(any(s.ic(q) == B[a] for q in s.L) for a in ad),
        s,
    )


def durdurma():
    g = K + "\\k2.img"
    imaj.fat32(g, B, True)
    f = open(g, "r+b")
    b = bytearray(f.read(512))
    f.close()
    imaj.seyrek_uzat(g, 12 << 30)
    struct.pack_into("<I", b, 32, (12 << 30) // 512)
    f = open(g, "r+b")
    f.write(b)
    f.close()
    s = S(g, "k2", "--kes", "1500")
    bek(
        "durdurma",
        "biçimlenmiş bellekte durdurunca o ana kadar görülen 9 dosya kaydedilmeli (%.1f sn)" % s.t,
        "iptal=True" in s.c and all(any(s.ic(q) == v for q in s.L) for v in B.values()),
        s,
    )
    s = S(K + "\\k2.img", "k3", "--kes", "300", "--kes2", "300")
    bek(
        "durdurma",
        "ikinci durdurmada geçici dosya kalmamalı",
        not any(f.endswith(".gecici") for _, _, fs in os.walk(s.h) for f in fs),
        s,
    )
    os.remove(g)


def belirsiz_yazi():
    t1 = ("Biyoloji ödevi satırı. " * 60).encode()
    t2 = ("Tarih notu, uzun olan. " * 90).encode()
    D = {"Tarih.txt": t2, "Biyoloji.txt": t1}
    imaj.fat32(K + "\\a1.img", D, False, yerler={"Tarih.txt": 3000, "Biyoloji.txt": 3000 + 65536})
    s = S(K + "\\a1.img", "a1", "--hizli")
    bek(
        "belirsiz yazı",
        "iki aday da verilmeli, hiçbirine sağlam denmemeli",
        s.durum("Biyoloji.txt") == "Yarım olabilir" and any(s.ic(q) == t1 for q in s.L),
        s,
    )
    s2 = S(K + "\\a1.img", "", "--hizli", klasor=s.h)
    bek(
        "liste",
        "aynı klasöre ikinci kurtarma ilk listeyi silmemeli",
        len([f for f in os.listdir(s.h) if f.startswith("Kurtarma Listesi")]) == 2,
        s2,
    )


def yanlis_uzanti():
    heic = struct.pack(">I", 24) + b"ftypheic" + b"\0" * 12 + os.urandom(9000)
    ico = b"\0\0\1\0\1\0" + os.urandom(1144)
    D = {"IMG_0001.jpg": heic, "favicon.png": ico, "Kayıp.docx": os.urandom(7000)}
    imaj.fat32(K + "\\u1.img", D, False, yerler={"IMG_0001.jpg": 30000, "favicon.png": 31000, "Kayıp.docx": 32000})
    s = S(K + "\\u1.img", "u1", "--hizli")
    bek(
        "yanlış uzantı",
        "içeriği tanınan dosya uyarıyla verilmeli, tanınmayan verilmemeli",
        s.ayni("IMG_0001.jpg", heic)
        and s.ayni("favicon.png", ico)
        and s.durum("IMG_0001.jpg") == "Yarım olabilir"
        and s.durum("Kayıp.docx") == "Açılmıyor",
        s,
    )


def eski_kayit():
    """Silinmiş eski kaydın yerine sonradan başka dosya yazılmış, onun da adı kaybolmuş: içerik yine bulunmalı, eski ad sağlam sayılmamalı."""
    bpdf = pdf_yap()
    kj = kucuk_jpg()
    xl = B["Bütçe Çizelgesi.xlsx"]
    mp3 = b"ID3\3\0\0\0\0\0\0" + os.urandom(400000)
    yer = {"Eski Sunum.docx": 20000, "Eski Resim.jpg": 21000, "Eski Rapor.pdf": 22000, "Şarkı.mp3": 24000}
    imaj.fat32(
        K + "\\e1.img",
        {"Eski Sunum.docx": dx[:9000], "Eski Resim.jpg": dx2[:7000], "Eski Rapor.pdf": bpdf[:40000], "Şarkı.mp3": mp3},
        False,
        yerler=yer,
    )
    veri = imaj.YER["e1.img"]["veri"]
    with open(K + "\\e1.img", "r+b") as f:
        for c, v in ((20000, dx), (21000, dx2), (22000, bpdf), (24040, kj), (24300, xl)):
            assert len(v) < 1000 * 512
            f.seek(veri + (c - 2) * 512)
            f.write(v)
    s = S(K + "\\e1.img", "e1")
    var = lambda v: next((x["Durum"] for x in s.L if s.ic(x) == v), None)
    bek(
        "eski kayıt",
        "eski kaydın yerinde duran belge, sunum ve PDF bulunmalı: %r" % [var(v) for v in (dx, dx2, bpdf, xl)],
        all(var(v) == "Sağlam" for v in (dx, dx2, bpdf, xl)),
        s,
    )
    bek(
        "eski kayıt",
        'yeri belirsiz fotoğraf uyarıyla verilmeli, "sağlam" denip yanlış olan olmamalı',
        var(kj) == "Yarım olabilir" and not s.yalan({dx, dx2, bpdf, xl, kj}) and all(s.durum(a) != "Sağlam" for a in yer),
        s,
    )


def fat_yama(yol, zincirler, sil=None):
    """FAT32 imajında küme zincirlerini dolu işaretler; "sil" adlı kök klasörün kaydını siler ama yerini boşaltmaz."""
    with open(yol, "r+b") as f:
        b = f.read(512)
        (ay,) = struct.unpack("<H", b[14:16])
        (fs,) = struct.unpack("<I", b[36:40])
        for z in zincirler:
            for i, c in enumerate(z):
                for t in range(2):
                    f.seek((ay + t * fs) * 512 + c * 4)
                    f.write(struct.pack("<I", z[i + 1] if i + 1 < len(z) else 0x0FFFFFFF))
        if sil:
            o = (ay + 2 * fs) * 512
            f.seek(o)
            k = bytearray(f.read(512))
            i = k.find(sil.encode("utf-16le")[:10]) // 32 * 32
            assert i >= 0
            while k[i + 11] == 15:
                k[i] = 0xE5
                i += 32
            k[i] = 0xE5
            f.seek(o)
            f.write(k)


def sahipsiz_yer():
    """Bellek işlem bitmeden çekilmiş: dosyanın yeri dolu görünür ama hiçbir klasöre bağlı değildir."""
    kac = lambda v: (len(v) + 511) // 512
    sira = lambda c, v: list(range(c, c + kac(v)))
    xl = B["Bütçe Çizelgesi.xlsx"]
    yz = ("Yarıda silinen notun satırı.\r\n" * 150).encode()
    film = os.urandom(3 << 20)
    D = {
        "Yarıda Silinen.docx": dx,
        "Duran Tablo.xlsx": xl,
        "Yarıda Silinen.txt": yz,
        "Duran Film.bin": film,
        "Boş.txt": b"x",
        "FILE0000.CHK": j0,
    }
    yer = {
        "Yarıda Silinen.docx": 30000,
        "Duran Tablo.xlsx": 31000,
        "Yarıda Silinen.txt": 32000,
        "Duran Film.bin": 50000,
        "Boş.txt": 33000,
        "FILE0000.CHK": 34000,
    }
    g = K + "\\y1.img"
    imaj.fat32(g, D, False, {"Duran Tablo.xlsx", "Duran Film.bin", "FILE0000.CHK"}, yer)
    veri = imaj.YER["y1.img"]["veri"]
    dag = [40000 + i * 2 + (i // 9) for i in range(kac(dx2))]
    with open(g, "r+b") as f:
        for i, c in enumerate(dag):
            f.seek(veri + (c - 2) * 512)
            f.write(dx2[i * 512 : i * 512 + 512].ljust(512, b"\0"))
    fat_yama(g, [sira(30000, dx), sira(32000, yz), dag])
    s = S(g, "y1")
    bek(
        "sahipsiz yer",
        "FAT32: silme bitmeden çekilen bellekte dosya adıyla ve sağlam gelmeli",
        s.ayni("Yarıda Silinen.docx", dx) and s.durum("Yarıda Silinen.docx") == "Sağlam" and s.ayni("Yarıda Silinen.txt", yz),
        s,
    )
    bek(
        "sahipsiz yer",
        "FAT32: kaydı hiç yazılmamış parçalı belge zincirinden gelmeli",
        any(s.ic(x) == dx2 and x["Durum"] == "Sağlam" for x in s.L),
        s,
    )
    bek(
        "sahipsiz yer",
        "FAT32: Windows onarımının FILE0000.CHK yaptığı fotoğraf türüyle verilmeli",
        any(s.ic(x) == j0 and x["Dosya"].endswith(".jpg") for x in s.L),
        s,
    )
    bek(
        "sahipsiz yer",
        "FAT32: yerinde duran dosyalar yeniden çıkarılmamalı",
        not any(s.ic(x) in (xl, film) for x in s.L) and not s.yalan({dx, dx2, yz, j0, b"x"}),
        s,
    )
    g = K + "\\y2.img"
    D = {"Büyük Film.bin": film, **B}
    ad = [*D]
    tek = [a for i, a in enumerate(ad) if i % 2]
    yer = {a: 20000 + i * 3000 for i, a in enumerate(ad)}
    yer["Büyük Film.bin"] = 60000
    imaj.fat32(g, D, False, True, yer)
    fat_yama(g, [], "Okul")
    s = S(g, "y2")
    bek(
        "sahipsiz yer",
        "FAT32: silinmesi yarım kalan klasörün %d dosyası gelmeli, ötekiler yeniden çıkarılmamalı" % len(tek),
        all(s.ayni(a, D[a]) for a in tek) and not any(s.bul(a) for a in ad if a not in tek),
        s,
    )
    x = X()
    k = x.yaz(film[: 2 << 20])
    [x.dolu(q) for q in k]
    x.kok += x.gir("Duran Film.bin", 0x20, k[0], 2 << 20, True, False)
    k = x.yaz(xl)
    [x.dolu(q) for q in k]
    x.zincir(k)
    x.kok += x.gir("Duran Tablo.xlsx", 0x20, k[0], len(xl), False, False)
    k = x.yaz(dx)
    [x.dolu(q) for q in k]
    x.kok += x.gir("Yarıda Silinen.docx", 0x20, k[0], len(dx), True, True)
    k = x.yaz(dx2)
    [x.dolu(q) for q in k]
    k = x.yaz(yz)
    [x.dolu(q) for q in k]
    kl = x.yaz(x.gir("Yarıda Silinen.txt", 0x20, k[0], len(yz), True, True))
    x.dolu(kl[0])
    x.kok += x.gir("Eski Klasör", 0x10, kl[0], x.C, True, True)
    x.bitir(K + "\\y3.img")
    s = S(K + "\\y3.img", "y3")
    bek(
        "sahipsiz yer",
        "exFAT: yeri dolu kalmış silinmiş dosya ve klasör adıyla, kaydı olmayan belge içeriğinden gelmeli",
        s.ayni("Yarıda Silinen.docx", dx)
        and s.durum("Yarıda Silinen.docx") == "Sağlam"
        and s.ayni("Yarıda Silinen.txt", yz)
        and any(s.ic(q) == dx2 and q["Durum"] == "Sağlam" for q in s.L),
        s,
    )
    bek(
        "sahipsiz yer",
        "exFAT: yerinde duran dosyalar yeniden çıkarılmamalı",
        not any(s.ic(q) in (xl, film[: 2 << 20]) for q in s.L) and not s.yalan({dx, dx2, yz}),
        s,
    )


def arizali_sektor():
    g = K + "\\s1.img"
    v = os.urandom(3 << 20)
    imaj.fat32(g, {"video.bin": v}, False)
    Y = imaj.YER["s1.img"]
    c, n = Y["dosya"]["video.bin"]
    o = (Y["veri"] + (c - 2) * 512 + (1 << 20)) // 4096 * 4096
    for ad, yerler in (("s1", [o]), ("s2", [o - o % 65536 + i * 65536 + 4096 * 3 for i in range(4)])):
        h = k32.CreateFileW(g, 0xC0000000, 7, None, 3, 0, None)
        [k32.LockFile(H(h), ctypes.c_uint32(y), 0, 4096, 0) for y in yerler]
        s = S(g, ad, "--hizli")
        k32.CloseHandle(H(h))
        q = s.L and s.ic(s.L[0])
        f = sum(a != b for a, b in zip(v, q)) if q else -1
        bek(
            "arızalı sektör",
            "%d KB arızada %d bayt kayıp, bildirilen %s" % (len(yerler) * 4, f, s.c.split("okunamayan=")[1].split()[0]),
            0 < f <= len(yerler) * 4096 and "okunamayan=%d " % (len(yerler) * 4096) in s.c and s.L[0]["Durum"] != "Sağlam",
            s,
        )


for f in (
    cakisma_ntfs,
    geri_donusum,
    exfat_klasor,
    buyuk_zincir,
    yeniden_bicim,
    durdurma,
    belirsiz_yazi,
    yanlis_uzanti,
    eski_kayit,
    sahipsiz_yer,
    arizali_sektor,
):
    if SEC in f.__name__:
        try:
            f()
        except Exception as e:
            bek(f.__name__, "sınama hatası %r" % e, False)
shutil.rmtree(w + K, ignore_errors=True) if not kotu else None
print("KURTARMA 2", "GECTI" if not kotu else "KALDI %s" % sorted(set(kotu)))
sys.exit(bool(kotu))

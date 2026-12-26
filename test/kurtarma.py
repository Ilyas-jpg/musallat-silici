"""Kurtarma motorunun zor durumları: üzerine yazılmış, arızalı sektörlü, yarıda çıkarılan, durdurulan, bozuk bellekler.
Kullanım: python kurtarma.py <çalışma klasörü> <musallat-komut.exe> [bozma sayısı] [ad parçası]"""

import os, sys, re, io, struct, random, hashlib, subprocess, ctypes, time, shutil, zipfile, concurrent.futures as cf

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import imaj

K = os.path.abspath(sys.argv[1])
C = os.path.abspath(sys.argv[2])
N = int(sys.argv[3]) if len(sys.argv) > 3 else 160
w = "\\\\?\\"
R = random.Random(11)
if os.path.isdir(K):
    shutil.rmtree(w + K)
os.makedirs(K)
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.CreateFileW.restype = ctypes.c_void_p
H = ctypes.c_void_p
kotu = []
B = imaj.belgeler()
oz = lambda b: hashlib.sha256(b).hexdigest()


def kos(img, ad, *a, sure=50):
    h = K + "\\cikan-" + ad
    t = time.time()
    try:
        r = subprocess.run([C, "kurtar", img, h, *a], capture_output=True, stdin=subprocess.DEVNULL, timeout=sure)
        c = r.stdout.decode("utf-8", "replace") + r.stderr.decode("utf-8", "replace")
        kod = r.returncode
    except subprocess.TimeoutExpired:
        c = "ZAMAN ASIMI"
        kod = -99
    y = {}
    for x, _, fs in os.walk(w + h):
        for f in fs:
            if f != "Kurtarma Listesi.csv":
                y.setdefault(oz(open(x + "\\" + f, "rb").read()), []).append((x + "\\" + f)[4 + len(h) + 1 :])
    return kod, c, y, time.time() - t


def bek(ad, ne, k, c=""):
    print("%-7s %s: %s" % ("gecti" if k else "KALDI", ad, ne))
    if not k:
        kotu.append(ad)
        print("         " + c[:900].replace("\n", "\n         "))


def kilitle(yol, ofs, boy):
    """Baytları kilitler: okuyan program tıpkı arızalı sektördeki gibi hata alır."""
    h = k32.CreateFileW(yol, 0xC0000000, 7, None, 3, 0, None)
    assert k32.LockFile(
        H(h),
        ctypes.c_uint32(ofs & 0xFFFFFFFF),
        ctypes.c_uint32(ofs >> 32),
        ctypes.c_uint32(boy & 0xFFFFFFFF),
        ctypes.c_uint32(boy >> 32),
    )
    return h


sag = lambda y, ad: any("Yarım" not in p and "Açılmay" not in p for p in y.get(oz(B[ad]), []))
f32 = K + "\\f32.img"
imaj.fat32(f32, B, False)
Y = imaj.YER["f32.img"]
ham = open(f32, "rb").read()


def yer(ad, i):
    c, n = Y["dosya"][ad]
    return Y["veri"] + (c - 2 + i) * Y["C"]


def uzerine():
    d = bytearray(ham)
    m = "Tez Taslağı 2.docx"
    j = "Düğün Fotoğrafı 0.jpg"
    for ad in (m, j):
        c, n = Y["dosya"][ad]
        q = n // 2
        for z in range(3):
            o = yer(ad, q + z)
            d[o : o + 512] = bytes(R.getrandbits(8) for _ in range(512))
            [struct.pack_into("<I", d, Y["fat"] + f * Y["fatboy"] + (c + q + z) * 4, 0x0FFFFFFF) for f in range(2)]
    g = K + "\\uzerine.img"
    open(g, "wb").write(d)
    kod, c, y, _ = kos(g, "uzerine")
    yol = [p for v in y.values() for p in v]
    bek(
        "üzerine yazılmış",
        'ortası ezilen belge ve fotoğraf "sağlam" sayılmamalı',
        kod == 0 and not any(p.startswith("Silinmiş Dosyalar") and (m in p or j in p) for p in yol),
        c + "\n".join(yol),
    )
    bek("üzerine yazılmış", "ötekiler sağlam gelmeli", all(sag(y, a) for a in B if a not in (m, j)), c)


def arizali():
    g = K + "\\ariza.img"
    open(g, "wb").write(ham)
    m = "Tez Taslağı 1.docx"
    h = kilitle(g, yer(m, 4) // 4096 * 4096, 8192)
    kod, c, y, _ = kos(g, "ariza")
    k32.CloseHandle(H(h))
    yol = [p for v in y.values() for p in v]
    bek("arızalı sektör", "okunamayan yer bildirilmeli", kod == 0 and "okunamadı" in c and re.search(r"okunamayan=(?!0 )", c), c)
    bek(
        "arızalı sektör",
        'o belge "Yarım Kalanlar"da, ötekiler sağlam',
        not any(p.startswith("Silinmiş Dosyalar") and m in p for p in yol) and all(sag(y, a) for a in B if a != m),
        c + "\n".join(yol),
    )


def cikarilan():
    g = K + "\\cikar.img"
    open(g, "wb").write(ham)
    imaj.seyrek_uzat(g, 3 << 30)
    b = bytearray(ham[:512])
    struct.pack_into("<I", b, 32, (3 << 30) // 512)
    f = open(g, "r+b")
    f.write(b)
    f.seek(6 * 512)
    f.write(b)
    f.close()
    p = subprocess.Popen([C, "kurtar", g, K + "\\cikan-cikar"], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL)
    # Program hedef klasörü açtıktan hemen sonra okumaya başlar; bellek ancak ondan sonra çekilir.
    son = time.time() + 20
    while not os.path.isdir(K + "\\cikan-cikar") and time.time() < son:
        time.sleep(0.01)
    time.sleep(0.25)
    h = kilitle(g, 0, 4 << 30)
    t = time.time()
    c = p.communicate(timeout=40)[0].decode("utf-8", "replace")
    k32.CloseHandle(H(h))
    bek(
        "yarıda çıkarılan",
        "anlaşılır iletiyle ve hemen durmalı (%.1f sn)" % (time.time() - t),
        p.returncode == 3 and "çıkarıldı" in c and time.time() - t < 20,
        c,
    )
    os.remove(g)


def durdurulan():
    B2 = {a: v for a, v in B.items()}
    g = K + "\\durdur.img"
    imaj.ntfs(g, B2)
    imaj.seyrek_uzat(g, 12 << 30)
    f = open(g, "r+b")
    f.seek(40)
    f.write(struct.pack("<Q", (12 << 30) // 512 - 1))
    f.close()
    kod, c, y, s = kos(g, "durdur", "--kes", "900")
    bek(
        "durdurulan arama",
        "o ana kadar bulunanlar kaydedilmeli (%.1f sn)" % s,
        "iptal=True" in c and sum(sag(y, a) for a in B) == len(B),
        c,
    )
    os.remove(g)


def duranlar():
    """Silinmemiş dosyaları alma kipinde hiçbir dosya sessizce atlanmamalı."""

    def ole(ic):
        return (
            b"\xd0\xcf\x11\xe0\xa1\xb1\x1a\xe1"
            + b"\0" * 16
            + struct.pack("<HHHHHHIIIIII", 0x3E, 3, 0xFFFE, 9, 6, 0, 0, 0, 1, 1, 0, 4096)
            + struct.pack("<IIII", 0xFFFFFFFE, 0, 0xFFFFFFFE, 0)
            + struct.pack("<I", 0)
            + b"\xff" * (108 * 4)
            + struct.pack("<IIIII", 0xFFFFFFFD, 0xFFFFFFFE, 0xFFFFFFFE, 0xFFFFFFFF, 0xFFFFFFFF).ljust(512, b"\xff")
            + "Root Entry".encode("utf-16le").ljust(512, b"\0")
            + ic.ljust(512, b"\0")
        )

    D = {
        "Parolalı.docx": ole(b"EncryptedPackage"),
        "Eski Film.mov": struct.pack(">I", 2008)
        + b"mdat"
        + bytes(R.getrandbits(8) for _ in range(2000))
        + struct.pack(">I", 108)
        + b"moov"
        + b"\0" * 100,
        "Rapor.xls": b"<html><table><tr><td>1</td></tr></table></html>" * 20,
        "oyun.js": b"var a=1;\r\n" * 50,
        "kur.bat": b"@echo off\r\n" * 9,
        "v1.2.final": b"metin " * 300,
        "Bozulmuş.jpg": bytes(R.getrandbits(8) for _ in range(5000)),
        "veri.dat": bytes(R.getrandbits(8) for _ in range(3000)),
        "çalışan.exe": b"MZ" + b"\0" * 600,
        "kısa.lnk": b"L\0\0\0" + b"\1" * 200,
        "Tez.docx": B["Tez Taslağı 0.docx"],
    }
    g = K + "\\duran.img"
    imaj.fat32(g, D, False, duran=True)
    kod, c, y, _ = kos(g, "duran", "--hepsi", "--hizli")
    yok = [a for a, v in D.items() if oz(v) not in y]
    bek(
        "duran dosyalar",
        "program ve kısayol dışında hepsi alınmalı, eksik: " + repr(yok),
        set(yok) == {"çalışan.exe", "kısa.lnk"} and "program=2" in c,
        c,
    )
    kod, c, y, _ = kos(g, "duran2", "--hizli")
    bek("duran dosyalar", "istenmedikçe alınmamalı", not y, c)


def karisan():
    """FAT32 silinen dosyanın yerini yarım yazar: iki aday da geçerli bir belgeyse boyu tutan seçilmeli."""
    D = {a: B[a] for a in ("Tez Taslağı 0.docx", "Tez Taslağı 2.docx", "Düğün Fotoğrafı 0.jpg", "Düğün Fotoğrafı 1.jpg", "not.txt")}
    g = K + "\\karis.img"
    imaj.fat32(
        g,
        D,
        False,
        yerler={
            "Tez Taslağı 0.docx": 3000,
            "Tez Taslağı 2.docx": 3000 + 65536,
            "Düğün Fotoğrafı 0.jpg": 8000,
            "Düğün Fotoğrafı 1.jpg": 8000 + 65536,
            "not.txt": 16000,
        },
    )
    kod, c, y, _ = kos(g, "karis", "--hizli")
    bek(
        "karışan adaylar",
        "her ad kendi içeriğiyle gelmeli",
        all(any(a in p for p in y.get(oz(v), [])) for a, v in D.items()),
        c + repr(y),
    )


def bozulan():
    """Rastgele bozulmuş belleklerde çökme ya da takılma olmamalı."""
    e = K + "\\e.img"
    n = K + "\\n.img"
    imaj.exfat(e, B)
    imaj.ntfs(n, B)
    asil = {
        "fat32": (ham, Y["veri"] + 300 * 512),
        "exfat": (open(e, "rb").read(), 256 * 512 + 4096 * 40),
        "ntfs": (open(n, "rb").read(), 4096 * 400),
    }

    def bir(i):
        r = random.Random(i)
        tur = ("fat32", "exfat", "ntfs")[i % 3]
        a, bas = asil[tur]
        d = bytearray(a)
        cesit = r.choice(["acilis", "tablo", "tablo", "kisa", "sifir"])
        if cesit == "acilis":
            for _ in range(r.randint(1, 5)):
                d[r.randrange(11, 120)] = r.getrandbits(8)
        elif cesit == "kisa":
            d = d[: r.randrange(600, len(d))]
        elif cesit == "sifir":
            o = r.randrange(512, bas)
            d[o : o + r.randrange(512, 65536)] = b"".ljust(r.randrange(1, 65536), bytes([r.choice([0, 255, 0xE5])]))
            d = d[: len(a)]
        else:
            for _ in range(r.randint(20, 4000)):
                d[r.randrange(512, bas)] = r.getrandbits(8)
        g = K + "\\boz%d.img" % i
        open(g, "wb").write(d)
        kod, c, y, s = kos(g, "boz%d" % i, *(["--hepsi"] if i % 2 else []), sure=30)
        os.remove(g)
        shutil.rmtree(w + K + "\\cikan-boz%d" % i, ignore_errors=True)
        return None if kod in (0, 3) and "Unhandled" not in c and "İşlenmeyen" not in c and "   at " not in c else (
            i,
            tur,
            cesit,
            kod,
            c[:600],
        ), s

    with cf.ThreadPoolExecutor(6) as x:
        s = list(x.map(bir, range(N)))
    h = [q for q, _ in s if q]
    bek("bozulmuş bellek", "%d rastgele bozmada çökme yok, en uzun %.1f sn" % (N, max(t for _, t in s)), not h, repr(h[:2]))


def hedef():
    r = subprocess.run([C, "kurtar", "\\\\.\\C:", "C:\\yeni klasor deneme"], capture_output=True, stdin=subprocess.DEVNULL)
    bek(
        "hedef",
        "aranan sürücünün üstüne yazmayı reddetmeli",
        not os.path.exists("C:\\yeni klasor deneme") and r.returncode == 3,
        r.stdout.decode("utf-8", "replace"),
    )
    r = subprocess.run([C, "kurtar", f32, "Q:\\yok"], capture_output=True, stdin=subprocess.DEVNULL)
    bek("hedef", "olmayan hedef baştan söylenmeli", r.returncode == 3, r.stdout.decode("utf-8", "replace"))


isler = [uzerine, arizali, cikarilan, durdurulan, duranlar, karisan, hedef]
if len(sys.argv) > 4:
    isler = [i for i in isler if sys.argv[4] in i.__name__]
with cf.ThreadPoolExecutor(4) as x:
    [f.result() for f in [x.submit(i) for i in isler]]
N and bozulan()
print("KURTARMA", "GECTI" if not kotu else "KALDI %s" % sorted(set(kotu)))
sys.exit(bool(kotu))

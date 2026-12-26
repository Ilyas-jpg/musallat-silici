"""Sınama imajları: NTFS, exFAT, FAT32 (silinmiş) ve hızlı biçimlenmiş FAT32. Gerçek Office/PDF/görsel dosyaları kullanır."""

import sys, io, os, ctypes, struct, random, json, hashlib, zlib
from datetime import datetime

R = random.Random(5)


def seyrek_uzat(yol, boy):
    """Dosyayı diskte yer kaplamadan büyütür: 12 GB'lık bellek denemesi birkaç MB tutar."""
    k = ctypes.WinDLL("kernel32", use_last_error=True)
    k.CreateFileW.restype = ctypes.c_void_p
    h = ctypes.c_void_p(k.CreateFileW(yol, 0xC0000000, 7, None, 3, 0, None))
    d = ctypes.c_uint32()
    seyrek_yap, bastan = 0x900C4, 0
    assert k.DeviceIoControl(h, seyrek_yap, None, 0, None, 0, ctypes.byref(d), None), ctypes.get_last_error()
    assert k.SetFilePointerEx(h, ctypes.c_int64(boy), None, bastan) and k.SetEndOfFile(h), ctypes.get_last_error()
    k.CloseHandle(h)


def belgeler():
    import docx, openpyxl
    from PIL import Image
    from reportlab.pdfgen import canvas

    o = {}
    for i in range(3):
        d = docx.Document()
        [d.add_paragraph("Tez bölümü %d satır %d ğüşiöç %s" % (i, j, R.random())) for j in range(300 * (i + 1))]
        b = io.BytesIO()
        d.save(b)
        o["Tez Taslağı %d.docx" % i] = b.getvalue()
    w = openpyxl.Workbook()
    [w.active.append([j, R.random(), "gelir"]) for j in range(3000)]
    b = io.BytesIO()
    w.save(b)
    o["Bütçe Çizelgesi.xlsx"] = b.getvalue()
    for i in range(2):
        g = Image.effect_noise((900, 700), 60 + i * 20).convert("RGB")
        b = io.BytesIO()
        g.save(b, "JPEG", quality=88)
        o["Düğün Fotoğrafı %d.jpg" % i] = b.getvalue()
    g = Image.effect_noise((300, 300), 50)
    b = io.BytesIO()
    g.save(b, "PNG")
    o["Şema.png"] = b.getvalue()
    b = io.BytesIO()
    c = canvas.Canvas(b)
    [(c.drawString(50, 700, "Sayfa %d" % i), c.showPage()) for i in range(40)]
    c.save()
    o["Sözleşme.pdf"] = b.getvalue()
    o["not.txt"] = "Kısa not: İğne oyası şöyle.".encode("utf-8")
    return o


def ft(d):
    return int((d - datetime(1601, 1, 1)).total_seconds() * 10**7)


T = datetime(2026, 11, 20, 14, 30)
YER = {}  # sınamalar hangi dosyanın hangi kümede durduğunu buradan bilir


# ---------------------------------------------------------------- NTFS
def ntfs(yol, B):
    C = 4096
    N = 6000
    D = bytearray(N * C)
    bit = bytearray(N // 8 + 8)

    def isaretle(c, n):
        for i in range(c, c + n):
            bit[i >> 3] |= 1 << (i & 7)

    MFTC = 100
    MS = 64  # 64 kume = 256 kayit
    isaretle(0, 2)
    isaretle(MFTC, MS)
    kay = {}

    def oz(t, ic, ad=""):  # yerlesik
        a = ad.encode("utf-16le")
        vo = (24 + len(a) + 7) & ~7
        l = (vo + len(ic) + 7) & ~7
        return (
            struct.pack("<IIBBHHHIHBB", t, l, 0, len(ad), 24, 0, 0, len(ic), vo, 0, 0)
            + a
            + b"\0" * (vo - 24 - len(a))
            + ic
            + b"\0" * (l - vo - len(ic))
        )

    def uz(t, kos, boy):
        r = b""
        on = 0
        for c, n in kos:
            d = c - on
            on = c
            r += bytes([0x32 | 0x00]) if False else b""
            nb = n.to_bytes(2, "little")
            db = d.to_bytes(3, "little", signed=True)
            r += bytes([0x32]) + nb + db
        r += b"\0"
        top = sum(n for _, n in kos)
        l = (64 + len(r) + 7) & ~7
        return (
            struct.pack("<IIBBHHHQQHHIQQQ", t, l, 1, 0, 64, 0, 0, 0, top - 1, 64, 0, 0, top * C, boy, boy) + r + b"\0" * (l - 64 - len(r))
        )

    def adoz(ust, us, ad, boy, kl):
        t = ft(T)
        ic = (
            struct.pack("<QQQQQQQII", ust | us << 48, t, t, t, t, (boy + C - 1) // C * C, boy, 0x10000000 if kl else 0x20, 0)
            + bytes([len(ad), 1])
            + ad.encode("utf-16le")
        )
        return oz(0x30, ic)

    def kayit(no, seq, bayrak, ozler):
        g = b"".join(ozler) + struct.pack("<I", 0xFFFFFFFF) + b"\0" * 4
        b = bytearray(1024)
        b[0:4] = b"FILE"
        struct.pack_into("<HHQHHHHIIQHHI", b, 4, 48, 3, 0, seq, 1, 56, bayrak, 56 + len(g), 1024, 0, 9, 0, no)
        b[56 : 56 + len(g)] = g
        assert 56 + len(g) < 1016
        usn = b"\x07\x00"
        b[48:50] = usn
        b[50:52] = b[510:512]
        b[52:54] = b[1022:1024]
        b[510:512] = usn
        b[1022:1024] = usn
        kay[no] = bytes(b)

    std = oz(0x10, struct.pack("<QQQQ", *[ft(T)] * 4) + b"\0" * 16)
    kayit(0, 1, 1, [std, adoz(5, 5, "$MFT", MS * C, 0), uz(0x80, [(MFTC, MS)], MS * C)])
    kayit(5, 5, 3, [std, adoz(5, 5, ".", 0, 1)])
    for no, ust, us, ad in [(40, 5, 5, "Users"), (41, 40, 3, "ali"), (42, 41, 3, "Desktop"), (43, 42, 3, "Okul Ödevleri")]:
        kayit(no, 3, 3, [std, adoz(ust, us, ad, 0, 1)])
    kayit(44, 4, 2, [std, adoz(42, 3, "Silinmiş Klasör", 0, 1)])  # silinmis klasor: sira no silinince 1 artar
    c = 300
    no = 50
    bek = {}
    for i, (ad, v) in enumerate(B.items()):
        n = (len(v) + C - 1) // C
        ust, us, kl = [
            (42, 3, "Users\\ali\\Desktop"),
            (43, 3, "Users\\ali\\Desktop\\Okul Ödevleri"),
            (44, 3, "Users\\ali\\Desktop\\Silinmiş Klasör"),
        ][i % 3]
        if len(v) < 500:
            ozl = [uz] and [oz(0x80, v)]
        elif i % 2 and n > 4:  # parcali: ikinci parca geride
            a = n // 2
            k = [(c + 400, a), (c, n - a)]
            D[(c + 400) * C : (c + 400) * C + a * C] = v[: a * C]
            D[c * C : c * C + len(v) - a * C] = v[a * C :]
            ozl = [uz(0x80, k, len(v))]
        else:
            D[c * C : c * C + len(v)] = v
            ozl = [uz(0x80, [(c, n)], len(v))]
        kayit(no, 2, 0, [std, adoz(ust, us, ad, len(v), 0)] + ozl)
        bek[ad] = (kl, hashlib.sha256(v).hexdigest())
        no += 1
        c += 900 if n > 4 and i % 2 else n + 3
        if c > N - 1500:
            raise SystemExit("imaj kucuk")
    # uzerine yazilmis silinmis dosya: baska dosya ayni kumeleri kullaniyor -> saglam diye verilmemeli
    v = B["Tez Taslağı 1.docx"]
    n = (len(v) + C - 1) // C
    D[c * C : c * C + n * C] = bytes(R.getrandbits(8) for _ in range(n * C))
    isaretle(c, n)
    kayit(no, 2, 0, [std, adoz(42, 3, "Üzerine Yazılmış.docx", len(v), 0), uz(0x80, [(c, n)], len(v))])
    kayit(no + 1, 2, 1, [std, adoz(42, 3, "Duran dosya.bin", n * C, 0), uz(0x80, [(c, n)], n * C)])
    BC = 20
    isaretle(BC, 1)
    kayit(6, 6, 1, [std, adoz(5, 5, "$Bitmap", N // 8, 0), uz(0x80, [(BC, 1)], N // 8)])
    D[BC * C : BC * C + N // 8] = bit[: N // 8]
    for no, b in kay.items():
        D[MFTC * C + no * 1024 : MFTC * C + no * 1024 + 1024] = b
    bs = bytearray(512)
    bs[0:3] = b"\xeb\x52\x90"
    bs[3:11] = b"NTFS    "
    struct.pack_into("<HB", bs, 11, 512, 8)
    bs[21] = 0xF8
    struct.pack_into("<QQQ", bs, 40, N * 8 - 1, MFTC, MFTC + MS + 1)
    bs[64] = 0xF6
    bs[68] = 1
    bs[510:512] = b"\x55\xaa"
    D[0:512] = bs
    open(yol, "wb").write(D)
    return bek


# ---------------------------------------------------------------- exFAT
def exfat(yol, B):
    S = 512
    C = 4096
    N = 5000
    fatO = 128
    veri = 256
    D = bytearray(veri * S + N * C)
    fat = [0] * (N + 2)
    fat[0] = 0xFFFFFFF8
    fat[1] = 0xFFFFFFFF
    bit = bytearray((N + 7) // 8)
    yer = lambda c: veri * S + (c - 2) * C

    def dolu(c):
        bit[(c - 2) >> 3] |= 1 << ((c - 2) & 7)

    def giris(ad, oz, ilk, boy, nc, sil):
        a = ad.encode("utf-16le")
        ns = (len(ad) + 14) // 15
        t = (T.year - 1980) << 25 | T.month << 21 | T.day << 16 | T.hour << 11 | T.minute << 5
        e = bytearray(32)
        e[0] = 0x85
        e[1] = 1 + ns
        struct.pack_into("<H", e, 4, oz)
        struct.pack_into("<III", e, 8, t, t, t)
        s = bytearray(32)
        s[0] = 0xC0
        s[1] = 1 | (2 if nc else 0)
        s[3] = len(ad)
        struct.pack_into("<Q", s, 8, boy)
        struct.pack_into("<IQ", s, 20, ilk, boy)
        r = [e, s]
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

    fat[2] = 0xFFFFFFFF
    dolu(2)
    fat[3] = 0xFFFFFFFF
    dolu(3)
    fat[4] = 0xFFFFFFFF
    dolu(4)
    bek = {}
    kok = bytearray(32)
    kok[0] = 0x81
    struct.pack_into("<IQ", kok, 20, 2, len(bit))
    kl = b""
    c = 20
    sk = 5  # silinmis klasor kumesi
    skb = b""
    for i, (ad, v) in enumerate(B.items()):
        n = (len(v) + C - 1) // C
        if i % 3 == 1 and n > 4:  # parcali, zincir yerinde
            k = [c + j * 2 for j in range(n)]
            for j, q in enumerate(k):
                D[yer(q) : yer(q) + len(v[j * C : j * C + C])] = v[j * C : j * C + C]
                fat[q] = k[j + 1] if j + 1 < n else 0xFFFFFFFF
            g = giris(ad, 0x20, c, len(v), False, True)
            c += 2 * n + 2
        else:
            D[yer(c) : yer(c) + len(v)] = v
            g = giris(ad, 0x20, c, len(v), True, True)
            c += n + 2
        if i % 2:
            kl += g
            bek[ad] = ("Okul", hashlib.sha256(v).hexdigest())
        else:
            skb += g
            bek[ad] = ("Silinmiş Klasör", hashlib.sha256(v).hexdigest())
    assert c < N
    kok += giris("Okul", 0x10, 4, C, True, False) + giris("Silinmiş Klasör", 0x10, sk, C, True, True)
    D[yer(3) : yer(3) + len(kok)] = kok
    D[yer(4) : yer(4) + len(kl)] = kl
    D[yer(sk) : yer(sk) + len(skb)] = skb
    D[yer(2) : yer(2) + len(bit)] = bit
    for i, x in enumerate(fat):
        struct.pack_into("<I", D, fatO * S + i * 4, x)
    b = bytearray(512)
    b[0:3] = b"\xeb\x76\x90"
    b[3:11] = b"EXFAT   "
    struct.pack_into("<QIIIII", b, 72, len(D) // S, fatO, veri - fatO, veri, N, 3)
    b[108] = 9
    b[109] = 3
    b[110] = 1
    b[510:512] = b"\x55\xaa"
    D[0:512] = b
    open(yol, "wb").write(D)
    return bek


# ---------------------------------------------------------------- FAT32 (kume sayisi 65536'dan buyuk: silinince ust yari kaybolur)
def fat32(yol, B, bicim, duran=False, yerler=None):  # duran: True, False ya da duran dosyaların adları
    dr = lambda ad: duran if isinstance(duran, bool) else ad in duran
    S = 512
    C = 512
    N = 90000
    ay = 32
    fs = (N + 2) * 4 // S + 1
    veri = (ay + 2 * fs) * S
    D = bytearray(veri + N * C)
    fat = [0] * (N + 2)
    fat[0] = 0x0FFFFFF8
    fat[1] = 0x0FFFFFFF
    yer = lambda c: veri + (c - 2) * C
    dt = (T.year - 1980) << 9 | T.month << 5 | T.day
    tt = T.hour << 11 | T.minute << 5
    say = [0]

    def gir(ad, oz, ilk, boy, sil):
        say[0] += 1
        k = ("DOSYA~%d" % say[0]).ljust(8)[:8].encode() + b"EXT"
        cs = 0
        for x in k:
            cs = ((cs & 1) << 7) + (cs >> 1) + x & 255
        u = ad + "\0" * (len(ad) % 13 > 0)
        u = u + "\uffff" * (-len(u) % 13)
        p = [u[i : i + 13] for i in range(0, len(u), 13)]
        r = []
        for i in range(len(p) - 1, -1, -1):
            a = p[i].encode("utf-16le")
            r.append(
                bytearray(
                    bytes([(i + 1) | (0x40 if i == len(p) - 1 else 0)]) + a[:10] + b"\x0f\0" + bytes([cs]) + a[10:22] + b"\0\0" + a[22:26]
                )
            )
        h = 0 if sil else ilk >> 16
        r.append(bytearray(k + bytes([oz, 0, 0]) + struct.pack("<HHHHHHHI", tt, dt, dt, h, tt, dt, ilk & 0xFFFF, boy)))
        if sil:
            for x in r:
                x[0] = 0xE5
        return b"".join(r)

    def nokta(c, u):
        return (
            b".          \x10\0\0"
            + struct.pack("<HHHHHHHI", tt, dt, dt, c >> 16, tt, dt, c & 0xFFFF, 0)
            + b"..         \x10\0\0"
            + struct.pack("<HHHHHHHI", tt, dt, dt, u >> 16, tt, dt, u & 0xFFFF, 0)
        )

    def kl(c, ust, ic):
        b = nokta(c, ust) + ic
        assert len(b) <= 8 * C
        D[yer(c) : yer(c) + len(b)] = b
        return (len(b) + C - 1) // C

    c = 66000 if not bicim else 300
    bek = {}
    A = b""
    Q = b""
    okul = c
    sk = c + 10
    c += 20
    for i, (ad, v) in enumerate(B.items()):
        if yerler:
            c = yerler[ad]
        n = (len(v) + C - 1) // C
        D[yer(c) : yer(c) + len(v)] = v
        g = gir(ad, 0x20, c, len(v), not bicim and not dr(ad))
        say.append((ad, c, n))
        if dr(ad):
            for q in range(n):
                fat[c + q] = c + q + 1 if q < n - 1 else 0x0FFFFFFF
        if i % 2:
            A += g
            bek[ad] = ("Okul", hashlib.sha256(v).hexdigest())
        else:
            Q += g
            bek[ad] = ("Silinmiş Klasör", hashlib.sha256(v).hexdigest())
        c += n + 3
    assert c < N
    n1 = kl(okul, 0, A)
    n2 = kl(sk, 0, Q)
    if not bicim:
        for i in range(n1):
            fat[okul + i] = okul + i + 1 if i < n1 - 1 else 0x0FFFFFFF
        if duran is True:
            for i in range(n2):
                fat[sk + i] = sk + i + 1 if i < n2 - 1 else 0x0FFFFFFF
        kok = gir("Okul", 0x10, okul, 0, False) + gir("Silinmiş Klasör", 0x10, sk, 0, duran is not True)
        D[yer(2) : yer(2) + len(kok)] = kok
    fat[2] = 0x0FFFFFFF
    for f in range(2):
        for i, x in enumerate(fat):
            struct.pack_into("<I", D, (ay + f * fs) * S + i * 4, x)
    b = bytearray(512)
    b[0:3] = b"\xeb\x58\x90"
    b[3:11] = b"MSDOS5.0"
    struct.pack_into("<HBHBHHBHHHII", b, 11, S, 1, ay, 2, 0, 0, 0xF8, 0, 63, 255, 0, len(D) // S)
    struct.pack_into("<IHHIHH", b, 36, fs, 0, 0, 2, 1, 6)
    b[82:90] = b"FAT32   "
    b[510:512] = b"\x55\xaa"
    D[0:512] = b
    D[6 * 512 : 7 * 512] = b
    open(yol, "wb").write(D)
    YER[os.path.basename(yol)] = dict(veri=veri, C=C, fat=ay * S, fatboy=fs * S, dosya={a: (c, n) for a, c, n in say[1:]})
    return bek


if __name__ == "__main__":
    K = sys.argv[1]
    os.makedirs(K, exist_ok=True)
    B = belgeler()
    j = {
        "ntfs": ntfs(K + "/ntfs.img", B),
        "exfat": exfat(K + "/exfat.img", B),
        "fat32": fat32(K + "/fat32.img", B, False),
        "bicim": fat32(K + "/bicim.img", B, True),
    }
    json.dump(j, open(K + "/beklenen.json", "w"))
    print({k: len(v) for k, v in j.items()}, "| en buyuk", max(map(len, B.values())))
    from dissect.ntfs import NTFS  # bagimsiz okuyucu: imaj gecerli mi

    n = NTFS(open(K + "/ntfs.img", "rb"))
    ok = 0
    for no in range(50, 50 + len(B)):
        r = n.mft.get(no)
        ad = r.filename
        d = r.open().read()
        ok += hashlib.sha256(d).hexdigest() == j["ntfs"][ad][1]
    print("dissect.ntfs ile okunan %d/%d" % (ok, len(B)))

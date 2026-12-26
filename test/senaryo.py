"""Yayın öncesi senaryolar. Her biri küçük bir düzen kurar, konsol sürümünü çalıştırır ve sonucu denetler. Gerçek virüs içermez.
Kullanım: python senaryo.py <çalışma klasörü> <musallat-komut.exe> [ad parçası]"""

import msvcrt, tempfile
import os, sys, re, struct, glob, json, shutil, ctypes, subprocess, hashlib, winreg, time, concurrent.futures as cf

KOK = "Software\\MusallatDeneme9\\" + os.path.basename(os.path.abspath(sys.argv[1]))
K = os.path.abspath(sys.argv[1])
C = os.path.abspath(sys.argv[2])
T = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "cikti", "taklit")
SEC = sys.argv[3] if len(sys.argv) > 3 else ""
w = "\\\\?\\"
k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.GetFileAttributesW.restype = ctypes.c_uint32
k32.CreateFileW.restype = ctypes.c_void_p
PDF = b"%PDF-1.4\n" + b"metin " * 600 + b"\n%%EOF"
DAM = open(T + "/damgali.exe", "rb").read()
KUM = open(T + "/kume.exe", "rb").read()
MAS = open(T + "/masum.exe", "rb").read()


def oz(p, a):
    assert k32.SetFileAttributesW(w + p, a), (p, ctypes.get_last_error())


def ozo(p):
    a = k32.GetFileAttributesW(w + p)
    return None if a == 0xFFFFFFFF else a


def yaz(p, b=PDF, a=0):
    os.makedirs(w + os.path.dirname(p), exist_ok=True)
    open(w + p, "wb").write(b)
    a and oz(p, a)
    return p


def var(p):
    return ozo(p) is not None


def oku(p):
    return open(w + p, "rb").read()


def sil(p):
    for x, ds, fs in os.walk(w + p, topdown=False):
        for f in fs:
            k32.SetFileAttributesW(x + "\\" + f, 0x80)
            os.remove(x + "\\" + f)
        for d in ds:
            k32.SetFileAttributesW(x + "\\" + d, 0x10)
            os.rmdir(x + "\\" + d)
    os.rmdir(w + p)


class O:
    """Bir senaryonun kendi klasörü: flaş, sahte bilgisayar ve sahte kayıt defteri."""

    def __init__(s, ad):
        s.ad = ad
        s.k = K + "\\" + ad
        s.f = s.k + "\\Flas"
        s.p = s.k + "\\PC"
        s.r = KOK + "\\" + ad
        s.h = []
        if os.path.isdir(w + s.k):
            sil(s.k)
        os.makedirs(s.f)
        os.makedirs(s.p + "\\Users\\ali\\AppData\\Roaming")
        os.makedirs(s.p + "\\Windows")

    def cal(s, *a, flas=True, ort=None, bekle=50):
        c = [C, *a] + (["--flas"] if flas and a[0] in ("tara", "temizle", "goster") else []) + ["--deneme", s.p, s.r]
        r = subprocess.run(c, capture_output=True, stdin=subprocess.DEVNULL, timeout=bekle, env={**os.environ, **(ort or {})})
        s.kod = r.returncode
        s.cikti = r.stdout.decode("utf-8", "replace") + r.stderr.decode("utf-8", "replace")
        return s.cikti

    def liste(s, *yol, **kw):
        l = s.k + "\\liste.tsv"
        s.cal("tara", *(yol or (s.f,)), "--liste", l, **kw)
        return [x.split("\t") for x in open(l, encoding="utf-8").read().splitlines()]

    def oturum(s):
        return re.search(r"^OTURUM (.+?)\s*$", s.cikti, re.M).group(1)

    def sayi(s, ad):
        m = re.search(r"\b%s=(\S+)" % ad, s.cikti)
        return m and m.group(1)

    def bek(s, ne, kosul):
        if not kosul:
            s.h.append(ne)


def reg(k, d, v, t=winreg.REG_SZ):
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, k) as h:
        winreg.SetValueEx(h, d, 0, t, v)


S = {}


def sen(f):
    S[f.__name__] = f
    return f


@sen
def antivirus_kilidi(o):
    "Antivirüs virüsü kilitlemiş: içi okunamıyor"
    for d in ("Ödevler", "Müzik", "Staj"):
        yaz(f"{o.f}\\{d}\\belge.pdf")
        yaz(f"{o.f}\\{d}\\{d}.exe", DAM)
    yaz(o.f + "\\MusaLLaT.exe", DAM)
    yaz(o.f + "\\Oyun\\Oyun.exe", MAS + b"x" * 999)
    oz(o.f + "\\Ödevler", 0x16)
    o.cal("temizle", o.f, "--engel", r"\.exe$")
    o.bek(
        "kilitli kopyalar silinmeli",
        not any(var(f"{o.f}\\{d}\\{d}.exe") for d in ("Ödevler", "Müzik", "Staj")) and not var(o.f + "\\MusaLLaT.exe"),
    )
    o.bek("tek kilitli program kullanıcıya bırakılmalı", var(o.f + "\\Oyun\\Oyun.exe"))
    o.bek("belgeler durmalı", all(oku(f"{o.f}\\{d}\\belge.pdf") == PDF for d in ("Ödevler", "Müzik", "Staj")))
    o.bek("avsilinen=4", o.sayi("avsilinen") == "4")
    o.bek("gizli açılmalı", ozo(o.f + "\\Ödevler") & 6 == 0)
    o.cal("tara", o.f, "--engel", r"\.exe$")
    o.bek("şüpheli olarak anılmalı", "VirusKopyasi/Supheli/kilitli (seçili değil) = 1" in o.cikti)


@sen
def antivirus_yalanci_temiz(o):
    'Antivirüs kilitli virüs varken "virüs yok" denmemeli'
    for d in ("A", "B"):
        yaz(f"{o.f}\\{d}\\{d}.exe", DAM)
    o.cal("tara", o.f, "--engel", r"\.exe$")
    o.bek("virüs var demeli", o.kod == 1)


@sen
def gercek_antivirus(o):
    "EICAR: gerçek antivirüs kilidi (Defender açıksa)"
    m = ("X5O!P%@AP[4\\PZX54(P^)7CC)7}$" + "EICAR-STANDARD-ANTIVIRUS-TEST-FILE" + "!$H+H*").encode()
    for d in ("Ödevler", "Müzik", "Staj"):
        yaz(f"{o.f}\\{d}\\not.pdf")
        yaz(f"{o.f}\\{d}\\{d}.exe", m)
    h = k32.CreateFileW(w + o.f + "\\Staj\\Staj.exe", 0x80000000, 7, None, 3, 0, None)
    o.not_ = "Defender kilidi: %d" % ctypes.get_last_error() if h in (None, ctypes.c_void_p(-1).value) else "antivirüs kapalı"
    h not in (None, ctypes.c_void_p(-1).value) and k32.CloseHandle(ctypes.c_void_p(h))
    o.cal("temizle", o.f)
    o.bek("test dosyaları gitmeli", not any(var(f"{o.f}\\{d}\\{d}.exe") for d in ("Ödevler", "Müzik", "Staj")) or "kapalı" in o.not_)
    o.bek("belgeler durmalı", all(oku(f"{o.f}\\{d}\\not.pdf") == PDF for d in ("Ödevler", "Müzik", "Staj")))
    o.bek("hata olmamalı", o.sayi("hata") == "0")


@sen
def onedrive_ve_benzer_ad(o):
    'OneDrive\'a taşınmış masaüstü taranır; adı "ali" ile başlayan öteki kullanıcı karışmaz'
    u = o.p + "\\Users\\"
    yaz(u + "ali\\AppData\\Roaming\\MusaLLaT.exe", DAM)
    yaz(u + "ali\\OneDrive\\Masaüstü\\tez.pdf", PDF, 6)
    yaz(u + "ali\\OneDrive\\Masaüstü\\Masaüstü.exe", DAM)
    yaz(u + "ali2\\Documents\\özel.pdf", PDF, 6)
    yaz(u + "ali2\\AppData\\Roaming\\x.txt")
    reg(
        o.r + "\\HKU\\S-1-5-21-DENEME\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Explorer\\User Shell Folders",
        "Desktop",
        "%USERPROFILE%\\OneDrive\\Masaüstü",
        winreg.REG_EXPAND_SZ,
    )
    yaz(o.f + "\\a.pdf")
    o.cal("temizle", o.f)
    o.bek("OneDrive masaüstündeki virüs gitmeli", not var(u + "ali\\OneDrive\\Masaüstü\\Masaüstü.exe"))
    o.bek("gizli tez açılmalı", ozo(u + "ali\\OneDrive\\Masaüstü\\tez.pdf") & 6 == 0)
    o.bek("öteki kullanıcıya dokunulmamalı", ozo(u + "ali2\\Documents\\özel.pdf") & 6 == 6)


@sen
def masum_ayar_kaniti(o):
    "Flaşta virüs var, bilgisayarda yok: okulun koyduğu yasak kaldırılmaya kalkılmaz"
    yaz(o.f + "\\MusaLLaT.exe", DAM)
    reg(o.r + "\\HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System", "DisableTaskMgr", 1, winreg.REG_DWORD)
    l = o.liste()
    y = [x for x in l if x[0] == "Kayit" and "DisableTaskMgr" in x[3]]
    o.bek("ayar bilgi olarak, seçilmeden gösterilmeli", len(y) == 1 and y[0][1] == "Bilgi" and y[0][2] == "False")


@sen
def gizli_program_ve_autorun(o):
    'Gizli programlar "sizin dosyanız" diye açılmaz'
    yaz(o.f + "\\sistem.exe", MAS, 6)
    yaz(o.f + "\\yan.exe", MAS + b"q" * 50, 2)
    yaz(o.f + "\\autorun.inf", b"[autorun]\r\nopen=sistem.exe\r\n")
    yaz(o.f + "\\ders.pdf", PDF, 2)
    yaz(o.f + "\\gizli.vbs", b"'x", 6)
    l = {os.path.basename(x[3]): x for x in o.liste()}
    o.bek("autorun", l.get("autorun.inf", [0, 0, 0])[2] == "True")
    o.bek("autorun hedefi seçili virüs", l["sistem.exe"][:3] == ["VirusKopyasi", "Guclu", "True"])
    o.bek("öteki gizli program şüpheli", l["yan.exe"][:3] == ["VirusKopyasi", "Supheli", "False"])
    o.bek("virüslü bellekte gizli betik seçili", l["gizli.vbs"][:3] == ["Betik", "Guclu", "True"])
    o.bek("belge gizli öge", l["ders.pdf"][0] == "GizliOge" and l["ders.pdf"][2] == "True")


@sen
def ramnit_buyuk_program(o):
    "Ramnit bölümü 3 MB üstü programda ve kitaplıkta da görülür"

    def ram(b):
        i = b.index(b".rsrc\0\0\0")
        return b[:i] + b".rmnet\0\0" + b[i + 8 :]

    yaz(o.f + "\\Kurulum\\buyuk.exe", ram(MAS) + b"\0" * (4 << 20))
    yaz(o.f + "\\Kurulum\\ek.dll", ram(MAS))
    yaz(o.f + "\\Kurulum\\temiz.dll", MAS)
    l = {os.path.basename(x[3]): x for x in o.liste()}
    o.bek("büyük program", "buyuk.exe" in l and l["buyuk.exe"][0] == "RamnitExe")
    o.bek("kitaplık", "ek.dll" in l and l["ek.dll"][0] == "RamnitExe")
    o.bek("temiz kitaplık suçlanmamalı", "temiz.dll" not in l)


@sen
def tuhaf_adlar(o):
    "Görünmez harfli, sonu boşluk/nokta olan, çok uzun ve özel karakterli adlar"
    ad = [
        "a\u200eb",
        "c\u00adde",
        "f\ufeffg",
        "h\u202ei",
        "son boşluk ",
        "son nokta.",
        "%09%25 yüzde",
        "CON",
        "😀 emoji",
        "İIıi ŞşĞğ",
    ]
    uzun = o.f + "\\uzun\\" + "\\".join(["çok uzun klasör adı %02d " % i + "x" * 70 for i in range(5)])
    yer = [f"{o.f}\\{a}\\belge.pdf" for a in ad] + [uzun + "\\belge.pdf"] + [f"{o.f}\\{a}.pdf" for a in ad]
    for p in yer:
        yaz(p)
    for p in yer:
        oz(p, 6)
    for a in ad:
        oz(f"{o.f}\\{a}", 0x16)
    oz(uzun, 0x16)
    yaz(o.f + "\\MusaLLaT.exe", DAM)
    o.cal("temizle", o.f)
    kal = [p for p in yer if ozo(p) is None or ozo(p) & 6]
    o.bek("hepsi görünmeli: " + repr(kal[:3]), not kal)
    o.bek("hata yok", o.sayi("hata") == "0")
    o.cal("geri-al", o.oturum())
    o.bek("geri alınca yine gizli", all(ozo(p) & 6 == 6 for p in yer))
    o.bek("geri alma tamam", o.kod == 0)


@sen
def ayni_adli_dosyalar(o):
    "Adsız klasörden çıkarılan dosya var olanın üzerine yazılmaz"
    n = o.f + "\\\u00a0"
    yaz(o.f + "\\tez.pdf", b"%PDF-A eski" * 99)
    yaz(n + "\\tez.pdf", b"%PDF-B yeni" * 99)
    yaz(n + "\\Fotoğraf\\1.jpg", b"\xff\xd8" + b"1" * 3000)
    yaz(o.f + "\\Fotoğraf\\1.jpg", b"\xff\xd8" + b"2" * 3000)
    oz(n, 0x16)
    o.cal("temizle", o.f)
    t = [oku(x + "\\" + f) for x, _, fs in os.walk(o.f) for f in fs]
    o.bek("dört dosya da durmalı", len(t) == 4 and len(set(t)) == 4)
    o.cal("geri-al", o.oturum())
    o.bek("geri alma", o.kod == 0 and var(n + "\\tez.pdf") and oku(o.f + "\\tez.pdf").startswith(b"%PDF-A"))


@sen
def kullanilan_dosya(o):
    "Başka programın tuttuğu virüs dosyası: çökme yok, kaldığı söylenir"
    p = yaz(o.f + "\\MusaLLaT.exe", DAM)
    yaz(o.f + "\\Ders\\ders.pdf", PDF, 6)
    h = k32.CreateFileW(w + p, 0x80000000, 1, None, 3, 0, None)
    o.cal("temizle", o.f)
    k32.CloseHandle(ctypes.c_void_p(h))
    o.bek("kaldığı söylenmeli", o.kod == 1 and "KALAN VirusKopyasi" in o.cikti)
    # Yönetici, tutulan dosyayı bilgisayar açılırken silinmek üzere sıraya koyabilir; olağan kullanıcıda bu bir hatadır.
    o.bek("hata ya da açılışta silme yazılmalı", o.sayi("hata") != "0" or o.sayi("acilista") == "1")
    o.bek("gerisi yapılmalı", ozo(o.f + "\\Ders\\ders.pdf") & 6 == 0)
    o.cal("temizle", o.f)
    o.bek("bırakılınca temizlenmeli", o.kod == 0)


@sen
def yetkisiz_klasor(o):
    "Açılamayan klasör sayılır, tarama sürer"
    yaz(o.f + "\\Kapalı\\x.pdf")
    yaz(o.f + "\\Açık\\Açık.exe", DAM)
    kim = os.environ["USERNAME"]
    subprocess.run(["icacls", o.f + "\\Kapalı", "/deny", kim + ":(RX)"], capture_output=True)
    try:
        o.cal("tara", o.f)
        o.bek("virüs bulunmalı", o.kod == 1)
        o.bek("açılamayan sayılmalı", o.sayi("okunamayanklasor") == "1")
    finally:
        subprocess.run(["icacls", o.f + "\\Kapalı", "/remove:d", kim], capture_output=True)


@sen
def olmayan_yer(o):
    "Olmayan sürücü ve boş bellek"
    o.cal("tara", "Q:\\yok")
    o.bek("olmayan yer temiz sayılmamalı", o.kod == 4)
    o.cal("tara", o.f)
    o.bek("boş bellek temizdir", o.kod == 0)
    o.cal("tara")
    o.bek("yanlış kullanım", o.kod == 2)


@sen
def sonradan_degisen(o):
    "Temizlikten sonra kullanıcının değiştirdiği dosya geri alırken ezilmez"
    sayfa = ("<html>" + "yazı " * 900 + "</html>").encode()
    ek = b'\r\n<SCRIPT Language=VBScript><!--\r\nDropFileName = "svchost.exe"\r\nWriteData = "4D5A' + b"00" * 2000 + b'"\r\n//--></SCRIPT>'
    p = yaz(o.f + "\\a.html", sayfa + ek)
    q = yaz(o.f + "\\b.html", sayfa + ek)
    o.cal("temizle", o.f)
    o.bek("sayfalar özgün hâline dönmeli", oku(p) == sayfa and oku(q) == sayfa)
    open(w + q, "wb").write(b"<html>kullanici yeniden yazdi</html>")
    ot = o.oturum()
    o.cal("geri-al", ot)
    o.bek("virüslü sayfa kendiliğinden geri konmamalı", oku(p) == sayfa and o.kod == 0)
    os.remove(ot + "\\geri-alindi.txt")
    o.cal("geri-al", ot, "--virusler-de")
    o.bek("dokunulmayan geri dönmeli", oku(p) == sayfa + ek)
    o.bek("değiştirilen korunmalı", b"yeniden yazdi" in oku(q))
    o.bek("not düşülmeli", "NOT" in o.cikti)


@sen
def salt_okunur_hosts(o):
    "Salt okunur + gizli + sistem işaretli hosts; yabancı harfli notlar bozulmaz"
    h = o.p + "\\Windows\\System32\\drivers\\etc\\hosts"
    eski = (
        "# Yazıcı ağı ğüşiöç\r\n10.0.0.5 yazici\r\n".encode("cp1254")
        + b"127.0.0.1 www.avast.com\r\n127.0.0.1 update.microsoft.com\r\n127.0.0.1 kaspersky.com\r\n"
    )
    yaz(h, eski, 7)
    o.cal("temizle", o.f)
    y = oku(h)
    o.bek("satırlar gitmeli", b"avast" not in y and b"kaspersky" not in y)
    o.bek("kullanıcının satırı ve notu aynen kalmalı", y == "# Yazıcı ağı ğüşiöç\r\n10.0.0.5 yazici\r\n".encode("cp1254"))
    o.cal("geri-al", o.oturum())
    o.bek("birebir geri", oku(h) == eski and ozo(h) & 7 == 7)


@sen
def tek_antivirus_satiri(o):
    "Reklam engelleme listesindeki tek satır yüzünden hosts suçlanmaz"
    yaz(o.p + "\\Windows\\System32\\drivers\\etc\\hosts", b"0.0.0.0 ads.example.com\r\n127.0.0.1 www.avast.com\r\n")
    l = o.liste()
    y = [x for x in l if x[0] == "Hosts"]
    o.bek("anılmalı ama seçilmemeli", len(y) == 1 and y[0][2] == "False")


@sen
def durdurulan_temizlik(o):
    'Durdur: yarım kalır, "bitti" denmez, sonra tamamlanabilir ve geri alınabilir'
    for i in range(1500):
        yaz(f"{o.f}\\K{i % 30}\\b{i}.pdf", b"%PDF" + str(i).encode() * 9, 6)
    o.cal("temizle", o.f, "--kes", "700")
    o.bek("iptal görünmeli", o.sayi("iptal") == "True" and o.kod == 4)
    ot = o.oturum()
    yari = sum(ozo(f"{o.f}\\K{i % 30}\\b{i}.pdf") & 6 == 0 for i in range(1500))
    o.not_ = "%d/1500 açılmışken durdu" % yari
    o.cal("temizle", o.f)
    o.bek("kalanı tamamlanmalı", all(ozo(f"{o.f}\\K{i % 30}\\b{i}.pdf") & 6 == 0 for i in range(1500)))
    ot2 = o.oturum()
    o.cal("geri-al", ot2)
    a = o.kod
    o.cal("geri-al", ot)
    o.bek(
        "iki oturum da geri alınmalı",
        a == 0 and o.kod == 0 and all(ozo(f"{o.f}\\K{i % 30}\\b{i}.pdf") & 6 == 6 for i in range(1500)),
    )


@sen
def temiz_bellekte_gizli_betik(o):
    "Virüs izi yokken gizli betik seçilmez"
    yaz(o.f + "\\araç.vbs", b"'x", 2)
    l = o.liste()
    o.bek("şüpheli", len(l) == 1 and l[0][:3] == ["Betik", "Supheli", "False"])


@sen
def yerine_konan_klasor(o):
    "Gizlenmiş klasörün yerine geçen, imzası bilinmeyen tek program"
    yaz(o.f + "\\Resimler\\1.pdf")
    oz(o.f + "\\Resimler", 0x16)
    yaz(o.f + "\\Resimler.exe", KUM + b"z" * 77)
    l = {os.path.basename(x[3]): x for x in o.liste()}
    o.bek("seçili virüs", l.get("Resimler.exe", [0, 0, 0])[2] == "True")
    o.bek("klasör açılacak", l.get("Resimler", [0, 0, 0])[2] == "True")


@sen
def salt_okunur_belgeler(o):
    "Virüslü bellekte salt okunur belge ayrıca gösterilir, seçilmez"
    yaz(o.f + "\\MusaLLaT.exe", DAM)
    yaz(o.f + "\\s.pdf", PDF, 1)
    l = {os.path.basename(x[3]): x for x in o.liste()}
    o.bek("bilgi", l.get("s.pdf", [0, 0, 0])[:3] == ["SaltOkunur", "Bilgi", "False"])


def lnk(arg, hedef, simge="%SystemRoot%\\system32\\shell32.dll", no=3, dolgu=0):
    h = bytearray(0x4C)
    struct.pack_into("<I", h, 0, 0x4C)
    h[4:20] = bytes.fromhex("0114020000000000C000000000000046")
    struct.pack_into("<I", h, 0x14, 0x8 | 0x20 | 0x40 | 0x80)
    struct.pack_into("<i", h, 0x38, no)
    s = lambda x: struct.pack("<H", len(x)) + x.encode("utf-16le")
    return bytes(h) + s(hedef) + s(arg) + s(simge) + b"\0\0\0\0" + b"\0" * dolgu


RAM = b'<SCRIPT Language=VBScript><!--\r\nDropFileName = "svchost.exe"\r\nWriteData = "4D5A' + b"00" * 2500 + b'"\r\n//--></SCRIPT>'


def adli(o, **kw):
    return {os.path.basename(x[3]): x for x in o.liste(**kw)}


@sen
def kapali_klasorde_virus(o):
    'Bellekte açılamayan klasör varken "temiz" denmez'
    yaz(o.f + "\\x.pdf")
    yaz(o.f + "\\Kapalı\\Kapalı.exe", DAM)
    kim = os.environ["USERNAME"]
    subprocess.run(["icacls", o.f + "\\Kapalı", "/deny", kim + ":(RX)"], capture_output=True)
    try:
        o.cal("tara", o.f)
        o.bek("eksik demeli", o.kod == 4 and o.sayi("eksiksiz") == "False" and o.sayi("kapali") == "1")
    finally:
        subprocess.run(["icacls", o.f + "\\Kapalı", "/remove:d", kim], capture_output=True)
    yaz(o.f + "\\System Volume Information\\x")
    subprocess.run(["icacls", o.f + "\\System Volume Information", "/deny", kim + ":(RX)"], capture_output=True)
    os.remove(w + o.f + "\\Kapalı\\Kapalı.exe")
    try:
        o.cal("tara", o.f)
        o.bek("Windows'un kapalı klasörü engel sayılmamalı", o.kod == 0)
    finally:
        subprocess.run(["icacls", o.f + "\\System Volume Information", "/remove:d", kim], capture_output=True)


@sen
def baglantili_dosya_ezilmez(o):
    "Temizlenen sayfa başka bir dosyaya sabit bağlantıysa o dosyanın içine yazılmaz"
    s = b"<html>" + b"x " * 900 + b"</html>"
    asil = yaz(o.k + "\\program.cfg", s + RAM)
    os.link(asil, o.f + "\\a.html")
    o.cal("temizle", o.f)
    o.bek("sayfa temizlenmeli", oku(o.f + "\\a.html") == s)
    o.bek("bağlı dosya aynen kalmalı", oku(asil) == s + RAM)
    o.bek("geçici dosya kalmamalı", not [x for x in os.listdir(o.f) if x.endswith(".gecici")])


@sen
def gizli_verili_program(o):
    "Kendi verisini gizli tutan masum program seçilmez"
    yaz(o.f + "\\Muhasebe\\Program.exe", MAS)
    yaz(o.f + "\\Muhasebe\\Program.mdb", b"\0\1\0\0Standard Jet DB" + b"v" * 5000, 2)
    yaz(o.f + "\\Stok\\Stok2.exe", MAS + b"1")
    yaz(o.f + "\\Stok\\Stok2.dll", b"MZ")
    yaz(o.f + "\\Stok\\Stok2.mdb", b"\0\1\0\0Standard Jet DB" + b"v" * 5000, 2)
    l = adli(o)
    o.bek("en çok şüpheli", l.get("Program.exe", [0, "Supheli", "False"])[1:3] == ["Supheli", "False"])
    o.bek("eşlikçisi olan hiç anılmamalı", "Stok2.exe" not in l)


@sen
def cift_bulasmis_sayfa(o):
    "İki kez bulaşmış ve arada düzenlenmiş sayfada kullanıcının yazdığı hiçbir şey gitmez"
    a = b"<html><body>" + "birinci bölüm ğüş ".encode() * 200
    b = b"\r\n<p>" + "sonradan eklenen bölüm ".encode() * 200 + b"</p>\r\n"
    c = b"<p>" + b"son " * 300 + b"</p></html>\r\n"
    p = yaz(o.f + "\\a.html", a + b"\r\n" + RAM + b + RAM)
    q = yaz(o.f + "\\b.html", a + RAM.replace(b"00" * 2500, b"00" * 40000) + c)
    m = yaz(o.f + "\\masum.html", a + b'<script>var x="WriteData";</script>' + c)
    o.cal("temizle", o.f)
    o.bek("iki parça da çıkmalı, ara kalmalı", oku(p) == a + b.rstrip(b"\r\n") or oku(p) == a + b[:-2])
    o.bek("ortadaki parça çıkmalı", oku(q) == a + c)
    o.bek("masum sayfaya dokunulmamalı", b"var x" in oku(m))
    o.bek("doğrulandı", o.kod == 0)


@sen
def adsiz_klasorde_gizli_program(o):
    "Seçilmemiş gizli program belgelerin arasına görünür çıkarılmaz ve unutulmaz"
    n = o.f + "\\\u00a0"
    yaz(n + "\\tez.pdf")
    yaz(n + "\\acil.vbs", b"'x", 6)
    yaz(n + "\\sistem.exe", MAS, 6)
    oz(n, 0x16)
    o.cal("temizle", o.f)
    o.bek("belge görünür", var(o.f + "\\tez.pdf") and ozo(o.f + "\\tez.pdf") & 6 == 0)
    o.bek("programlar gizli kalmalı", all(ozo(o.f + "\\" + x) & 6 == 6 for x in ("acil.vbs", "sistem.exe")))
    l = adli(o)
    o.bek(
        "yeniden taramada anılmalı",
        {"acil.vbs", "sistem.exe"} <= set(l) and all(l[x][1] == "Supheli" for x in ("acil.vbs", "sistem.exe")),
    )


@sen
def acilista_silinecek(o):
    "Açılışta silinmek üzere sıraya konmuş kesin virüs geri alınca kurtulmaz; tek tek geri konan dosya da sonra silinmez"
    v = yaz(o.f + "\\MusaLLaT.exe", DAM)
    o.cal("temizle", o.f)
    ot = o.oturum()
    g = ot + "\\gunluk.tsv"
    s = open(w + g, encoding="utf-8").read()
    open(w + g, "w", encoding="utf-8", newline="").write(s.replace("KARANTINA\t", "ACILISTA\t"))
    sm = o.r + "\\HKLM\\SYSTEM\\CurrentControlSet\\Control\\Session Manager"
    reg(sm, "PendingFileRenameOperations", ["\\??\\C:\\baska.tmp", "", "\\??\\" + v, ""], winreg.REG_MULTI_SZ)

    def bekleyen():
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, sm) as h:
                return [x for x in winreg.QueryValueEx(h, "PendingFileRenameOperations")[0] if x]
        except OSError:
            return []

    o.cal("geri-al", ot)
    o.bek("silme sırada kalmalı: %r" % bekleyen(), any(x.endswith("MusaLLaT.exe") for x in bekleyen()))
    o.cal("geri-koy", ot, v)
    o.bek("yerine konmalı", var(v))
    o.bek(
        "sıradan çıkmalı, başkasınınki durmalı: %r" % bekleyen(),
        not any(x.endswith("MusaLLaT.exe") for x in bekleyen()) and any("baska" in x for x in bekleyen()),
    )


@sen
def autorun_kaliplari(o):
    "Yükü ilk sözcükte olmayan ve iki baytlı yazılmış autorun.inf"
    y = "RECYCLER\\S-5-3-42-2819952290-8240758988-879315005-3665\\jwgkvsq.vmx"
    d = yaz(o.f + "\\" + y, MAS, 6)
    yaz(
        o.f + "\\autorun.inf",
        ("[autorun]\r\naction=Open folder to view files\r\nshellexecute=rundll32.exe .\\" + y + ",ahaezedrn\r\n").encode(),
        6,
    )
    yaz(o.f + "\\a.pdf")
    l = adli(o)
    o.bek(
        "yük ve autorun seçili",
        all(l.get(x, [0, 0, 0])[2] == "True" for x in ("autorun.inf", "jwgkvsq.vmx")) and l["jwgkvsq.vmx"][0] == "VirusKopyasi",
    )
    sil(o.f)
    os.makedirs(o.f)
    yaz(o.f + "\\autorun.inf", b"[autorun]\r\nopen=wscript.exe gizli.vbs\r\n")
    yaz(o.f + "\\gizli.vbs", b"'x", 6)
    l = adli(o)
    o.bek("betik", l.get("autorun.inf", [0, 0, 0])[2] == "True" and l.get("gizli.vbs", [0, 0, 0])[:3] == ["Betik", "Guclu", "True"])
    sil(o.f)
    os.makedirs(o.f)
    yaz(o.f + "\\autorun.inf", "\ufeff[autorun]\r\nopen=MusaLLaT.exe\r\n".encode("utf-16le"))
    l = adli(o)
    o.bek("iki baytlı yazı", l.get("autorun.inf", [0, 0, 0])[2] == "True")
    sil(o.f)
    os.makedirs(o.f)
    yaz(o.f + "\\autorun.inf", b"[autorun]\r\nopen=setup.exe /s\r\nicon=setup.exe,0\r\nlabel=Surucu CD\r\n")
    yaz(o.f + "\\setup.exe", MAS)
    l = adli(o)
    o.bek("olağan kurulum belleği suçlanmamalı", not l)


@sen
def sisirilmis_dosyalar(o):
    "Boyu şişirilmiş kısayol ve virüs kopyası gözden kaçmaz"
    yaz(o.f + "\\Belgeler.lnk", lnk("/c start gizli.vbs & explorer Belgeler", "C:\\Windows\\System32\\cmd.exe", dolgu=300 * 1024))
    yaz(o.f + "\\MusaLLaT.exe", MAS + b"\0" * (4 << 20))
    yaz(o.f + "\\Tatil\\Tatil.exe", DAM + b"\0" * (4 << 20))
    l = adli(o)
    o.bek(
        "hepsi seçili: %r" % sorted(l),
        all(l.get(x, [0, 0, 0])[2] == "True" for x in ("Belgeler.lnk", "MusaLLaT.exe", "Tatil.exe")),
    )
    o.cal("temizle", o.f)
    o.bek("temizlenmeli", o.kod == 0 and o.sayi("hata") == "0")


@sen
def uzun_argumanli_kisayol(o):
    "Altmış bin harflik argüman taramayı kilitlemez"
    yaz(o.f + "\\a.lnk", lnk("x" * 60000, "C:\\Windows\\System32\\cmd.exe"))
    yaz(o.f + "\\b.lnk", lnk("/c " + "a.b" * 20000, "C:\\Windows\\System32\\cmd.exe"))
    t = time.time()
    o.cal("tara", o.f)
    o.not_ = "%.1f sn" % (time.time() - t)
    o.bek("beş saniyeyi aşmamalı", time.time() - t < 5)


@sen
def ayni_oynatici(o):
    "Aynı oynatıcıyla yapılmış üç ders programı seçilmez; iç içe klasörlere giren bilinmeyen solucan seçilir"
    for d in ("5. Sınıf Matematik", "6. Sınıf Matematik", "7. Sınıf Matematik"):
        yaz(f"{o.f}\\Kitaplar\\{d}\\{d}.exe", MAS)
        yaz(f"{o.f}\\Kitaplar\\{d}\\data\\sayfa1.swf", b"FWS")
        yaz(f"{o.f}\\Kitaplar\\{d}\\oku.txt", b"x")
    l = o.liste()
    o.bek("seçilmemeli", len(l) == 3 and all(x[1:3] == ["Supheli", "False"] for x in l))
    sil(o.f)
    os.makedirs(o.f)
    for d in ("Tatil", "Tatil\\Kapadokya", "Müzik"):
        yaz(f"{o.f}\\{d}\\not.pdf")
        yaz(f"{o.f}\\{d}\\{d.split(chr(92))[-1]}.exe", KUM)
    l = o.liste()
    o.bek("solucan seçilmeli", len(l) == 3 and all(x[1:3] == ["Guclu", "True"] for x in l))


@sen
def reklam_engelleme_listesi(o):
    "Antivirüslerin ölçüm adreslerini kapatan liste virüs kanıtı sayılmaz; kişinin kendi kapattığı ayarlar seçilmez"
    yaz(
        o.p + "\\Windows\\System32\\drivers\\etc\\hosts",
        b"0.0.0.0 ads.example.com\r\n0.0.0.0 metrics.mcafee.com\r\n0.0.0.0 om.symantec.com\r\n0.0.0.0 v7event.stats.avast.com\r\n0.0.0.0 smetrics.norton.com\r\n",
    )
    reg(o.r + "\\HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System", "EnableLUA", 0, winreg.REG_DWORD)
    reg(o.r + "\\HKLM\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore", "DisableSR", 1, winreg.REG_DWORD)
    l = o.liste()
    o.bek("hiçbir şey seçilmemeli: %r" % [x[3] for x in l if x[2] == "True"], not [x for x in l if x[2] == "True"])
    o.bek("hosts anılmamalı", not [x for x in l if x[0] == "Hosts"])


@sen
def windowsun_kendi_duzenleri(o):
    "Eski Windows'un çöp klasörü ve Evrak Çantası olduğu gibi kalır"
    yaz(o.f + "\\RECYCLED\\Dc1.doc", b"\xd0\xcf\x11\xe0" + b"silinmis" * 700)
    yaz(o.f + "\\RECYCLED\\INFO2", b"x" * 800, 2)
    yaz(o.f + "\\RECYCLED\\desktop.ini", b"[.ShellClassInfo]\r\nCLSID={645FF040-5081-101B-9F08-00AA002F954E}\r\n", 6)
    oz(o.f + "\\RECYCLED", 0x16)
    yaz(o.f + "\\Evrak Çantası\\rapor.docx", b"PK\3\4" + b"x" * 100)
    yaz(
        o.f + "\\Evrak Çantası\\desktop.ini",
        b"[.ShellClassInfo]\r\nCLSID={85BBD920-42A0-1069-A2E4-08002B30309D}\r\nConfirmFileOp=0\r\n",
        6,
    )
    l = o.liste()
    o.bek("seçilen olmamalı: %r" % [x[3] for x in l], not [x for x in l if x[2] == "True"])


@sen
def uzun_yolda_imza(o):
    "İmzalı program 260 karakteri aşan yolda da imzalı sayılır"
    ad = [
        y
        for y in glob.glob(r"C:\Program Files (x86)\Microsoft\Edge\Application\*.exe") + glob.glob(r"C:\Program Files\Git\*.exe")
        if os.path.getsize(y) < 3 << 20
    ]
    if not ad:
        o.not_ = "bu bilgisayarda örnek yok"
        return
    b = open(ad[0], "rb").read()
    u = o.f + "\\" + "\\".join("uzun klasör adı %d " % i + "y" * 60 for i in range(3))
    o.not_ = os.path.basename(ad[0])
    for k in (o.f + "\\Kısa", u):
        yaz(k + "\\Kur.exe", b)
        yaz(k + "\\Kur.docx", b"PK", 2)
        yaz(k + "\\MusaLLaT.exe", b)
    l = [x for x in o.liste() if x[3].endswith(".exe")]
    o.bek("hiçbiri suçlanmamalı: %r" % [x[3][-40:] for x in l], not l)


def harf_tak(klasor):
    """Klasörü boş bir sürücü harfine bağlar: takılıp çekilen bellek gibi davranır."""
    for h in "RSTUVWXYZPQ":
        if (
            not (k32.GetLogicalDrives() >> (ord(h) - 65)) & 1
            and subprocess.run(["subst", h + ":", klasor], capture_output=True).returncode == 0
        ):
            return h


def harf_cek(h):
    subprocess.run(["subst", h + ":", "/d"], capture_output=True)


@sen
def isin_ortasinda_cekilen_bellek(o):
    "Temizlik sürerken bellek çekilir: durur, söyler; yeniden takılınca tamamlanır"
    n = 9000
    yer = [f"{o.f}\\K{i // 60}\\b{i}.pdf" for i in range(n)]
    for i, p in enumerate(yer):
        yaz(p, b"%PDF" + str(i).encode() * 5, 6)
    h = harf_tak(o.f)
    c = subprocess.Popen(
        [C, "temizle", h + ":\\", "--flas", "--deneme", o.p, o.r],
        stdout=subprocess.PIPE,
        stderr=subprocess.STDOUT,
        stdin=subprocess.DEVNULL,
    )
    t = time.time()
    g = o.p + "\\_karantina\\Oturumlar"
    while c.poll() is None and time.time() - t < 30:
        try:
            if any(os.path.getsize(g + "\\" + x + "\\gunluk.tsv") > 60000 for x in os.listdir(g)):
                break
        except OSError:
            pass
        time.sleep(0.005)
    harf_cek(h)
    o.cikti = c.communicate(timeout=40)[0].decode("utf-8", "replace")
    acik = sum(ozo(p) & 6 == 0 for p in yer)
    o.not_ = "%d/%d açılmışken çekildi" % (acik, n)
    ot = o.oturum()
    o.bek("ortada çekilmiş olmalı", 0 < acik < n)
    o.bek("söylemeli", "çıkarıldı" in o.cikti and c.returncode == 4)
    k32.DefineDosDeviceW
    subprocess.run(["subst", h + ":", o.f], capture_output=True)
    try:
        o.cal("temizle", h + ":\\")
        o.bek("tamamlanmalı", o.kod == 0 and all(ozo(p) & 6 == 0 for p in yer))
        ot2 = o.oturum()
        o.cal("geri-al", ot2)
        a = o.kod
        o.cal("geri-al", ot)
        o.bek("iki oturum da geri alınmalı", a == 0 and o.kod == 0 and all(ozo(p) & 6 == 6 for p in yer))
    finally:
        harf_cek(h)


@sen
def baska_bellek_takili(o):
    "Aynı harfte başka bir bellek varken geri alma ona dokunmaz"
    for i in range(5):
        yaz(f"{o.f}\\b{i}.pdf", PDF, 6)
    yaz(o.f + "\\MusaLLaT.exe", DAM)
    h = harf_tak(o.f)
    try:
        o.cal("temizle", h + ":\\", "--asi")
        ot = o.oturum()
        g = ot + "\\gunluk.tsv"
        s = open(w + g, encoding="utf-8").read()
        m = re.search("^BIRIM\t" + h + "\t(\\w+)", s, re.M)
        open(w + g, "w", encoding="utf-8", newline="").write(s.replace("BIRIM\t" + h + "\t" + m.group(1), "BIRIM\t" + h + "\tDEADBEEF"))
        o.cal("geri-al", ot)
        o.bek("takılı değil demeli", "TAKILI DEGIL" in o.cikti and o.kod == 3)
        o.bek("dosyalara dokunulmamalı", all(ozo(f"{o.f}\\b{i}.pdf") & 6 == 0 for i in range(5)) and var(o.f + "\\MusaLLaT.exe"))
        o.bek("oturum bitti sayılmamalı", not os.path.exists(ot + "\\geri-alindi.txt"))
        open(w + g, "w", encoding="utf-8", newline="").write(s)
        o.cal("geri-al", ot)
        o.bek(
            "doğru bellekte geri alınmalı",
            o.kod == 0 and all(ozo(f"{o.f}\\b{i}.pdf") & 6 == 6 for i in range(5)) and not var(o.f + "\\MusaLLaT.exe"),
        )
    finally:
        harf_cek(h)


@sen
def usb_kutusunda_windows(o):
    "USB kutusuyla takılan başka bilgisayarın diski flaş sayılmaz: Windows'un kendi gizlileri açılmaz"
    for p in (
        "\\Windows\\System32\\config\\SYSTEM",
        "\\ProgramData\\a\\b.dat",
        "\\Users\\veli\\AppData\\Local\\x.pdf",
        "\\Users\\veli\\NTUSER.DAT",
    ):
        yaz(o.f + p, b"x" * 100, 6)
    oz(o.f + "\\ProgramData", 0x12)
    oz(o.f + "\\Users\\veli\\AppData", 0x12)
    yaz(o.f + "\\Users\\veli\\Documents\\tez.pdf", PDF, 6)
    yaz(o.f + "\\Users\\veli\\AppData\\Roaming\\MusaLLaT.exe", DAM)
    h = harf_tak(o.f)
    try:
        l = o.liste(h + ":\\")
        sec = sorted(x[3][3:] for x in l if x[2] == "True")
        o.bek(
            "yalnız virüs ve gizli tez: " + repr(sec),
            sec == ["Users\\veli\\AppData\\Roaming\\MusaLLaT.exe", "Users\\veli\\Documents\\tez.pdf"],
        )
    finally:
        harf_cek(h)


@sen
def tasinan_klasorden_tek_geri(o):
    "Karantinadaki dosya, klasörü sonradan taşındıysa yeni yerine konur"
    n = o.f + "\\\u00a0"
    yaz(n + "\\Tez\\tez.pdf")
    yaz(n + "\\Tez\\Tez.exe", DAM)
    oz(n, 0x16)
    o.cal("temizle", o.f)
    ot = o.oturum()
    o.bek("önce karantinada", not var(o.f + "\\Tez\\Tez.exe") and var(o.f + "\\Tez\\tez.pdf"))
    o.cal("geri-koy", ot, n + "\\Tez\\Tez.exe")
    o.bek("yeni yerine: " + o.cikti[:200], var(o.f + "\\Tez\\Tez.exe") and not var(n))


class HarfSirasi:
    """Sürücü harfi takıp çeken senaryolar, aynı anda çalışan başka koşularla da çakışmasın: harfi sırayla kullanırlar."""

    def __enter__(s):
        s.f = open(os.path.join(tempfile.gettempdir(), "musallat-harf.kilit"), "a+b")
        son = time.time() + 100
        while True:
            try:
                s.f.seek(0)
                msvcrt.locking(s.f.fileno(), msvcrt.LK_NBLCK, 1)
                return s
            except OSError:
                if time.time() > son:
                    raise
                time.sleep(0.05)

    def __exit__(s, *a):
        s.f.seek(0)
        msvcrt.locking(s.f.fileno(), msvcrt.LK_UNLCK, 1)
        s.f.close()


def kos(ad):
    o = O(ad)
    o.not_ = ""
    o.cikti = ""
    t = time.time()
    try:
        if "harf_tak" in S[ad].__code__.co_names:
            with HarfSirasi():
                S[ad](o)
        else:
            S[ad](o)
    except Exception as e:
        o.h.append("SINAMA HATASI " + repr(e)[:300] + " | " + o.__dict__.get("cikti", "")[:400])
    return ad, o, time.time() - t


def kayitsil(k):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, k, 0, winreg.KEY_ALL_ACCESS) as h:
            while True:
                try:
                    kayitsil(k + "\\" + winreg.EnumKey(h, 0))
                except OSError:
                    break
        winreg.DeleteKey(winreg.HKEY_CURRENT_USER, k)
    except FileNotFoundError:
        pass


kayitsil(KOK)
os.makedirs(K, exist_ok=True)
kotu = 0
with cf.ThreadPoolExecutor(6) as x:
    for ad, o, t in x.map(kos, [a for a in S if SEC in a]):
        kotu += bool(o.h)
        print("%-7s %-26s %s%s" % ("KALDI" if o.h else "gecti", ad, S[ad].__doc__, ("  [" + o.not_ + "]") if o.not_ else ""))
        for h in o.h:
            print("          -", h)
        if o.h:
            print("          " + o.cikti[:900].replace("\n", "\n          "))
print("SENARYO", "GECTI" if not kotu else "%d KALDI" % kotu)
sys.exit(bool(kotu))

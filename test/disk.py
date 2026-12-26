"""Gerçek Windows dosya sistemlerinde sınama: Windows'un kendi biçimlediği sanal diskler takılır, çekilir, kurtarılır.

Kullanım: python disk.py <çalışma klasörü> <musallat-komut.exe> <damgalı taklit.exe>

Yönetici ister. Yalnız kendi oluşturduğu sanal disklere yazar: her biçimlemeden önce sürücünün etiketine ve boyuna bakar.
"""

import csv
import ctypes
import hashlib
import json
import os
import random
import re
import subprocess
import sys
import time
import uuid

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import imaj

K, KOMUT, TAKLIT = (os.path.abspath(x) for x in sys.argv[1:4])
SAHTE, KAYIT = K + "\\PC", "Software\\MusallatDeneme8"
ORTAM = {**os.environ, "__COMPAT_LAYER": "RunAsInvoker"}
k32 = ctypes.windll.kernel32
k32.GetFileAttributesW.restype = ctypes.c_uint32
k32.CreateFileW.restype = ctypes.c_void_p
GIZLI_SISTEM = 6
COK = 16000  # çekilme denemesindeki gizli belge sayısı
rastgele = random.Random(3)
kotu = []


def bek(ne, kosul, ek=""):
    print("%-6s %s" % ("geçti" if kosul else "KALDI", ne), flush=True)
    if not kosul:
        kotu.append(ne)
        print("       " + str(ek).strip()[:1800].replace("\n", "\n       "), flush=True)


def ozet(b):
    return hashlib.sha256(b).hexdigest()


def ps(betik):
    # PowerShell 7 içinden çağrılınca onun modül yolu Windows PowerShell'i şaşırtır.
    ortam = {a: v for a, v in os.environ.items() if a.upper() != "PSMODULEPATH"}
    r = subprocess.run(
        ["powershell.exe", "-NoProfile", "-Command", "[Console]::OutputEncoding=[Text.Encoding]::UTF8; " + betik],
        capture_output=True,
        stdin=subprocess.DEVNULL,
        timeout=180,
        env=ortam,
    )
    return r.stdout.decode("utf-8", "replace").strip() + r.stderr.decode("utf-8", "replace").strip()


def musallat(*a, sahte=True, sure=300):
    c = [KOMUT, *a] + (["--deneme", SAHTE, KAYIT] if sahte else [])
    r = subprocess.run(c, capture_output=True, stdin=subprocess.DEVNULL, timeout=sure, env=ORTAM)
    return r.returncode, r.stdout.decode("utf-8", "replace") + r.stderr.decode("utf-8", "replace")


def diskpart(*satir):
    p = K + "\\diskpart.txt"
    open(p, "w", encoding="ascii").write("\n".join(satir))
    r = subprocess.run(["diskpart", "/s", p], capture_output=True, stdin=subprocess.DEVNULL, timeout=180)
    cikti = r.stdout.decode("cp857", "replace").strip()
    # Server 2022'de diskpart "successfully detached" yazdıktan sonra da hata koduyla kapanabiliyor; son iletisi esas alınır.
    if r.returncode and not re.search("success|başarı", cikti[cikti.rfind("\n") + 1 :]):
        raise RuntimeError(f"diskpart ({r.returncode}): " + " ; ".join(satir) + "\n" + cikti[-600:])


def bos_harf():
    for h in "RSTUVWX":
        if not k32.GetLogicalDrives() >> (ord(h) - 65) & 1:
            return h
    raise RuntimeError("boş sürücü harfi kalmadı")


class SanalDepo(ctypes.Structure):
    """VIRTUAL_STORAGE_TYPE: Microsoft'un VHD biçimi."""

    _fields_ = [("tur", ctypes.c_uint32), ("ureten", ctypes.c_byte * 16)]


def aniden_cek(yol):
    """Belleği elle çeker gibi, beklemeden ayırır. diskpart bir saniye sürdüğü için temizlik o arada bitebiliyor."""
    v, h = ctypes.WinDLL("virtdisk"), ctypes.c_void_p()
    vhd = SanalDepo(2, (ctypes.c_byte * 16).from_buffer_copy(uuid.UUID("ec984aec-a0f9-47e9-901f-71415a66345b").bytes_le))
    ayirma_izni = 0x40000
    kod = v.OpenVirtualDisk(ctypes.byref(vhd), ctypes.c_wchar_p(yol), ayirma_izni, 0, None, ctypes.byref(h)) or v.DetachVirtualDisk(h, 0, 0)
    k32.CloseHandle(h)
    if kod:
        raise RuntimeError(f"sanal disk ayrılamadı: {kod}")


def diske_yaz(harf):
    """Windows'un bellekte beklettiği değişiklikleri diske indirir. Gerçek flaşta zaten bekletmez."""
    yazma, paylasim, var_olan = 0x40000000, 3, 3
    h = k32.CreateFileW(rf"\\.\{harf}:", yazma, paylasim, None, var_olan, 0, None)
    k32.FlushFileBuffers(ctypes.c_void_p(h))
    k32.CloseHandle(ctypes.c_void_p(h))


class Disk:
    """Bir sanal disk: oluşturulur, biçimlenir, çekilir, yeniden takılır."""

    def __init__(s, ad, mb, dosya_sistemi):
        s.ad, s.yol, s.h = ad, f"{K}\\{ad}.vhd", bos_harf()
        diskpart(
            f'create vdisk file="{s.yol}" maximum={mb} type=fixed',
            f'select vdisk file="{s.yol}"',
            "attach vdisk",
            "create partition primary",
            f"format fs={dosya_sistemi} label=DENEME quick",
            f"assign letter={s.h}",
        )
        s.bizim()

    def bizim(s):
        """Biçimlenecek sürücü gerçekten bu denemenin sanal diski mi?"""
        ad, sistem = ctypes.create_unicode_buffer(64), ctypes.create_unicode_buffer(64)
        toplam = ctypes.c_ulonglong()
        k32.GetVolumeInformationW(s.h + ":\\", ad, 64, None, None, None, sistem, 64)
        k32.GetDiskFreeSpaceExW(s.h + ":\\", None, ctypes.byref(toplam), None)
        assert ad.value in ("DENEME", "BASKA") and toplam.value < 200 << 20, f"{s.h}: deneme diski değil"

    def bicimle(s, dosya_sistemi, etiket="DENEME"):
        s.bizim()
        diskpart(f"select volume {s.h}", f"format fs={dosya_sistemi} label={etiket} quick")

    def cek(s):
        diskpart(f'select vdisk file="{s.yol}"', "detach vdisk")

    def tak(s, harf, salt_okunur=False):
        diskpart(f'select vdisk file="{s.yol}"', "attach vdisk" + (" readonly" if salt_okunur else ""))
        for _ in range(60):
            h = ps(f"(Get-DiskImage '{s.yol}' | Get-Disk | Get-Partition | Where-Object DriveLetter).DriveLetter")[:1]
            if h.isalpha():
                break
            ps(
                f"Get-DiskImage '{s.yol}' | Get-Disk | Get-Partition | Where-Object Type -ne 'Reserved' | Set-Partition -NewDriveLetter {harf}"
            )
            time.sleep(0.2)
        if h != harf and not salt_okunur:
            diskpart(f"select volume {h}", f"remove letter={h}", f"assign letter={harf}")
            h = harf
        s.h = h


# ------------------------------------------------------------------ dosyalar


def yaz(p, b):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    with open(p, "wb") as f:
        f.write(b)
        f.flush()
        os.fsync(f.fileno())


def doldur(d, parcali):
    """Belgeleri yazar, bir bölümünü Windows'un kendi silme işleviyle siler. {yol: özet} döndürür: (silinenler, hepsi)"""
    kok, hepsi = d.h + ":\\", {}

    def koy(yol, b):
        yaz(kok + yol, b)
        hepsi[yol] = ozet(b)

    for ad, b in imaj.belgeler().items():
        for yol in ("Ödevler\\" + ad, "Silinen Klasör\\Alt Klasör\\" + ad.replace("Tez", "Rapor").replace("Düğün", "Gezi"), "duran " + ad):
            koy(yol, ("Bu dosya: " + yol).encode() if ad.endswith(".txt") else b)
    # Yer ayrılıp yazılmamış bölüme diskteki eski artıklar karışmamalı.
    artik = bytes(rastgele.getrandbits(8) for _ in range(1 << 20))
    yaz(kok + "artik.bin", artik * 12)
    os.remove(kok + "artik.bin")
    p = kok + "Ödevler\\yarım yazılmış.dat"
    with open(p, "wb") as f:
        f.write(artik[:100000])
        f.truncate(300000)
    hepsi["Ödevler\\yarım yazılmış.dat"] = ozet(open(p, "rb").read())
    if parcali:  # yer bilgisi tek kayda sığmayan, binden çok parçalı iki dosya
        ad = ["Ödevler\\çok parçalı %d.dat" % i for i in (0, 1)]
        f = [os.open(kok + a, os.O_WRONLY | os.O_CREAT | os.O_BINARY) for a in ad]
        for i in range(1100):
            for j in (0, 1):
                os.write(f[j], artik[(i * 7 + j * 13) % 1000 * 1000 :][:8192])
                os.fsync(f[j])
        for q in f:
            os.close(q)
        for a in ad:
            hepsi[a] = ozet(open(kok + a, "rb").read())
    sil = [y for y in hepsi if not y.startswith("duran")]
    for y in sil:
        os.remove(kok + y)
    os.rmdir(kok + "Silinen Klasör\\Alt Klasör")
    os.rmdir(kok + "Silinen Klasör")
    ps(f"Write-VolumeCache {d.h}")
    return {y: hepsi[y] for y in sil}, set(hepsi.values())


def gelenler(cikan):
    """Kurtarılan dosyalar: {özet: [yol]} ve listedeki satırlar."""
    var = {}
    for x, _, fs in os.walk(cikan):
        for f in fs:
            if not f.startswith("Kurtarma Listesi"):
                var.setdefault(ozet(open(f"{x}\\{f}", "rb").read()), []).append(f"{x}\\{f}"[len(cikan) + 1 :])
    return var, list(csv.DictReader(open(cikan + "\\Kurtarma Listesi.csv", encoding="utf-8-sig"), delimiter=";"))


def gizle(d, adet):
    """Virüs taklidi kopyaları ve gizli belgeler."""
    v = open(TAKLIT, "rb").read()
    for i in range(adet):
        k = f"{d.h}:\\Klasör {i // 50}"
        os.makedirs(k, exist_ok=True)
        p = f"{k}\\belge {i}.txt"
        open(p, "wb").write(b"metin %d" % i)
        k32.SetFileAttributesW(p, GIZLI_SISTEM)
        if i % 50 == 0:
            open(f"{k}\\Klasör {i // 50}.exe", "wb").write(v)
            k32.SetFileAttributesW(k, 0x16)


def durum(d):
    """(belge, gizli belge, virüs kopyası)"""
    belge = gizli = virus = 0
    for x, _, fs in os.walk(d.h + ":\\"):
        for f in fs:
            if f.startswith("belge"):
                belge += 1
                gizli += k32.GetFileAttributesW(f"{x}\\{f}") & GIZLI_SISTEM != 0
            virus += f.startswith("Klasör") and f.endswith(".exe")
    return belge, gizli, virus


def oturum(c):
    m = re.findall(r"^OTURUM (.+?)\s*$", c, re.M)
    return m and m[-1]


# ------------------------------------------------------------------ sınamalar


def sil_ve_kurtar(diskler):
    for ad, d in diskler.items():
        sil, hepsi = doldur(d, ad == "ntfs")
        if ad == "biçimlenmiş":
            d.bicimle("fat32")
        cikan = f"{K}\\cikan-{ad}"
        kod, c = musallat("kurtar", rf"\\.\{d.h}:", cikan, sahte=False)
        if kod:
            bek(f"{ad}: kurtarma çalışmalı", False, c)
            continue
        var, liste = gelenler(cikan)
        yanlis = [
            r["Dosya"]
            for r in liste
            if r["Durum"] == "Sağlam"
            and os.path.exists(f"{cikan}\\{r['Dosya']}")
            and ozet(open(f"{cikan}\\{r['Dosya']}", "rb").read()) not in hepsi
        ]
        gelmeyen = [y for y, h in sil.items() if h not in var]
        bek(
            f"{ad}: silinen {len(sil)} dosyanın {len(sil) - len(gelmeyen)} tanesi birebir geldi",
            len(gelmeyen) <= len(sil) // 10,
            f"{gelmeyen}\n{c}",
        )
        bek(f'{ad}: "sağlam" denip içeriği yanlış olan yok', not yanlis, yanlis)


def cop_kutusu(diskler):
    """Geri Dönüşüm Kutusu'na atılıp oradan da silinen dosya, özgün adıyla ve klasörüyle gelmeli."""
    for ad in ("ntfs", "exfat"):
        d = diskler[ad]
        d.bizim()
        kok = d.h + ":\\Kutu Deneme"
        yaz(kok + "\\Market Listesi.txt", ("Çöpe giden not. " * 400).encode())
        yaz(kok + "\\Proje\\Plan.txt", ("Proje planı. " * 500).encode())
        ps(
            "Add-Type -AssemblyName Microsoft.VisualBasic; $f=[Microsoft.VisualBasic.FileIO.FileSystem]; "
            f"$f::DeleteFile('{kok}\\Market Listesi.txt','OnlyErrorDialogs','SendToRecycleBin'); "
            f"$f::DeleteDirectory('{kok}\\Proje','OnlyErrorDialogs','SendToRecycleBin'); "
            # Hemen silinen küçük dosyayı Windows diske hiç yazmaz; gerçekte arada saatler geçer.
            f"Write-VolumeCache {d.h}; Clear-RecycleBin -DriveLetter {d.h} -Force; Write-VolumeCache {d.h}"
        )
        cikan = f"{K}\\kutu-{ad}"
        _, c = musallat("kurtar", rf"\\.\{d.h}:", cikan, sahte=False)
        var, _ = gelenler(cikan)
        yollar = [y for l in var.values() for y in l]
        bek(
            f"{ad}: çöp kutusundan silinen dosyalar adıyla gelmeli",
            any(y.endswith("Kutu Deneme\\Market Listesi.txt") for y in yollar)
            and any(y.endswith("Kutu Deneme\\Proje\\Plan.txt") for y in yollar),
            "\n".join(y for y in yollar if "txt" in y) + "\n" + c,
        )


def kaynaga_giden_baglanti(d):
    """Hedef klasör başka diskteymiş gibi görünüyor ama bağlantı, kaynağın kendisine gidiyor."""
    subprocess.run(["cmd", "/c", "mklink", "/J", K + "\\bag", d.h + ":\\"], capture_output=True)
    kod, c = musallat("kurtar", rf"\\.\{d.h}:", K + "\\bag\\cikan", sahte=False)
    bek("kaynağa giden bağlantı hedef olamamalı", kod == 3 and not os.path.exists(d.h + ":\\cikan"), c)
    os.rmdir(K + "\\bag")


def acilan_belge():
    """Süren temizliğin günlüğünde görünür yapılmış belge sayısı."""
    n = 0
    for x, _, fs in os.walk(SAHTE + "\\_karantina\\Oturumlar"):
        if "gunluk.tsv" in fs:
            n += open(x + "\\gunluk.tsv", "rb").read().count(b"\\belge ")
    return n


def temizlik_surerken_cek(d):
    """Binlerce gizli belgenin bir bölümü açılmışken bellek çekilir; yeniden takılınca iş tamamlanır."""
    d.bicimle("fat32")
    gizle(d, COK)
    cikti = open(K + "\\cekme.txt", "wb")
    p = subprocess.Popen(
        [KOMUT, "temizle", d.h + ":\\", "--flas", "--deneme", SAHTE, KAYIT], stdout=cikti, stderr=cikti, stdin=subprocess.DEVNULL, env=ORTAM
    )
    # Önce virüs kopyaları kaldırılır, belgeler sonra açılır; çekmek için belgelerin sırası beklenir.
    son = time.time() + 60
    while p.poll() is None and time.time() < son and acilan_belge() < COK // 8:
        time.sleep(0.01)
    harf = d.h
    diske_yaz(harf)
    aniden_cek(d.yol)
    p.wait(60)
    cikti.close()
    ilk = open(K + "\\cekme.txt", encoding="utf-8", errors="replace").read()
    d.tak(harf)
    belge, gizli, _ = durum(d)
    bek(
        f"yarı yolda çekilince durdu ve söyledi: {COK} belgeden {COK - gizli} tanesi açılmıştı",
        belge == COK and 0 < gizli < COK and "çıkarıldı" in ilk,
        f"{belge} belge, {gizli} gizli\n{ilk}",
    )
    _, c = musallat("temizle", d.h + ":\\", "--flas")
    bek("yeniden takılınca tamamlandı", durum(d) == (COK, 0, 0), f"{durum(d)}\n{c}")
    return oturum(ilk), oturum(c)


def yanlis_bellek(fat32, exfat, ilk, son):
    """Geri alma, aynı harfe takılmış başka belleğe dokunmamalı; doğru belleği başka harfte de tanımalı."""
    harf = fat32.h
    fat32.cek()
    exfat.bicimle("exfat", "BASKA")
    diskpart(f"select volume {exfat.h}", f"remove letter={exfat.h}", f"assign letter={harf}")
    exfat.h = harf
    exfat.bizim()
    gizle(exfat, 60)
    subprocess.run(["attrib", "-s", "-h", harf + ":\\*", "/s", "/d"], capture_output=True)
    once = durum(exfat)
    _, c = musallat("geri-al", son)
    bek("aynı harfteki başka belleğe dokunulmadı", durum(exfat) == once, f"{once} -> {durum(exfat)}\n{c}")
    fat32.tak(bos_harf())
    _, c = musallat("geri-al", son)
    if ilk:
        _, c2 = musallat("geri-al", ilk)
        c += c2
    belge, gizli, _ = durum(fat32)
    bek(f"doğru bellek başka harfte ({fat32.h}:) tanındı ve geri alındı", (belge, gizli) == (COK, COK), f"{durum(fat32)}\n{c}")


def yazma_kilitli(d):
    harf = d.h
    d.cek()
    d.tak(harf, salt_okunur=True)
    _, c = musallat("temizle", d.h + ":\\", "--flas")
    bek("yazmaya kapalı bellek söylenmeli", "korumalı" in c or "kilitli=" in c.lower() or "yazma" in c.lower(), c)


def gercek_ortam(d):
    """Sahte ortam yerine gerçek bilgisayarla: karantina klasörü yalnız yöneticiye açık olmalı."""
    d.bicimle("fat")
    gizle(d, 120)
    kod, c = musallat("temizle", d.h + ":\\", "--flas", "--sistemsiz", sahte=False)
    o = oturum(c)
    bek("yönetici olarak temizlendi", o and durum(d) == (120, 0, 0), c)
    if not o:
        return
    karantina = os.path.dirname(os.path.dirname(o))
    izin = subprocess.run(["icacls", karantina], capture_output=True).stdout.decode("cp857", "replace")
    sid = ps(
        f"(Get-Acl -LiteralPath '{karantina}').Access | ForEach-Object {{ $_.IdentityReference.Translate([Security.Principal.SecurityIdentifier]).Value }}"
    )
    bek(
        "karantinaya yalnız yönetici ve sistem yazabiliyor",
        set(re.findall(r"S-1-[\d-]+", sid)) == {"S-1-5-18", "S-1-5-32-544"},
        f"{izin}\n{sid}",
    )
    _, c = musallat("geri-al", o, sahte=False)
    bek("yönetici olarak geri alındı", durum(d)[1] == 120, c)
    if re.fullmatch(r"C:\\ProgramData\\MusallatSilici(-\d+)?", karantina, re.I):
        subprocess.run(["cmd", "/c", "rmdir", "/s", "/q", karantina], capture_output=True)


def bilgisayari_tara():
    """Bu makinenin kendi diski: yalnız okunur, hiçbir masum dosya suçlanmamalı."""
    liste = K + "\\bilgisayar.tsv"
    _, c = musallat("tara", os.environ["SystemDrive"] + "\\", "--liste", liste, sahte=False, sure=1500)
    m = re.search(r"dosya=(\d+) klasor=(\d+) sure=(\S+)", c)
    suclanan = [x for x in open(liste, encoding="utf-8") if x.split("\t")[2] == "True"]
    bek(
        f"bilgisayarın diski: {m and m.group(1)} dosya, {m and m.group(3)}, suçlanan {len(suclanan)}",
        "virus=False" in c and not suclanan,
        "".join(suclanan) + c,
    )


def main():
    if not ctypes.windll.shell32.IsUserAnAdmin():
        sys.exit("Bu sınama sanal disk takmak için yönetici ister.")
    if not K.isascii():
        sys.exit("Çalışma klasörünün yolunda Türkçe harf olmamalı; diskpart bu yolları okuyamıyor.")
    os.makedirs(SAHTE + "\\Users", exist_ok=True)
    os.makedirs(SAHTE + "\\Windows", exist_ok=True)
    diskler = {}
    try:
        for ad, mb, fs in (
            ("fat16", 64, "fat"),
            ("fat32", 96, "fat32"),
            ("exfat", 64, "exfat"),
            ("ntfs", 64, "ntfs"),
            ("biçimlenmiş", 96, "fat32"),
        ):
            diskler[ad] = Disk("bicim" if ad == "biçimlenmiş" else ad, mb, fs)
        adimlar = [
            lambda: sil_ve_kurtar(diskler),
            lambda: cop_kutusu(diskler),
            lambda: kaynaga_giden_baglanti(diskler["fat32"]),
            lambda: yanlis_bellek(diskler["fat32"], diskler["exfat"], *temizlik_surerken_cek(diskler["fat32"])),
            lambda: yazma_kilitli(diskler["fat32"]),
            lambda: gercek_ortam(diskler["fat16"]),
        ]
        for a in adimlar:
            try:
                a()
            except Exception as e:
                bek("adım tamamlanamadı", False, f"{type(e).__name__}: {e}")
    finally:
        for d in diskler.values():
            try:
                d.cek()
            except (RuntimeError, subprocess.TimeoutExpired):
                pass
    bilgisayari_tara()
    print("DISK", "GEÇTİ" if not kotu else "KALDI: " + json.dumps(kotu, ensure_ascii=False))
    sys.exit(bool(kotu))


if __name__ == "__main__":
    main()

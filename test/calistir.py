"""Bütün sınamaları koşar.

    dotnet build -c Release
    pip install -r test/gereksinim.txt
    python test/calistir.py                    hepsi (yaklaşık üç dakika)
    python test/calistir.py senaryo kurtarma   yalnız adı geçenler
    python test/calistir.py disk               gerçek Windows sanal diskleriyle; yönetici ister, "hepsi"ne girmez

Hiçbir sınamada gerçek virüs yoktur, hepsi zararsız taklitlerle çalışır. Yalnız çalışma klasörüne ve
HKCU\\Software\\MusallatDeneme* anahtarlarına yazılır; ikisi de sonunda silinir.
"""

import argparse
import ctypes
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import time
import winreg
from ctypes import wintypes
from pathlib import Path

TEST = Path(__file__).resolve().parent
KOK = TEST.parent
CIKTI = KOK / "cikti"
TAKLIT = CIKTI / "taklit"
KOMUT = CIKTI / "musallat-komut.exe"
KOMUT32 = CIKTI / "musallat-komut32.exe"
PROGRAM = CIKTI / "MusallatSilici.exe"
GORUNTU = CIKTI / "goruntu.exe"
DENEME = "Software\\MusallatDeneme"

# Program yöneticiyse yükseltme ister; sınamalarda penceresiz ve izin sormadan çalışsın.
ORTAM = {**os.environ, "__COMPAT_LAYER": "RunAsInvoker", "PYTHONUTF8": "1", "PYTHONIOENCODING": "utf-8"}


class Kaldi(Exception):
    pass


def kos(*komut, kod=(0,), sure=300, ortam=None):
    """Komutu çalıştırıp çıktısını döndürür; beklenmeyen çıkış kodunda sınama kalır."""
    komut = [str(x) for x in komut]
    try:
        r = subprocess.run(
            komut, capture_output=True, stdin=subprocess.DEVNULL, timeout=sure, env={**ORTAM, **(ortam or {})}, cwd=str(TEST)
        )
    except subprocess.TimeoutExpired:
        raise Kaldi(f"{Path(komut[0]).name}: {sure} saniyede bitmedi")
    cikti = r.stdout.decode("utf-8", "replace") + r.stderr.decode("utf-8", "replace")
    if kod and r.returncode not in kod:
        raise Kaldi(f"{' '.join(Path(x).name for x in komut[:3])}: kod {r.returncode}\n{cikti.strip()[-3500:]}")
    return cikti


def py(betik, *a, **kw):
    return kos(sys.executable, "-X", "utf8", TEST / betik, *a, **kw)


def ps(betik, *a, **kw):
    return kos("powershell.exe", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", TEST / betik, *a, **kw)


def bekle(kosul, ne):
    if not kosul:
        raise Kaldi(ne)


def taklitleri_derle():
    """Zararsız taklitler, her Windows'ta bulunan .NET Framework derleyicisiyle kurulur."""
    windows = Path(os.environ["WINDIR"]) / "Microsoft.NET"
    derleyici = next((windows / d / "v4.0.30319" / "csc.exe" for d in ("Framework64", "FrameworkArm64", "Framework")
                      if (windows / d / "v4.0.30319" / "csc.exe").exists()), None)  # fmt: skip
    bekle(derleyici, "csc.exe bulunamadı")
    TAKLIT.mkdir(parents=True, exist_ok=True)
    for ad in ("damgali", "kume", "masum", "uyuyan"):
        kos(derleyici, "/nologo", "/target:winexe", f"/out:{TAKLIT / ad}.exe", TEST / "taklit" / f"{ad}.cs")


# ------------------------------------------------------------------ sınamalar


def izler(_):
    """Virüsün izleri programda düz yazı olarak durmuyor; dursa öteki antivirüsler bizi aradığımız virüs sanar"""
    liste = (KOK / "kaynak" / "imza.txt").read_text(encoding="utf-8")
    bolum = dict(re.findall(r"^\[(.+?)\]\n(.+?)(?:\n\n|\n?\Z)", liste, re.M | re.S))
    bakilan = """damga asi-ad iz ramnit-bolum otomatik baslangic baslangic-klasoru oturum yasak usb-kilidi hesap-denetimi
        geri-yukleme denetimli-klasor acilis-sirasi hosts-yol hosts-alan tur-calistiran""".split()
    iz = {y for a in bakilan for x in bolum[a].split("\n") for y in x.split("|")[:2] if len(y) > 5}
    for p in (PROGRAM, KOMUT):
        b = p.read_bytes().lower()
        kalan = sorted(y for y in iz if y.encode().lower() in b or y.encode("utf-16le").lower() in b)
        bekle(not kalan, f"{p.name} içinde düz yazı: {kalan}")
    return f"{len(iz)} iz arandı, hiçbiri yok"


def uctan_uca(k):
    """Sahte enfekte bilgisayar ve flaş: temizle, aşıla, geri al"""
    flas, pc = k / "Flas", k / "PC"
    kur = py("bulasik_kur.py", k, TAKLIT)
    ps("kisayol.ps1", "-Klasor", flas, "-Tur", "bulasik")
    py("bulasik_dogrula.py", k, "foto", k / "once.json")
    c = kos(KOMUT, "temizle", flas, pc / "Users", "--flas", "--asi", "--deneme", pc, DENEME, kod=None)
    d = py("bulasik_dogrula.py", k, "temiz")
    asi = py("asi.py", flas, pc / "Users" / "ali" / "AppData" / "Roaming", TAKLIT / "damgali.exe")
    oturum = re.search(r"^OTURUM (.+?)\s*$", c, re.M)
    bekle(oturum, "temizlik kaydı oluşmadı\n" + c)
    kos(KOMUT, "geri-al", oturum.group(1), "--virusler-de", "--deneme", pc, DENEME, kod=None)
    py("bulasik_dogrula.py", k, "foto", k / "sonra.json")
    fark = py("goruntu_fark.py", k / "once.json", k / "sonra.json")
    belge = re.search(r"belge korunan (\S+)", d).group(1)
    return f"belge {belge}, aşı {asi.count('ENGELLENDI')}/5, geri alma {re.search(r'BIREBIR AYNI .*', fark).group(0).lower()}"


def gizleme(k):
    """Virüsü önceden silinmiş, dosyaları gizli kalmış flaş"""
    py("gizli_kur.py", k / "Flas", k.with_suffix(".json"))
    (k / "PC").mkdir()
    kos(KOMUT, "goster", k / "Flas", "--flas", "--deneme", k / "PC", DENEME + "2", kod=None)
    return re.search(r"gorunur belge \S+", py("gizli_dogrula.py", k / "Flas", k.with_suffix(".json"))).group(0)


def masum(k):
    """Virüse benzeyen ama masum düzenler: hiçbiri suçlanmamalı"""
    py("masum_kur.py", k / "Flas", TAKLIT)
    ps("kisayol.ps1", "-Klasor", k / "Flas", "-Tur", "masum")
    (k / "PC").mkdir()
    c = kos(KOMUT, "tara", k / "Flas", "--flas", "--sistemsiz", "--deneme", k / "PC", DENEME + "5", kod=None)
    secili = [x.strip() for x in c.splitlines() if re.match(r"\s+\w+/", x) and "seçili değil" not in x]
    bekle("virus=False" in c and not secili, "masum dosya seçildi:\n" + c)
    return "yanlış suçlama yok"


def senaryo(k, exe=None, dil=None):
    """Zor durumlar: çekilen, kilitli, kapalı bellek; antivirüs kilidi; uzun ve tuhaf adlar"""
    c = py("senaryo.py", k, exe or KOMUT, ortam={"MUSALLAT_KULTUR": dil} if dil else None)
    return f"{len(re.findall(r'^gecti', c, re.M))} durum"


def diller(k):
    """Aynı durumlar başka dil ayarlarında (tarih, sayı ve büyük harf kuralları değişir)"""
    return ", ".join(f"{d} {senaryo(k / d, dil=d)}" for d in ("en-US", "th-TH", "ar-SA", "az-Latn-AZ"))


def bit32(k):
    """Aynı durumlar 32 bit programla"""
    if not KOMUT32.exists():
        return "atlandı (dotnet build komut -c Release -p:PlatformTarget=x86)"
    return senaryo(k, KOMUT32)


def imaj(k):
    """NTFS, exFAT, FAT32 ve biçimlenmiş bellekte silinen dosyalar"""
    py("imaj.py", k)
    s = []
    for ad in ("ntfs", "exfat", "fat32", "bicim"):
        kos(KOMUT, "kurtar", k / f"{ad}.img", k / f"cikan-{ad}", kod=None)
        s.append(re.sub(r"\s+", " ", py("imaj_dogrula.py", k, ad).split("ad ")[0].replace("icerik ", "")).strip())
    return ", ".join(s)


def kurtarma(k):
    """Üzerine yazılmış, arızalı, yarıda çıkarılan ve rastgele bozulmuş bellekler"""
    return f"{len(re.findall(r'^gecti', py('kurtarma.py', k, KOMUT, 200), re.M))} denetim"


def kurtarma_zor(k):
    """Çakışan, çok parçalı, çöp kutusundan geçmiş, işlem bitmeden çekilmiş dosyalar"""
    return f"{len(re.findall(r'^gecti', py('kurtarma_zor.py', k, KOMUT), re.M))} denetim"


def arayuz(k):
    """Pencerenin gerçek düğmeleriyle akış ve beş pencere boyunda taşma"""
    py("bulasik_kur.py", k / "akis", TAKLIT)
    ps("kisayol.ps1", "-Klasor", k / "akis" / "Flas", "-Tur", "bulasik")
    kos(GORUNTU, "akis", k / "akis", "GTara", "geri")
    m = (k / "akis" / "akis.txt").read_text(encoding="utf-8")
    bekle("Virüs Temizlendi, Dosyalar Geri Geldi" in m and "Geri Alındı" in m, m)
    for g, y in ((1100, 740), (800, 529), (911, 485), (1024, 697), (1920, 1017)):
        (k / str(g)).mkdir()
        kos(GORUNTU, "sayfa", k / str(g), g, y)
        tasan = (k / str(g) / f"tasan-{g}.txt").read_text(encoding="utf-8").strip()
        bekle(not tasan, f"{g}x{y} boyunda taşan öge:\n{tasan}")
    return "13 sayfa, 5 boy, taşma yok"


def buyuk(k):
    """24.000 ögelik bellek: süre ve pencere takılması"""
    (k / "bospc").mkdir()
    py("yuk.py", k / "flas", 2000, 10, TAKLIT / "damgali.exe")
    kos(GORUNTU, "donma", k / "flas")
    m = (k / "donma.txt").read_text(encoding="utf-8")
    sure = int(re.search(r"temizlik: toplam (\d+)", m).group(1)) / 1000
    takilma = max(int(x) for x in re.findall(r"en uzun takılma (\d+)", m))
    bekle("2.000 dosya karantinaya alındı" in m and takilma < 500, m)
    return f"temizlik {sure:.1f} sn, en uzun takılma {takilma} ms"


def program(k):
    """Dağıtılan program: açılış, ikinci kopya, kapanış"""
    kayit = Path(os.environ["TEMP"]) / "Musallat Silici hata kaydı.txt"
    onceki = kayit.stat().st_mtime if kayit.exists() else 0
    t = time.time()
    p = subprocess.Popen([str(PROGRAM)], env=ORTAM)
    while not (h := pencere(p.pid)) and p.poll() is None and time.time() - t < 30:
        time.sleep(0.05)
    acilis = time.time() - t
    bekle(h, f"pencere açılmadı (kod {p.poll()})")
    ikinci = subprocess.run([str(PROGRAM)], env=ORTAM, timeout=30).returncode
    time.sleep(1)
    ctypes.windll.user32.PostMessageW(h, 0x10, 0, 0)  # kapat
    kod = p.wait(30)
    bekle(ikinci == 0 and kod == 0, f"ikinci kopya {ikinci}, kapanış {kod}")
    bekle((kayit.stat().st_mtime if kayit.exists() else 0) == onceki, "hata kaydı oluştu")
    return f"{acilis:.1f} sn'de açıldı"


def pencere(pid):
    """Sürecin görünür ana penceresi."""
    u, bulunan = ctypes.windll.user32, []

    @ctypes.WINFUNCTYPE(wintypes.BOOL, wintypes.HWND, wintypes.LPARAM)
    def bak(h, _):
        s, ad = wintypes.DWORD(), ctypes.create_unicode_buffer(64)
        u.GetWindowThreadProcessId(h, ctypes.byref(s))
        u.GetWindowTextW(h, ad, 64)
        if s.value == pid and u.IsWindowVisible(h) and ad.value == "Musallat Silici":
            bulunan.append(h)
        return True

    u.EnumWindows(bak, 0)
    return bulunan[0] if bulunan else None


def disk(k):
    """Gerçek Windows sanal diskleri: silme, çekme, yanlış bellek, yazma kilidi"""
    # Uzun sürer; çıktısı beklenmeden, olduğu gibi yazılır.
    r = subprocess.run(
        [sys.executable, "-u", "-X", "utf8", str(TEST / "disk.py"), str(k), str(KOMUT), str(TAKLIT / "damgali.exe")], env=ORTAM
    )
    bekle(r.returncode == 0, "ayrıntı yukarıda")
    return "ayrıntı yukarıda"


SINAMALAR = [izler, uctan_uca, gizleme, masum, senaryo, diller, bit32, imaj, kurtarma, kurtarma_zor, arayuz, buyuk, program, disk]


# ------------------------------------------------------------------ koşucu


def temizle(k):
    """Gizli, salt okunur ve çok uzun yollu deneme dosyalarını da siler."""
    oz = ctypes.windll.kernel32.SetFileAttributesW
    kok = "\\\\?\\" + str(k)
    for x, ds, fs in os.walk(kok, topdown=False):
        for f in fs:
            oz(f"{x}\\{f}", 0x80)
            os.remove(f"{x}\\{f}")
        for d in ds:
            oz(f"{x}\\{d}", 0x10)
            (os.unlink if os.path.islink(f"{x}\\{d}") else os.rmdir)(f"{x}\\{d}")
    if os.path.isdir(kok):
        os.rmdir(kok)
    if os.path.exists(kok + ".json"):
        os.remove(kok + ".json")


def kayit_sil(k):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, k, 0, winreg.KEY_ALL_ACCESS) as h:
            while True:
                try:
                    kayit_sil(k + "\\" + winreg.EnumKey(h, 0))
                except OSError:
                    break
        winreg.DeleteKey(winreg.HKEY_CURRENT_USER, k)
    except FileNotFoundError:
        pass


def kayitlari_sil():
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Software") as h:
        l = [winreg.EnumKey(h, i) for i in range(winreg.QueryInfoKey(h)[0])]
    for a in l:
        if a.startswith("MusallatDeneme"):
            kayit_sil("Software\\" + a)


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("ad", nargs="*", help="koşulacak sınamalar: " + ", ".join(f.__name__ for f in SINAMALAR))
    a.add_argument("--klasor", type=Path, default=CIKTI / "sinama", help="çalışma klasörü (varsayılan: cikti/sinama)")
    a.add_argument("--ozet", type=Path, help="sonuçları JSON olarak bu dosyaya yazar")
    s = a.parse_args()
    bilinmeyen = set(s.ad) - {f.__name__ for f in SINAMALAR}
    if bilinmeyen:
        a.error("bilinmeyen sınama: " + ", ".join(sorted(bilinmeyen)))
    for p in (KOMUT, GORUNTU, PROGRAM):
        if not p.exists():
            sys.exit(f"{p.name} yok. Önce: dotnet build -c Release")
    taklitleri_derle()
    kok, sonuc = s.klasor.resolve(), {}
    surum = sys.getwindowsversion()
    print(
        f"Windows {surum.major}.{surum.minor}.{surum.build}, {'yönetici' if ctypes.windll.shell32.IsUserAnAdmin() else 'olağan kullanıcı'}"
    )
    print(f"MusallatSilici.exe  {hashlib.sha256(PROGRAM.read_bytes()).hexdigest()}\n")
    for f in SINAMALAR:
        if s.ad and f.__name__ not in s.ad or not s.ad and f is disk:
            continue
        k = kok / f.__name__
        temizle(k)
        k.mkdir(parents=True)
        t = time.time()
        try:
            not_, durum = f(k), "geçti"
        except Kaldi as e:
            not_, durum = str(e), "KALDI"
        except Exception as e:
            not_, durum = f"{type(e).__name__}: {e}", "KALDI"
        sure = time.time() - t
        sonuc[f.__name__] = {"durum": durum, "not": not_, "sure": round(sure, 1)}
        print(f"{durum:<6} {f.__name__:<13} {f.__doc__.strip()}\n       {'':<13} {not_}  ({sure:.0f} sn)", flush=True)
        if durum == "geçti":
            temizle(k)
    kayitlari_sil()
    shutil.rmtree(TAKLIT, ignore_errors=True)  # kalırsa program kendi taklitlerini virüs diye gösterir
    kalan = [a for a, v in sonuc.items() if v["durum"] != "geçti"]
    if s.ozet:
        s.ozet.write_text(json.dumps(sonuc, ensure_ascii=False, indent=2), encoding="utf-8")
    print("\nHEPSİ GEÇTİ" if not kalan else "\nKALDI: " + ", ".join(kalan))
    sys.exit(bool(kalan))


if __name__ == "__main__":
    main()

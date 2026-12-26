"""Masum flaş: içinde hiç virüs yok. Gerçek kullanıcıların taşıdığı, virüse benzeyen ama masum düzenler.
Kullanım: python masum_kur.py <klasör> <taklit klasörü>"""

import os, sys, shutil, ctypes, subprocess, struct

F = os.path.abspath(sys.argv[1])
UNITY = sys.argv[2] + "\\kume.exe"
T = sys.argv[2] + "\\masum.exe"
w = "\\\\?\\"


def oz(p, a):
    assert ctypes.windll.kernel32.SetFileAttributesW(w + p, a), p


def yaz(p, b=b"veri" * 50):
    os.makedirs(w + os.path.dirname(p), exist_ok=True)
    open(w + p, "wb").write(b)


def kop(k, p):
    os.makedirs(w + os.path.dirname(p), exist_ok=True)
    shutil.copyfile(k, w + p)


if os.path.exists(F):
    subprocess.run(["attrib", "-r", "-s", "-h", F + "\\*", "/s", "/d"], capture_output=True)
    shutil.rmtree(w + F)
pdf = b"%PDF-1.4\n" + b"metin " * 400 + b"\n%%EOF"
# 1) Unity öğrencisi: aynı motor sürümüyle yapılmış dört oyun; başlatıcı dosya hepsinde bayt bayt aynıdır
for o in ("Kosu Oyunu", "Bulmaca", "Uzay Savasi", "Yaris"):
    kop(UNITY, f"{F}\\Oyunlarım\\{o}\\{o}.exe")
    yaz(f"{F}\\Oyunlarım\\{o}\\UnityPlayer.dll")
    yaz(f"{F}\\Oyunlarım\\{o}\\{o}_Data\\globalgamemanagers")
# 2) Servis sarmalayıcı (WinSW): aynı exe, her serviste klasörün adıyla
for o in ("yedekleme", "kamera", "yazici"):
    kop(T, f"{F}\\Servisler\\{o}\\{o}.exe")
    yaz(f"{F}\\Servisler\\{o}\\{o}.xml", b"<service><id>x</id></service>")
# 3) Teknisyen flaşı: görünür betikler ve onlara kısayol, betik çalıştıran autorun.inf
yaz(F + "\\kurulum.bat", b"@echo off\r\necho kurulum\r\n")
yaz(F + "\\Araçlar\\temizle.ps1", b"Write-Host ok")
yaz(F + "\\autorun.inf", b"[autorun]\r\nicon=logo.ico\r\nlabel=Servis\r\n")
yaz(F + "\\logo.ico")
oz(F + "\\logo.ico", 2)
oz(F + "\\autorun.inf", 2)
# 4) Taşınabilir program: ayarını gizli dosyada tutar
kop(T, F + "\\Araçlar\\NotAl.exe")
yaz(F + "\\Araçlar\\NotAl.dat")
oz(F + "\\Araçlar\\NotAl.dat", 2)
# 5) Geliştirici flaşı: gizli .git, .vs klasörleri
for y in ("\\Proje\\.git\\HEAD", "\\Proje\\.git\\objects\\ab\\cd", "\\Proje\\.vs\\ayar.suo", "\\Proje\\kaynak.cs"):
    yaz(F + y)
oz(F + "\\Proje\\.git", 0x12)
oz(F + "\\Proje\\.vs", 0x12)
# 6) Mac ve Android'den kalanlar
for y in ("\\.Spotlight-V100\\Store", "\\.fseventsd\\a", "\\._belge.pdf", "\\.Trash-1000\\files\\eski.pdf"):
    yaz(F + y)
for y in ("\\.Spotlight-V100", "\\.fseventsd", "\\.Trash-1000"):
    oz(F + y, 0x12)
oz(F + "\\._belge.pdf", 2)
# 7) Windows'un belleğe kendi koydukları
for y in ("WindowsApps", "WpSystem", "WUDownloadCache"):
    yaz(f"{F}\\{y}\\x.dat")
    oz(f"{F}\\{y}", 0x16)
# 8) Boş "Tanrı kipi" klasörü ve olağan belgeler
os.makedirs(F + "\\Ayarlar.{ED7BA470-8E54-465E-825C-99712043E01C}")
yaz(F + "\\Belgelerim\\ödev.pdf", pdf)
yaz(F + "\\Belgelerim\\salt okunur.pdf", pdf)
oz(F + "\\Belgelerim\\salt okunur.pdf", 1)
print("masum flas kuruldu")

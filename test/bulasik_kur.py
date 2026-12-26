"""Sahte enfekte bilgisayar ve flaş kurar. Gerçek virüs içermez.
Kullanım: python bulasik_kur.py <klasör> <taklit klasörü>"""

import os, sys, shutil, ctypes, random, hashlib, json, subprocess, winreg
import tur_tablosu

K = os.path.abspath(sys.argv[1])
T = sys.argv[2]
S = ctypes.windll.kernel32.SetFileAttributesW


def oz(p, a):
    assert S("\\\\?\\" + p, a), p


def yaz(p, b):
    os.makedirs(os.path.dirname(p), exist_ok=True)
    open("\\\\?\\" + p, "wb").write(b)


R = random.Random(7)


def belge(n):
    return b"%PDF-1.4\n" + bytes(R.getrandbits(8) & 127 for _ in range(n)) + b"\n%%EOF"


if os.path.exists(K):
    subprocess.run(["attrib", "-r", "-s", "-h", K + "\\*", "/s", "/d"], capture_output=True)
    shutil.rmtree("\\\\?\\" + K)
F = K + "\\Flas"
P = K + "\\PC"
D = T + "\\damgali.exe"
Q = T + "\\kume.exe"
M = T + "\\masum.exe"
kullanici = []


def b(p, n=3000):
    yaz(p, belge(n))
    kullanici.append(p)


# --- flaş: MusaLLaT ---
for d in ["Fotoğraflar", "Ödevler", "Ödevler\\Matematik", "Ödevler\\Türkçe Şiir", "Müzik İĞÜŞÇÖ"]:
    for i in range(3):
        b(f"{F}\\{d}\\belge {i}.pdf", 2000 + i * 777)
    shutil.copyfile(D, f"{F}\\{d}\\{d.split(chr(92))[-1]}.exe")
b(F + "\\kök belgem.pdf")
shutil.copyfile(D, F + "\\MusaLLaT.exe")
oz(F + "\\MusaLLaT.exe", 6)
shutil.copyfile(D, F + "\\Özel Dosyalar.exe")
yaz(
    F + "\\autorun.inf",
    "[AutoRun]\r\nOpen=MusaLLaT.exe\r\nShell\\Open=Aç\r\nShell\\Open\\Command=MusaLLaT.exe\r\n".encode("cp1254"),
)
oz(F + "\\autorun.inf", 6)
oz(F + "\\Fotoğraflar", 0x16)
oz(F + "\\Ödevler\\Matematik", 0x12)
oz(F + "\\Fotoğraflar\\belge 1.pdf", 6)
# --- flaş: kısayol virüsü (adı görünmeyen klasör) ---
N = F + "\\\u00a0"
b(N + "\\Tez\\tez son.pdf", 9000)
b(N + "\\kök belgem.pdf", 1234)
b(N + "\\bütçe.pdf")
yaz(N + "\\desktop.ini", b"[.ShellClassInfo]\r\n")
oz(N, 0x16)
yaz(F + "\\sürücü.vbs", b"' zararsiz deneme betigi\r\n")
oz(F + "\\sürücü.vbs", 6)
# --- flaş: imzası bilinmeyen çoğalan solucan ---
for d in ["Tatil", "Düğün", "Staj"]:
    b(f"{F}\\Diğer\\{d}\\not.pdf")
    shutil.copyfile(Q, f"{F}\\Diğer\\{d}\\{d}.exe")
# --- flaş: Ramnit eklenmiş sayfa (işlevsiz) ---
sayfa = ("<html><body>" + "Merhaba dünya. " * 300 + "</body></html>").encode()
yaz(
    F + "\\site\\index.html",
    sayfa
    + b'\r\n<SCRIPT Language=VBScript><!--\r\nDropFileName = "svchost.exe"\r\nWriteData = "4D5A'
    + b"00" * 2000
    + b'"\r\n//--></SCRIPT>',
)
# --- masum kalması gerekenler ---
shutil.copyfile(M, (os.makedirs(F + "\\Program", exist_ok=True) or F + "\\Program\\Program.exe"))
w = os.environ["WINDIR"] + "\\System32\\where.exe"
for d in ["A1", "B2", "C3"]:
    os.makedirs(F + "\\imzalı\\" + d)
    shutil.copyfile(w, f"{F}\\imzalı\\{d}\\{d}.exe")
yaz(F + "\\sifreli.docx", bytes(R.getrandbits(8) for _ in range(20000)))
kullanici.append(F + "\\sifreli.docx")
# --- bilgisayar ---
U = P + "\\Users\\ali"
A = U + "\\AppData\\Roaming"
os.makedirs(A)
shutil.copyfile(D, A + "\\MusaLLaT.exe")
oz(A + "\\MusaLLaT.exe", 6)
yaz(A + "\\Declare.ini", b"14.11.2026\r\n")
oz(A + "\\Declare.ini", 6)
b(U + "\\Desktop\\önemli.pdf")
b(U + "\\Documents\\Okul\\ders.pdf")
b(U + "\\Documents\\Gizli Olan\\x.pdf")
oz(U + "\\Documents\\Gizli Olan", 0x16)
shutil.copyfile(D, U + "\\Documents\\Okul\\Okul.exe")
shutil.copyfile(D, U + "\\Documents\\Documents.exe")
H = P + "\\Windows\\System32\\drivers\\etc\\hosts"
yaz(
    H,
    b"# benim hosts dosyam\r\n192.168.1.10  yazici.okul\r\n127.0.0.1  www.avast.com\r\n127.0.0.1  update.microsoft.com\r\n127.0.0.1  www.virustotal.com\r\n127.0.0.1  89.202.157.135\r\n127.0.0.1  reklam.ornek.com\r\n",
)
oz(H, 6)
# --- sahte kayıt defteri ---
KR = r"Software\MusallatDeneme"


def sil(k):
    try:
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, k, 0, winreg.KEY_ALL_ACCESS) as h:
            while True:
                try:
                    sil(k + "\\" + winreg.EnumKey(h, 0))
                except OSError:
                    break
        winreg.DeleteKey(winreg.HKEY_CURRENT_USER, k)
    except FileNotFoundError:
        pass


sil(KR)


def r(k, d, v, t=winreg.REG_SZ):
    with winreg.CreateKey(winreg.HKEY_CURRENT_USER, KR + "\\" + k) as h:
        winreg.SetValueEx(h, d, 0, t, v)


KU = "HKU\\S-1-5-21-DENEME\\SOFTWARE\\"
DW = winreg.REG_DWORD
r(KU + r"Microsoft\Windows\CurrentVersion\Run", "MusaLLaT", A + "\\MusaLLaT.exe")
r(KU + r"Microsoft\Windows\CurrentVersion\Run", "OneDrive", '"C:\\x\\OneDrive.exe" /background')
r(KU + r"Microsoft\Windows\CurrentVersion\Policies\System", "DisableRegistryTools", 1, DW)
r(KU + r"Policies\Microsoft\Windows\System", "DisableCMD", 1, DW)
r(r"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "DisableTaskMgr", 1, DW)
r(r"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 0, DW)
r(r"HKLM\SYSTEM\CurrentControlSet\Services\wuauserv", "Start", "4")
KC = winreg.HKEY_LOCAL_MACHINE
eksik = {".exe", ".lnk", ".txt", ".jpg", "exefile\\shell\\open\\command"}
for a, d, v in tur_tablosu.oku():
    if a not in eksik:
        r("HKLM\\SOFTWARE\\Classes\\" + a, d, v)


def oz256(p):
    return hashlib.sha256(open("\\\\?\\" + p, "rb").read()).hexdigest()


json.dump(
    {"kullanici": {p: oz256(p) for p in kullanici}, "sayfa": hashlib.sha256(sayfa).hexdigest(), "taklit": [oz256(D), oz256(Q)]},
    open(K + "\\durum.json", "w"),
)
print(
    "kullanici belgesi",
    len(kullanici),
    "| damgali",
    sum(1 for x, _, f in os.walk("\\\\?\\" + K) for y in f if y.endswith(".exe") and oz256((x + "\\" + y)[4:]) == oz256(D)),
)

"""Virüsün kaynak kodundaki dosya işlemleri (CopyFile, DeleteFile, Open For Output) aşılı yerde denenir. Kopyalanan dosya zararsız taklittir."""

import sys, ctypes

k = ctypes.WinDLL("kernel32", use_last_error=True)
flas, ad, exe = sys.argv[1:4]
k.CreateFileW.restype = ctypes.c_void_p
bozuk = 0


def dene(isim, basarili):
    global bozuk
    print(("  ENGELLENDI " if not basarili else "  !! GECTI   ") + isim + " (hata %d)" % ctypes.get_last_error())
    bozuk += bool(basarili)


for h in (ad + "\\MusaLLaT.exe", flas + "\\MusaLLaT.exe", flas + "\\Özel Dosyalar.exe"):
    dene("kopyala " + h.split("\\", 8)[-1], k.CopyFileW(exe, h, False))
dene("autorun.inf sil", k.DeleteFileW(flas + "\\autorun.inf"))
h = k.CreateFileW(flas + "\\autorun.inf", 0x40000000, 0, None, 2, 0x80, None)
dene("autorun.inf yaz", h not in (None, ctypes.c_void_p(-1).value))
print("ASI", "GECTI" if not bozuk else "KALDI")
sys.exit(bool(bozuk))

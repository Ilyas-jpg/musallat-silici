"""İkinci flaş: virüsü daha önce antivirüs silmiş, dosyalar gizli kalmış. İçinde tek bir virüs yok. Bilinen bütün gizleme yolları var."""

import os, sys, shutil, ctypes, random, hashlib, json, subprocess

F = os.path.abspath(sys.argv[1])
w = "\\\\?\\"


def oz(p, a):
    assert ctypes.windll.kernel32.SetFileAttributesW(w + p, a), p


if os.path.exists(F):
    subprocess.run(["attrib", "-r", "-s", "-h", F + "\\*", "/s", "/d"], capture_output=True)
    shutil.rmtree(w + F)
R = random.Random(9)
k = {}


def b(p, n=2500):
    d = b"%PDF-1.4\n" + bytes(R.getrandbits(8) & 127 for _ in range(n)) + b"\n%%EOF"
    os.makedirs(w + os.path.dirname(p), exist_ok=True)
    open(w + p, "wb").write(d)
    k[p] = hashlib.sha256(d).hexdigest()


b(F + "\\Yalnız gizli\\a.pdf")
oz(F + "\\Yalnız gizli", 0x12)  # yalnız Gizli
b(F + "\\Gizli sistem\\b.pdf")
oz(F + "\\Gizli sistem", 0x16)  # Gizli + Sistem (kutu soluk)
b(F + "\\Hepsi\\c.pdf")
oz(F + "\\Hepsi\\c.pdf", 7)
oz(F + "\\Hepsi", 0x17)  # Gizli + Sistem + Salt okunur, iç içe
b(F + "\\Derin\\bir\\iki\\üç\\d.pdf")
for y in ("\\Derin\\bir\\iki\\üç\\d.pdf", "\\Derin\\bir\\iki\\üç", "\\Derin\\bir\\iki", "\\Derin\\bir", "\\Derin"):
    oz(F + y, 6 if y.endswith("pdf") else 0x16)
b(F + "\\kökte gizli.pdf")
oz(F + "\\kökte gizli.pdf", 2)
b(F + "\\Boot\\kullanıcının.pdf")
oz(F + "\\Boot", 0x16)  # sistem adı taşıyan kullanıcı klasörü
b(F + "\\\u00a0\\\u00a0\\iç içe adsız.pdf")
oz(F + "\\\u00a0\\\u00a0", 0x16)
oz(F + "\\\u00a0", 0x16)  # iç içe adı görünmeyen
b(F + "\\RECYCLER.BIN\\files\\taşınmış.pdf")
oz(F + "\\RECYCLER.BIN", 0x16)  # Çöp Kutusu kılığı
b(F + "\\Belgeler.{645FF040-5081-101B-9F08-00AA002F954E}\\kimlikli.pdf")
oz(F + "\\Belgeler.{645FF040-5081-101B-9F08-00AA002F954E}", 0x16)
b(F + "\\Kılıklı\\kılık.pdf")
open(F + "\\Kılıklı\\desktop.ini", "w").write("[.ShellClassInfo]\nCLSID={645FF040-5081-101B-9F08-00AA002F954E}\n")
oz(F + "\\Kılıklı\\desktop.ini", 6)
oz(F + "\\Kılıklı", 0x14)
b(F + "\\Düz klasör\\salt okunur.pdf")
oz(F + "\\Düz klasör\\salt okunur.pdf", 1)
b(F + "\\Düz klasör\\normal.pdf")
# dokunulmaması gerekenler
dok = {}


def d(p, a):
    os.makedirs(w + os.path.dirname(p), exist_ok=True)
    open(w + p, "wb").write(b"x" * 50)
    oz(p, a)
    dok[p] = a


d(F + "\\System Volume Information\\IndexerVolumeGuid", 6)
oz(F + "\\System Volume Information", 0x16)
d(F + "\\Müzik\\AlbumArtSmall.jpg", 6)
d(F + "\\Düz klasör\\~$normal.docx", 2)
d(F + "\\Thumbs.db", 6)
os.makedirs(F + "\\$RECYCLE.BIN\\S-1-5-21-1")
d(F + "\\$RECYCLE.BIN\\S-1-5-21-1\\$RABC.pdf", 6)
oz(F + "\\$RECYCLE.BIN", 0x16)
json.dump({"k": k, "dok": dok}, open(sys.argv[2], "w"))
print("belge", len(k))

"""Gizlenmiş belgelerin hepsi görünür mü, Windows'un kendi gizlilerine dokunulmuş mu?
Kullanım: python gizli_dogrula.py <flaş> <beklenen.json>"""

import os, sys, json, hashlib, ctypes

F = os.path.abspath(sys.argv[1])
d = json.load(open(sys.argv[2]))
w = "\\\\?\\"
G = ctypes.windll.kernel32.GetFileAttributesW
G.restype = ctypes.c_uint32
t = {}
hata = 0
for x, ds, fs in os.walk(w + F):
    for f in fs:
        p = x[4:] + "\\" + f
        t.setdefault(hashlib.sha256(open(w + p, "rb").read()).hexdigest(), []).append(p)
for p, h in d["k"].items():
    y = t.get(h)
    if not y:
        print("KAYIP", p)
        hata += 1
        continue
    q = y[0]
    ad = q
    while len(q) > len(F):
        a = G(w + q)
        n = os.path.basename(q)
        if a & 6 or n.strip("\u00a0 ") == "" or "{645FF" in n:
            print("HALA GORUNMUYOR", ad, "<-", q, a & 7)
            hata += 1
        q = os.path.dirname(q)
for p, a in d["dok"].items():
    if G(w + p) & 7 != a & 7:
        print("DOKUNULDU", p, G(w + p) & 7)
        hata += 1
if os.path.exists(F + "\\Kılıklı\\desktop.ini"):
    print("KILIK DURUYOR")
    hata += 1
print("gorunur belge %d/%d" % (len(d["k"]) - hata, len(d["k"])))
print("GIZLEME", "GECTI" if not hata else "KALDI")
print(sorted(os.listdir(F)))
sys.exit(hata > 0)

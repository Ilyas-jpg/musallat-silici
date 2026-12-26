"""İmajdan kurtarılan dosyaları özetle karşılaştırır.
Kullanım: python imaj_dogrula.py <klasör> <ntfs|exfat|fat32|bicim>"""

import sys, os, json, hashlib

K, a = sys.argv[1:3]
b = json.load(open(K + "/beklenen.json"))[a]
Y = {}
for x, _, fs in os.walk(K + "/cikan-" + a):
    for f in fs:
        p = os.path.join(x, f)
        Y.setdefault(hashlib.sha256(open(p, "rb").read()).hexdigest(), []).append(os.path.relpath(p, K + "/cikan-" + a))
ic = sum(h in Y for _, h in b.values())
ad = sum(any(os.path.basename(p) == n for p in Y.get(h, [])) for n, (k, h) in b.items())
kl = sum(any(k in p for p in Y.get(h, [])) for n, (k, h) in b.items())
kotu = [p for v in Y.values() for p in v if "Üzerine" in p]
print(
    "%-6s icerik %d/%d  ad %d/%d  klasor %d/%d  uzerine yazilan disari verildi: %s"
    % (a, ic, len(b), ad, len(b), kl, len(b), kotu or "hayir")
)
for n, (k, h) in b.items():
    if h not in Y:
        print("   EKSIK", k, n)
sys.exit(ic < len(b) or bool(kotu))

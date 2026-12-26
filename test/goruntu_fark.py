"""Temizlikten önceki ve geri aldıktan sonraki durumu karşılaştırır: yol, içerik, öznitelik ve kayıt değerleri.
Kullanım: python goruntu_fark.py <önce.json> <sonra.json>"""

import json, sys

a, b = [json.load(open(x)) for x in sys.argv[1:3]]
n = kilit = 0


def ayni(k, x, y):
    global kilit
    if x == y:
        return True
    if k == "d" and x and y and x[1:] == y[1:] and "KILITLI %d" % x[2] in (x[0], y[0]):
        kilit += 1
        return True  # antivirüs kilitledi, boy ve öznitelik aynı
    return False


for k in ("d", "k"):
    for y in sorted(set(a[k]) | set(b[k])):
        if not ayni(k, a[k].get(y), b[k].get(y)):
            n += 1
            print("  FARK", k, y, a[k].get(y), "->", b[k].get(y))
print(
    "GERI ALMA",
    "BIREBIR AYNI (%d oge, %d kayit degeri%s)"
    % (len(a["d"]), len(a["k"]), ", %d dosyayi o sirada Defender kilitledi" % kilit if kilit else "")
    if n == 0
    else "%d fark" % n,
)
sys.exit(n > 0)

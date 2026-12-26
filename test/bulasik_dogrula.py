"""Temizlikten sonra: her kullanıcı belgesi duruyor mu, içeriği aynı mı, görünür mü; virüs kaldı mı."""

import os, sys, json, hashlib, ctypes, winreg

K = os.path.abspath(sys.argv[1])
mod = sys.argv[2]
d = json.load(open(K + "\\durum.json"))
G = ctypes.windll.kernel32.GetFileAttributesW
G.restype = ctypes.c_uint32
hata = []


def oz(p):
    # Geri konan taklidi Defender virüs sanıp kilitleyebilir; o zaman içerik yerine boyu karşılaştırılır.
    try:
        return hashlib.sha256(open("\\\\?\\" + p, "rb").read()).hexdigest()
    except OSError as e:
        if getattr(e, "winerror", 0) == 225 or e.errno == 22:
            return "KILITLI %d" % os.path.getsize("\\\\?\\" + p)
        raise


tum = {}
for x, ds, fs in os.walk("\\\\?\\" + K):
    if "_karantina" in x:
        continue
    for f in fs:
        tum.setdefault(oz(x[4:] + "\\" + f), []).append(x[4:] + "\\" + f)
if mod == "temiz":
    kayip = [p for p, h in d["kullanici"].items() if h not in tum]
    if kayip:
        hata.append(("KAYIP BELGE", kayip))
    gizli = []
    for p, h in d["kullanici"].items():
        for y in tum.get(h, []):
            q = y
            while len(q) > len(K):
                if G("\\\\?\\" + q) & 6:
                    gizli.append(q)
                q = os.path.dirname(q)
    if gizli:
        hata.append(("HALA GIZLI", sorted(set(gizli))))
    vir = [
        y
        for h, ys in tum.items()
        for y in ys
        if os.path.basename(y).lower() in ("musallat.exe", "declare.ini", "sürücü.vbs", "fotoğraflar.lnk", "özel dosyalar.exe")
        or h in d["taklit"]
    ]
    if vir:
        hata.append(("VIRUS KALDI", vir))
    for m in (
        [K + "\\Flas\\Program\\Program.exe"]
        + [f"{K}\\Flas\\imzalı\\{a}\\{a}.exe" for a in ("A1", "B2", "C3")]
        + [K + "\\Flas\\Masum Not Defteri.lnk"]
    ):
        if not os.path.exists(m):
            hata.append(("MASUM DOSYA GITTI", m))
    if d["sayfa"] not in tum:
        hata.append(("HTML OZGUN HALINE DONMEDI", ""))
    h = open(K + "\\PC\\Windows\\System32\\drivers\\etc\\hosts", encoding="utf-8").read()
    if "yazici.okul" not in h or "reklam.ornek.com" not in h or "avast" in h or "microsoft" in h or "89.202" in h:
        hata.append(("HOSTS", h))

    def oku(k, v):
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Software\\MusallatDeneme\\" + k) as a:
                return winreg.QueryValueEx(a, v)
        except OSError:
            return None

    U = "HKU\\S-1-5-21-DENEME\\SOFTWARE\\"
    M = "HKLM\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Policies\\System"
    bek = [
        (U + "Microsoft\\Windows\\CurrentVersion\\Run", "MusaLLaT", None),
        (U + "Microsoft\\Windows\\CurrentVersion\\Run", "OneDrive", ('"C:\\x\\OneDrive.exe" /background', 1)),
        (U + "Microsoft\\Windows\\CurrentVersion\\Policies\\System", "DisableRegistryTools", None),
        (U + "Policies\\Microsoft\\Windows\\System", "DisableCMD", None),
        (M, "DisableTaskMgr", None),
        (M, "EnableLUA", (1, 4)),
        ("HKLM\\SYSTEM\\CurrentControlSet\\Services\\wuauserv", "Start", (3, 4)),
        ("HKLM\\SOFTWARE\\Classes\\.exe", "", ("exefile", 1)),
        ("HKLM\\SOFTWARE\\Classes\\.lnk", "", ("lnkfile", 1)),
        ("HKLM\\SOFTWARE\\Classes\\.txt", "", ("txtfile", 1)),
        ("HKLM\\SOFTWARE\\Classes\\.jpg", "", ("jpegfile", 1)),
        ("HKLM\\SOFTWARE\\Classes\\exefile\\shell\\open\\command", "", ('"%1" %*', 1)),
    ]
    for k, v, b in bek:
        if oku(k, v) != b:
            hata.append(("KAYIT", k, v, oku(k, v), b))
    print("kok:", sorted(os.listdir(K + "\\Flas")))
    print("belge korunan %d/%d" % (len(d["kullanici"]) - len(kayip), len(d["kullanici"])))
elif mod == "foto":  # tam durum goruntusu: yol, icerik, oznitelik

    def reg(k):
        o = {}
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, k) as a:
                n, m, _ = winreg.QueryInfoKey(a)
                for i in range(m):
                    v = winreg.EnumValue(a, i)
                    o[k + "|" + v[0]] = [str(v[1]), v[2]]
                for i in range(n):
                    o.update(reg(k + "\\" + winreg.EnumKey(a, i)))
        except OSError:
            pass
        return o

    s = {}
    for x, ds, fs in os.walk("\\\\?\\" + K):
        if "_karantina" in x:
            continue
        for f in fs + ds:
            p = x + "\\" + f
            if "_karantina" in p or os.path.basename(p) in ("durum.json", "once.json", "sonra.json"):
                continue
            s[p[4 + len(K) :]] = [
                None if os.path.isdir(p) else oz(p[4:]),
                G(p) & 0x17,
                0 if os.path.isdir(p) else os.path.getsize(p),
            ]
    json.dump({"d": s, "k": reg("Software\\MusallatDeneme")}, open(sys.argv[3], "w"))
    print("goruntu", len(s))
for h in hata:
    print("HATA", h)
print("SONUC", "GECTI" if not hata else "KALDI")
sys.exit(bool(hata))

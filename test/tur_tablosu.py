"""Programın onardığı dosya türü kayıtlarını kaynaktan okur; sahte kayıt defteri bunlarla kurulur."""

import os, re


def oku():
    p = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "kaynak", "Tarayici.cs")
    t = open(p, encoding="utf-8").read()
    t = t[t.index("TurTablosu =") :]
    t = t[: t.index("};")]
    metin = r'(@?"(?:[^"\\]|\\.)*")'

    def coz(s):
        return s[2:-1] if s[0] == "@" else s[1:-1].replace('\\"', '"').replace("\\\\", "\\")

    l = [tuple(map(coz, m.groups())) for m in re.finditer(r"new\[\]\s*\{\s*" + metin + r",\s*" + metin + r",\s*" + metin + r",?\s*\}", t)]
    assert len(l) >= 40, len(l)
    return l

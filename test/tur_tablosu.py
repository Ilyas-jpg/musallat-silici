"""Programın onardığı dosya türü kayıtlarını imza listesinden okur; sahte kayıt defteri bunlarla kurulur."""

import os


def oku():
    p = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "kaynak", "imza.txt")
    t = open(p, encoding="utf-8").read()
    l = [tuple(x.split("|")) for x in t.split("\n[tur]\n")[1].split("\n\n")[0].splitlines()]
    assert len(l) >= 40 and all(len(x) == 3 for x in l), l
    return l

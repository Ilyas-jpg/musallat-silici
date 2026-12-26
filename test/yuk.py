"""Yük flaşı: argv[2] klasör, her birinde bir virüs taklidi kopyası ve argv[3] gizli belge."""

import os, sys, ctypes, time, concurrent.futures as cf

F = os.path.abspath(sys.argv[1])
K = int(sys.argv[2])
B = int(sys.argv[3])
v = open(sys.argv[4], "rb").read()
w = "\\\\?\\"
A = ctypes.windll.kernel32.SetFileAttributesW
t = time.time()


def yap(i):
    d = f"{F}\\Bölüm {i // 200}\\Klasör {i}"
    os.makedirs(w + d, exist_ok=True)
    open(w + f"{d}\\Klasör {i}.exe", "wb").write(v)
    for j in range(B):
        p = f"{w}{d}\\belge {j}.txt"
        open(p, "wb").write(b"metin %d %d" % (i, j))
        A(p, 6)
    A(w + d, 0x16)


with cf.ThreadPoolExecutor(12) as x:
    list(x.map(yap, range(K), chunksize=20))
print("klasor", K, "virus", K, "gizli belge", K * B, "| %.0f sn" % (time.time() - t))

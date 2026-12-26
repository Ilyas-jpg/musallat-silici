"""Belgelerdeki ekran görüntülerini ve tanıtım filmini programın kendi ekranlarından üretir.

    dotnet build -c Release
    python site/gorsel.py          ekran görüntüleri ve film
    python site/gorsel.py belge    yalnız ekran görüntüleri

Ekranlar gerçektir, içlerindeki dosya adları ve sayılar örnektir. ffmpeg ve Pillow gerekir.
"""

import os
import shutil
import subprocess
import sys
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

KOK = Path(__file__).resolve().parent.parent
CIKTI, BELGE, SITE = KOK / "cikti", KOK / "belgeler" / "gorseller", KOK / "site" / "varlik"
SERIT = 544  # iki kat çözünürlükte yan şeridin genişliği; gerisi beyaz sayfadır
KARE_HIZI = 25


def goruntu(*a):
    ortam = {**os.environ, "__COMPAT_LAYER": "RunAsInvoker"}
    subprocess.run([str(CIKTI / "goruntu.exe"), *map(str, a)], check=True, env=ortam, stdin=subprocess.DEVNULL)


def yuvarlak(boy, r):
    """Kenarları pürüzsüz yuvarlak maske."""
    m = Image.new("L", (boy[0] * 4, boy[1] * 4), 0)
    ImageDraw.Draw(m).rounded_rectangle([0, 0, boy[0] * 4 - 1, boy[1] * 4 - 1], r * 4, fill=255)
    return m.resize(boy, Image.LANCZOS)


def cercevele(im, genislik, pay):
    """Pencereyi kendi yan şeridinin renginde bir zemine oturtur; beyaz sayfa zeminden ayrılıp öne çıkar."""
    renk = im.getpixel((20, im.height - 14))
    olcek = genislik / im.width
    boy = (genislik, round(im.height * olcek))
    x = round(SERIT * olcek)
    # İki yarı ayrı küçültülür; birlikte küçültülünce sınırda iki rengin karışımından bir çizgi kalıyor.
    serit = im.crop((0, 0, SERIT, im.height)).resize((x, boy[1]), Image.LANCZOS)
    sayfa = im.crop((SERIT, 0, *im.size)).resize((boy[0] - x, boy[1]), Image.LANCZOS)
    z = Image.new("RGB", (boy[0] + 2 * pay, boy[1] + 2 * pay), renk)
    z.paste(serit, (pay, pay))
    z.paste(sayfa, (pay + x, pay), yuvarlak(sayfa.size, round(genislik * 0.018)))
    z.putalpha(yuvarlak(z.size, round(genislik * 0.026)))
    return z


def belge_gorselleri():
    k = CIKTI / "sayfa"
    shutil.rmtree(k, ignore_errors=True)
    k.mkdir(parents=True)
    goruntu("sayfa", k, 1100, 740, 2)
    for p in sorted(k.glob("*.png")):
        cercevele(Image.open(p).convert("RGB"), 1480, 44).save(BELGE / f"{p.stem.removesuffix('-1100')}.webp", lossless=True, method=6)


def paylasim():
    """Bağlantı paylaşılınca görünen 1200x630 görsel."""
    kat = 2
    z = Image.new("RGB", (1200 * kat, 630 * kat), "#1737ff")
    im = Image.open(CIKTI / "sayfa" / "04-bulgu-1100.png").convert("RGB")
    sayfa = im.crop((SERIT, 0, *im.size))
    en = 700 * kat
    sayfa = sayfa.resize((en, round(sayfa.height * en / sayfa.width)), Image.LANCZOS)
    z.paste(sayfa, (560 * kat, 74 * kat), yuvarlak(sayfa.size, 26 * kat))
    d = ImageDraw.Draw(z)
    yazi = ImageFont.truetype(str(KOK / "varlik" / "texgyreheros-bold.otf"), 62 * kat)
    for i, s in enumerate(("Flaştaki Virüsü", "Temizler,", "Gizlenen", "Dosyaları Geri", "Getirir")):
        d.text((64 * kat, (68 + i * 64) * kat), s, "white", yazi)
    simge = Image.open(KOK / "varlik" / "simge.png").convert("RGBA").resize((60 * kat, 60 * kat), Image.LANCZOS)
    z.paste("white", (60 * kat, 492 * kat, 128 * kat, 560 * kat), yuvarlak((68 * kat, 68 * kat), 18 * kat))
    z.paste(simge, (64 * kat, 496 * kat), simge)
    d.text((146 * kat, 508 * kat), "Musallat Silici", "white", yazi.font_variant(size=31 * kat))
    z.resize((1200, 630), Image.LANCZOS).save(SITE / "paylasim.png", optimize=True)


def film():
    k = CIKTI / "film"
    shutil.rmtree(k, ignore_errors=True)
    k.mkdir(parents=True)
    goruntu("film", k)
    sure = dict(tuple(map(int, s.split("\t"))) for s in (k / "sureler.txt").read_text().splitlines())
    kareler = sorted(k.glob("kare-*.png"))

    # Tanıtım sayfası: yalnız beyaz sayfa. Yan şeridin yerini sitenin kendisi alır.
    ilk = Image.open(kareler[0]).convert("RGB")
    en, boy = ilk.width - SERIT, ilk.height
    giris = ["-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{en}x{boy}", "-r", str(KARE_HIZI), "-i", "-"]
    renk = ["-vf", "scale=out_color_matrix=bt709:out_range=tv", "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709"]
    kod = ["-c:v", "libx264", "-preset", "veryslow", "-crf", "21", "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an"]
    p = subprocess.Popen(["ffmpeg", "-y", "-v", "error", *giris, *renk, *kod, str(SITE / "tanitim.mp4")], stdin=subprocess.PIPE)
    for i, f in enumerate(kareler):
        ham = Image.open(f).convert("RGB").crop((SERIT, 0, ilk.width, boy)).tobytes()
        for _ in range(sure.get(i, 1)):
            p.stdin.write(ham)
    p.stdin.close()
    assert p.wait() == 0, "ffmpeg"
    ilk.crop((SERIT, 0, ilk.width, boy)).save(SITE / "tanitim-ilk.webp", lossless=True, method=6)

    # README: bütün pencere, saniyede 12 kare
    secilen, sureler = [], []
    for i, f in enumerate(kareler):
        adet = sure.get(i, 1)
        if adet == 1 and i % 2:
            sureler[-1] += 1000 // KARE_HIZI
            continue
        secilen.append(cercevele(Image.open(f).convert("RGB"), 1100, 36))
        sureler.append(adet * 1000 // KARE_HIZI)
    secilen[0].save(
        BELGE / "musallat-silici.webp", save_all=True, append_images=secilen[1:], duration=sureler, loop=0, lossless=True, method=4
    )
    toplam = sum(sure.get(i, 1) for i in range(len(kareler))) / KARE_HIZI
    print(f"film {toplam:.2f} sn")


if __name__ == "__main__":
    belge_gorselleri()
    paylasim()
    if "belge" not in sys.argv:
        film()
    for p in (*BELGE.iterdir(), *SITE.glob("tanitim*"), SITE / "paylasim.png"):
        print(f"{p.stat().st_size / 1024:8.0f} KB  {p.name}")

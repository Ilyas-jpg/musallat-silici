"""Tanıtım sayfasını ve belge sayfalarını üretir.

    pip install -r site/gereksinim.txt
    python site/uret.py            cikti/site klasörüne yazar

Belge sayfaları belgeler/*.md dosyalarından çıkar; aynı metin hem repoda hem sitede görünür.
"""

import html
import re
import shutil
import unicodedata
from pathlib import Path

import markdown

SITE = Path(__file__).resolve().parent
KOK = SITE.parent
CIKTI = KOK / "cikti" / "site"
ADRES = "https://ilyas-jpg.github.io/musallat-silici/"
REPO = "https://github.com/Ilyas-jpg/musallat-silici"

BELGELER = [
    ("kullanim", "Kullanım Kılavuzu"),
    ("sik-sorulanlar", "Sık Sorulanlar"),
    ("musallat-virusu", "MusaLLaT Virüsü"),
    ("nasil-calisir", "Nasıl Çalışır"),
    ("sinama", "Sınama"),
]


def surum():
    """Son sürüm numarası CHANGELOG.md'nin ilk başlığından okunur."""
    return re.search(r"^## (\d[\d.]*)", (KOK / "CHANGELOG.md").read_text(encoding="utf-8"), re.M).group(1)


def cengel(baslik, _ayrac="-"):
    """GitHub'ın başlıklara verdiği bağlantı adıyla aynısını üretir; belgelerdeki iç bağlantılar iki yerde de çalışır."""
    s = "".join(c for c in baslik.strip().lower() if c in " -_" or unicodedata.category(c)[0] in "LNM")
    return s.replace(" ", "-")


def baglanti(m):
    """Repo içi bağlantıyı sitedeki karşılığına çevirir."""
    hedef, _, isaret = html.unescape(m.group(1)).partition("#")
    isaret = "#" + isaret if isaret else ""
    if re.match(r"[a-z]+:", hedef) or not hedef:
        return m.group(0)
    if re.fullmatch(r"[a-z-]+\.md", hedef):
        return f'href="{hedef[:-3]}.html{isaret}"'
    return f'href="{REPO}/blob/main/{hedef.removeprefix("../")}{isaret}"'


def belge(ad):
    ham = (KOK / "belgeler" / f"{ad}.md").read_text(encoding="utf-8")
    ceviri = markdown.Markdown(extensions=["tables", "fenced_code", "sane_lists", "smarty", "toc"], extension_configs={"toc": {"slugify": cengel}})
    govde = re.sub(r'href="([^"]*)"', baglanti, ceviri.convert(ham))
    govde = govde.replace("<table>", '<div class="tablo"><table>').replace("</table>", "</table></div>")
    govde = re.sub(r"<p>(<img [^>]*?)\s*/?></p>", r'<figure>\1 loading="lazy" width="1568" height="1046"></figure>', govde)
    ozet = re.search(r"<p>(.*?)</p>", govde, re.S).group(1)
    ozet = html.unescape(re.sub(r"<[^>]+>", "", ozet)).replace("\n", " ")
    return govde, ozet if len(ozet) <= 158 else ozet[:155].rsplit(" ", 1)[0] + "…"


def doldur(sablon, **alan):
    t = (SITE / "sablon" / sablon).read_text(encoding="utf-8")
    for a, v in alan.items():
        t = t.replace("{{" + a + "}}", v)
    kalan = re.findall(r"\{\{\w+\}\}", t)
    assert not kalan, (sablon, kalan)
    return t


def main():
    shutil.rmtree(CIKTI, ignore_errors=True)
    shutil.copytree(SITE / "varlik", CIKTI / "varlik")
    shutil.copytree(KOK / "belgeler" / "gorseller", CIKTI / "gorseller", ignore=shutil.ignore_patterns("musallat-silici.webp"))
    ortak = {"surum": surum(), "repo": REPO, "indir": f"{REPO}/releases/latest/download/MusallatSilici.exe"}
    alt = doldur("alt.html", **ortak)

    ana = doldur("ana.html", alt=alt, adres=ADRES, **ortak)
    (CIKTI / "index.html").write_text(ana, encoding="utf-8", newline="\n")
    adresler = [ADRES]
    for ad, baslik in BELGELER:
        govde, ozet = belge(ad)
        gezinti = "\n".join(f'<li><a href="{a}.html"{" aria-current=page" if a == ad else ""}>{b}</a></li>' for a, b in BELGELER)
        sayfa = doldur("belge.html", alt=alt, baslik=baslik, ozet=html.escape(ozet, quote=True), govde=govde, gezinti=gezinti,
                       adres=f"{ADRES}{ad}.html", kaynak=f"{REPO}/blob/main/belgeler/{ad}.md", **ortak)  # fmt: skip
        (CIKTI / f"{ad}.html").write_text(sayfa, encoding="utf-8", newline="\n")
        adresler.append(f"{ADRES}{ad}.html")

    (CIKTI / "404.html").write_text(doldur("404.html", adres=ADRES), encoding="utf-8", newline="\n")
    (CIKTI / "sitemap.xml").write_text(
        '<?xml version="1.0" encoding="UTF-8"?>\n<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n'
        + "".join(f"<url><loc>{a}</loc></url>\n" for a in adresler)
        + "</urlset>\n",
        encoding="utf-8",
        newline="\n",
    )
    print(f"{len(adresler)} sayfa, {sum(p.stat().st_size for p in CIKTI.rglob('*') if p.is_file()) / 2**20:.1f} MB: {CIKTI}")


if __name__ == "__main__":
    main()

# Katkı

Bu, Claude ile yapılmış basit ve ücretsiz bir program; eksiği ve hatası olabilir. Düzeltmelere, önerilere ve yeni isteklere açığız. Yazmak için kod bilmeniz gerekmez:

- [Hata bildir](https://github.com/Ilyas-jpg/musallat-silici/issues/new?template=hata.yml)
- [Öneri ya da yeni istek](https://github.com/Ilyas-jpg/musallat-silici/issues/new?template=istek.yml)
- [Yanlış alarm](https://github.com/Ilyas-jpg/musallat-silici/issues/new?template=yanlis-alarm.yml)

## Derlemek

Windows ve [.NET SDK](https://dotnet.microsoft.com/download) (8 ya da üstü) yeterli. Program .NET Framework 4.5 için derlenir; başvurular ilk derlemede kendiliğinden iner.

```powershell
git clone https://github.com/Ilyas-jpg/musallat-silici
cd musallat-silici
dotnet build -c Release
```

Çıktılar `cikti` klasörüne düşer: `MusallatSilici.exe` dağıtılan program, `musallat-komut.exe` konsol sürümü, `goruntu.exe` arayüz sınaması.

## Sınamak

Python 3.10 ya da üstü gerekir.

```powershell
pip install -r test/gereksinim.txt
python test/calistir.py
```

Yaklaşık iki dakika sürer, gerçek virüs içermez ve bilgisayarınızın ayarlarına dokunmaz. Neyin nasıl sınandığı [belgeler/sinama.md](belgeler/sinama.md) sayfasında.

## Değişiklik Gönderirken

- **Önce sınama.** Düzelttiğiniz hatayı gösteren bir durum ekleyin; düzeltmeden önce kaldığını, sonra geçtiğini görün. Durumların çoğu `test/senaryo.py` içinde birkaç satırdır.
- **Suçlayan kural eklerken masumu düşünün.** Yeni bir tanıma kuralı, aynı kalıba uyan masum dosyaları da adıyla ele almalı. `test/masum_kur.py` böyle örneklerin listesidir.
- **Virüse ait adlar koda yazılmaz.** Dosya adı, adres ve kayıt yolu `kaynak/imza.txt` listesine eklenir. Programın içinde düz yazı olarak dururlarsa öteki antivirüsler bizi aradığımız virüs sanıyor; `izler` sınaması bunu denetler.
- **Kaynak sürücüye yazan kod girmez.** Kurtarma bölümü yalnız okur.
- **.NET Framework 4.5'in dışına çıkmayın.** Çıkarsanız derleme zaten durur.
- Kod Türkçe adlandırılmıştır. Yorum, kodun ne yaptığını değil neden öyle yaptığını anlatır.
- Biçim: C# için [CSharpier](https://csharpier.com), Python için `ruff format`.

Gerçek virüs dosyası göndermeyin; ayrıntı [SECURITY.md](SECURITY.md) içinde.

## Site ve Belgeler

`belgeler/` klasöründeki Markdown dosyaları hem repoda hem [tanıtım sayfasında](https://ilyas-jpg.github.io/musallat-silici/) görünür. Sayfayı yerelde üretmek için:

```powershell
pip install -r site/gereksinim.txt
python site/uret.py
```

## Lisans

Gönderdiğiniz katkı projenin lisansıyla ([GPL-3.0](LICENSE)) yayımlanır.

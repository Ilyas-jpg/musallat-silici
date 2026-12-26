# MusaLLaT Virüsü

"Musallat virüsü" ya da "musallat exe" diye anılan `MusaLLaT.exe`, flaş bellekle yayılan bir solucandır. Visual Basic 6 ile Türkiye'de yazılmıştır; 2009 dolaylarından beri okullarda, kırtasiyelerde ve fotokopicilerde görülür. Antivirüsler onu farklı adlarla tanır: Microsoft `Worm:Win32/Autorun.AHY`, Trend Micro `WORM_YAHLOVER.SM`, Dr.Web `Win32.HLLW.Autoruner1.5215`.

Bu sayfadaki bilgiler virüsün herkese açık geri çözümünden, üç laboratuvar raporundan ve antivirüs şirketlerinin kayıtlarından derlendi. Virüsün kendisi hiçbir bilgisayara indirilmedi.

## Dosyaları Şifrelemiyor

En yaygın yanlış bilgi bu. MusaLLaT'ın kodunda şifreleme yok. "Dosyalarımı şifreledi" dedirten iki şey var:

- Dosyalar **gizleniyor**; bellek dolu görünüyor ama içi boş.
- Windows'un dosya türü kayıtları **siliniyor**; Word, Excel ve resim dosyaları yerinde duruyor ama hiçbiri açılmıyor.

İkisi de geri döndürülebilir. Bir belgenin içi gerçekten şifrelenmişse o başka bir virüstür ve genellikle fidye notu bırakır.

## Flaş Bellekte

- Ana dizine `MusaLLaT.exe` ve `Özel Dosyalar.exe` adıyla kendini kopyalar.
- `autorun.inf` bırakır; eski Windows sürümlerinde bellek takılınca kendiliğinden çalışmak için.
- Her klasörün içine o klasörün adını taşıyan bir kopya koyar: `Ödevler\Ödevler.exe`. Simgesi klasöre benzediği için insanlar çift tıklar, virüs de böyle yayılır.
- Kopyalarken o adda bir dosya var mı diye bakar; yani belgelerin üzerine yazmaz.

Dosyaların gizlenmesi çoğunlukla aynı bellekte gezen **kısayol virüslerinin** işidir. Onlar belgeleri "gizli" ve "sistem" diye işaretler ya da adı görünmeyen bir klasöre taşıyıp yerine kısayol koyar. "Sistem" işareti konunca Özellikler penceresindeki Gizli kutusu soluklaşır ve elle kaldırılamaz. Antivirüs virüsü silse bile bu işaretler kalır.

## Bilgisayarda

- Kendini `%APPDATA%\MusaLLaT.exe` olarak kopyalar, Windows her açıldığında çalışmak için `…\CurrentVersion\Run` altına `MusaLLaT` adıyla kayıt yazar. Asıl zararlı bölüm yalnız buradan çalışınca devreye girer.
- Bulaştığı günü `%APPDATA%\Declare.ini` adlı gizli dosyaya yazar.
- Kayıt Defteri Düzenleyicisi'ni ve Komut İstemi'ni kapatır; Kullanıcı Hesabı Denetimi ile Windows Update'i devre dışı bırakır.
- `hosts` dosyasına yaklaşık 160 satır ekleyip antivirüs ve güncelleme sitelerini erişilmez yapar.
- Kayıt Defteri penceresi açılınca kendi başlangıç kaydını geçici olarak siler. Elle arayan kişi bu yüzden onu bulamaz; önce süreç durdurulmalı, sonra kayda bakılmalıdır.

### Saatli Bomba

Virüs, `Declare.ini` içindeki tarihten ileri bir gün hesaplar. O gün gelince masaüstündeki dosyaları siler ve 1.280 dolayında dosya türü kaydını silmeye çalışır.

İncelenen kopyada kayıt silen işlevin adı bozuktu (`OnudaSilloA`; Windows'ta böyle bir işlev yok), yani o kopyada bu adım çalışmıyor. Başka kopyalarda çalışabilir.

## Üstüne Binen Ramnit

2018'de incelenen bir MusaLLaT dosyasına ayrıca **Ramnit** bulaşmıştı. Ramnit program dosyalarına ve kayıtlı web sayfalarına (`.html`) kendini ekler. MusaLLaT görülen bir bellekte ona da bakmak gerekir; Musallat Silici web sayfalarındaki eklentiyi ayıklar, programlar için sizi uyarır.

## Nasıl Tanınır

| Belirti | Yer |
|---|---|
| `z 3 r 0 _ x` ya da `z3r0_x` | Dosyanın sürüm bilgisindeki yazar imzası |
| `MusaLLaT.exe`, `Declare.ini` | `%APPDATA%` |
| `MusaLLaT.exe`, `Özel Dosyalar.exe`, `autorun.inf` | Belleğin ana dizini |
| `<klasör adı>\<klasör adı>.exe`, hepsi aynı içerikte | Belleğin bütün klasörleri |
| `127.0.0.1` ile kapatılmış antivirüs adresleri | `C:\Windows\System32\drivers\etc\hosts` |

Laboratuvarlarda incelenmiş örneklerin SHA-256 özetleri:

```
d98ca9de107c1f0c55d62a48d2af195269d3bf2a164595e2e33d57b4ff975a2b
c965c7308ea7659180465a2746a984f03ccc6588421eb53c5e19b9b8e6eb303c
49a619149b838bad5286d4a23083117cbe042109e91db19bfdb8d142096b98e8
d4d391181df52ea7fd8d6785b2333545cf70512c9e9b6f53413cda0263da90fe
```

## Bulaşmasın Diye

- Fotokopicide belleği siz takın, belgeyi siz açın ya da dosyayı e-postayla gönderin.
- Dosya uzantılarını görünür yapın (Dosya Gezgini › Görünüm › Göster › Dosya adı uzantıları). Klasör sandığınız şeyin sonunda `.exe` yazıyorsa çift tıklamayın.
- Belleğin tek kopyanız olmasına izin vermeyin.

## Kaynaklar

- ANY.RUN çözümleme raporları: [d98ca9de…](https://any.run/report/d98ca9de107c1f0c55d62a48d2af195269d3bf2a164595e2e33d57b4ff975a2b/779d805d-1205-4724-848f-a0d5ef3023a8), [c965c730…](https://any.run/report/c965c7308ea7659180465a2746a984f03ccc6588421eb53c5e19b9b8e6eb303c/3735cb81-1522-4d9b-8bb2-519e4c0fecd8), [49a61914…](https://any.run/report/49a619149b838bad5286d4a23083117cbe042109e91db19bfdb8d142096b98e8/d4e6c9de-79d4-43ca-8a20-7fa1731868fd)
- Microsoft: [Worm:Win32/Autorun.AHY](https://www.microsoft.com/en-us/wdsi/threats/malware-encyclopedia-description?Name=Worm%3AWin32%2FAutorun.AHY&threatId=-2147277778)
- Trend Micro: [WORM_YAHLOVER.SM](https://www.trendmicro.com/vinfo/us/threat-encyclopedia/malware/worm_yahlover.sm)
- Dr.Web: [Win32.HLLW.Autoruner1.5215](https://vms.drweb.com/virus/?i=1649713)
- Virüsün Visual Basic geri çözümü GitHub'da herkese açık duruyor. Merakla indirilmesin diye bağlantısı verilmedi.

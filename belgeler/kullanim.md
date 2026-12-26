# Kullanım Kılavuzu

Program tek dosyadır, kurulmaz. `MusallatSilici.exe` dosyasını [indirip](https://github.com/Ilyas-jpg/musallat-silici/releases/latest) çift tıklamanız yeterli. Sol tarafta dört sayfa vardır; çoğu kişiye ilki yeter.

Program veri kaybına karşı defalarca sınandı, yine de kullanımından doğan **sorumluluk tamamen size aittir**. Kaybını göze alamayacağınız dosyalarda önce [bir uzmana danışın](sik-sorulanlar.md#ne-zaman-bir-uzmana-gitmeliyim).

## Tarayıcı ya da Windows Uyarırsa

Dosya yeni olduğu için tarayıcı daha indirirken durdurabilir. Chrome "Bu dosya çok indirilen bir dosya olmadığı için tehlikeli olabilir" derse indirilenler listesinde dosyaya, sonra **Şüpheli dosyayı indir**'e basın. Edge "yaygın olarak indirilen bir dosya değil" derse dosyanın yanındaki üç noktadan **Sakla**'yı, ardından **Daha fazla göster** altındaki **Yine de sakla**'yı seçin. Bunu yalnız dosyayı bu projenin sayfasından indirdiyseniz yapın.

Programın dijital imzası olmadığı için Windows da mavi bir pencereyle "Windows kişisel bilgisayarınızı korudu" diyebilir. **Ek bilgi** yazısına, ardından **Yine de çalıştır** düğmesine basın. İndirdiğiniz dosyanın gerçekten bu projeden çıktığını doğrulamak isterseniz yöntemi [Sık Sorulanlar](sik-sorulanlar.md#dosyanın-gerçek-olduğunu-nasıl-anlarım) sayfasında.

Yönetici hesabındaysanız Windows bir de izin sorar. "Evet" derseniz program bilgisayarın kendi ayarlarını da onarabilir. İzin veremiyorsanız sorun değil: flaş bellek yönetici izni olmadan da temizlenir.

## Tara ve Temizle

![Sürücü seçme sayfası](gorseller/01-sec.webp)

1. Flaşı takın. Listeye kendiliğinden gelir ve seçilir; birden çok bellek takılıysa istediklerinizi işaretleyin. Belleğin yalnız bir klasörüne bakmak isterseniz **Klasör Seç**'i kullanın.
2. **Taramayı Başlat**'a basın. Bu aşamada hiçbir dosya değişmez, yalnız bakılır. Flaş bellek birkaç saniye, bilgisayarın diski birkaç dakika sürer; istediğiniz an durdurabilirsiniz.

![Bulgu listesi](gorseller/04-bulgu.webp)

3. Bulunanlar gruplar hâlinde gelir. Her satırın altında neden orada olduğu yazar. Programın emin olduğu ögeler işaretlidir; emin olamadıkları işaretsiz gelir ve karar size kalır.
4. **Temizle ve Dosyaları Göster**'e basın. Virüs dosyaları karantinaya alınır, gizlenmiş dosyalar görünür olur. İş bitince program aynı yeri yeniden tarayıp sonucu doğrular.

![Sonuç sayfası](gorseller/05-sonuc.webp)

Yan şeridin rengi durumu söyler: mavi bekliyor, kırmızı virüs var, yeşil iş tamam.

**Aşı kutusu** işaretliyse temizlikten sonra belleğe virüsün kullandığı adlarda birkaç gizli klasör bırakılır. MusaLLaT kendini hep aynı adlarla kopyaladığı için o belleğe bir daha yerleşemez. Klasörleri görürseniz silmeyin.

## Gizlenenleri Göster

Virüsü başka bir program daha önce silmişse bellek temiz görünür ama dosyalar gizli kalır. Bu sayfa yalnız onları arar: gizli ve sistem işaretli dosyaları, adı görünmeyen klasöre taşınmış belgeleri ve Çöp Kutusu kılığına sokulmuş klasörleri bulup eski hâline getirir.

Windows'un kendi gizli dosyalarına dokunulmaz.

## Silinenleri Kurtar

![Kurtarma sayfası](gorseller/11-kurtar.webp)

Dosyalar gizli de değilse silinmiştir. **O belleğe yeni dosya atmayın;** silinen dosyanın yeri boş sayılır, üstüne yazılan her şey geri dönme şansını azaltır.

1. Dosyaların durduğu sürücüyü seçin. Bu sürücü yalnız okunur, üzerine hiçbir şey yazılmaz.
2. Kurtarılanların konacağı klasör başka bir diskte olmalı; program uygun bir yer önerir, **Değiştir** ile siz de seçebilirsiniz.
3. **Kurtarmayı Başlat**'a basın.

İki seçenek vardır:

- **Adı kaybolmuş dosyaları da ara:** bütün boş alanı okur, büyük bellekte uzun sürer. Bellek biçimlendiyse ya da aradığınız dosya ilk aramada çıkmadıysa açık olmalı.
- **Silinmemiş dosyaları da al:** bellek boş görünüyorsa ya da Windows "biçimlendirmeniz gerekiyor" diyorsa işaretleyin.

Bulunan dosyalar türüne göre açılıp denetlenir ve klasörlere ayrılır:

| Klasör | Anlamı |
|---|---|
| Silinmiş Dosyalar | Adıyla ve klasörüyle geri gelenler |
| Adı Kaybolanlar | İçeriği sağlam, adı bellekten silinmiş olanlar; türüne göre numaralanır |
| Yarım Kalanlar | Bir bölümünün üzerine yazılmış olabilir; açılıp bakılmalı |
| Kurtarma Listesi | Bulunan her dosyanın durumu ve alınmadıysa nedeni (Excel'de açılır) |

Programlar ve kısayollar virüs taşıyabileceği için kurtarılmaz; kaç tane atlandığı söylenir.

## Yapılanı Geri Al

Her temizlik kaydedilir. Beklemediğiniz bir şey olduysa buradan tek düğmeyle geri alabilirsiniz. Kesin virüs olan dosyalar karantinada kalır. Yanlışlıkla alınmış tek bir dosyayı **Karantinayı Göster** ile yerine koyabilirsiniz.

Bellek başka bir sürücü harfiyle takılsa da tanınır. Yerine başka bir bellek takılıysa ona dokunulmaz.

## Karşılaşabileceğiniz İletiler

| İleti | Ne yapmalı |
|---|---|
| Bellek Yazmaya Karşı Kilitli | Belleğin yanında küçük bir kilit anahtarı varsa açın. Anahtar yoksa bellek arızalanıyor olabilir: dosyalarınızı kopyalayıp belleği değiştirin. |
| Sürücü Açılamadı | Windows biçimlendirmek isterse kabul etmeyin. Önce **Silinenleri Ara** ile dosyalarınızı alın. |
| Yönetici İzni Gerekiyor | Bilgisayarın kendi ayarları ve kendi diski için gerekir. Okul ya da iş yeri bilgisayarındaysanız belleği kendi bilgisayarınızda deneyin. |
| Bu Klasöre Yazılamıyor | Windows'un klasör koruması ya da antivirüs, kurtarılanların konacağı klasörü kapatmış. Başka bir klasör seçin. |
| Bellek Çıkarıldı | İş yarıda kaldı ama yapılanlar kayıtlı. Belleği yeniden takıp baştan başlatın. |

## Temizlikten Sonra

- Belleği taktığınız **öteki bilgisayarlara** da bakın. Virüs oradaysa bellek ilk takışta yeniden bulaşır.
- Bilgisayarın kendisinde de virüs bulunduysa bilgisayarı yeniden başlatın.
- Word ya da Excel dosyaları hâlâ açılmıyorsa Windows Ayarları'ndaki uygulama listesinden Office'i bir kez onarın.
- Ramnit uyarısı aldıysanız antivirüsünüzle tam tarama yapın; o virüs programların içine girer ve onlardan ayıklanması ayrı bir iştir.

Programı kaldırmak için dosyayı silmeniz yeterli. Karantina ve kayıtlar `C:\ProgramData\MusallatSilici` (yönetici olarak çalıştırıldıysa) ya da `%LOCALAPPDATA%\MusallatSilici` klasöründe durur; geri alma gereği kalmadıysa silebilirsiniz.

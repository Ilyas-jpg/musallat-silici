# Nasıl Çalışır

Bu sayfa kararların nedenini anlatır. Koda bakacaklar için dosya haritası en altta.

## Üç Kural

Bütün tasarım üç kurala dayanır:

1. **Emin değilse seçmez.** Masum bir dosyayı suçlamak, bir virüsü kaçırmaktan daha kötü bir hatadır; insanlar o düğmeye güvenerek basıyor.
2. **Yapmadan önce yazar.** Her değişikliğin tersi, değişiklik yapılmadan önce kayda geçer. Bellek işin ortasında çekilse bile ne yapıldığı bellidir.
3. **Bilmiyorsa söyler.** Bir klasör açılamadıysa "virüs yok" denmez. Bir dosyanın içeriği karışmış olabilirse "sağlam" denmez.

## Virüsü Nasıl Tanır

Dosya adı tek başına kanıt sayılmaz. Güçlüden zayıfa:

| Kanıt | Sonuç |
|---|---|
| Virüsü yazan kişinin sürüm bilgisine bıraktığı imza | Kesin |
| Laboratuvarda incelenmiş örnekle birebir aynı içerik | Kesin |
| Ramnit'in programlara eklediği `.rmnet` bölümü, web sayfalarına eklediği betik | Kesin |
| Aynı programın, farklı klasörlerde o klasörlerin adıyla durması | Güçlü; yalnız aşağıdaki ayıklamalardan sonra |
| Klasör simgeli kısayolun gizli bir dosyayı çalıştırması | Güçlü |
| Gizlenmiş klasörün ya da belgenin yerine geçmiş program | Yanında başka iz varsa güçlü, yoksa yalnız şüpheli |

Çoğalma kuralı adı bilinmeyen virüsleri de yakalar ama en çok yanılabilecek kural da odur. Şunlar ayıklanır: Windows'un güvendiği imzayı taşıyanlar; aynı motorla yapılmış oyunlar (yanlarında kendi veri klasörü ve kitaplığı olur); hizmet sarmalayıcıları; aynı oynatıcıyla hazırlanmış ders programları.

**Şüpheli** ögeler listede işaretsiz gelir. Nedeni altında yazar, karar kullanıcınındır.

### Aranan Adlar Nerede Durur

Aranan adlar, adresler ve kayıt yolları `kaynak/imza.txt` dosyasında okunur hâlde durur, programa ise sıkıştırılarak girer. Nedeni öteki antivirüsler: 1.1 sürümünde liste programın içinde düz yazıydı ve 69 antivirüsten 13'ü bu programı, aradığı virüs sandı. Sözgelimi ClamAV'ın kuralı yalnızca şu: içinde `MusaLLaT.exe` yazan her program virüstür. Antivirüsler kendi listelerini de bu yüzden düz yazı olarak saklamaz. 1.2'de suçlayan kalmadı.

## Gizlenmiş Dosyalar

Flaş bellekte bir belgenin gizli olmasının olağan bir nedeni yoktur; hepsi seçili gelir. Bilgisayarda ise kişi kendisi gizlemiş olabilir: virüs izi yoksa gösterilir ama seçilmez.

Aranan kalıplar: gizli ve sistem işaretleri; adı yalnız boşluk ya da görünmez karakter olan klasörler; `{645FF040-…}` gibi bir kimlikle Çöp Kutusu kılığına sokulmuş klasörler; Çöp Kutusu adı taşıyan klasöre taşınmış belgeler. Windows'un, Mac ve Android'in belleğe kendi koyduğu gizli ögelere dokunulmaz.

Adı görünmeyen klasördeki dosyalar bir üst klasöre çıkarılırken aynı adda dosya varsa üzerine yazılmaz, numara verilir.

## Temizlik Sırası

1. Çalışan virüs süreçleri durdurulur. Yalnız tam olarak o dosyadan başlamış süreçlere dokunulur.
2. Dosyalar **karantinaya** alınır: içerik çalışamayacak biçimde kodlanır, geri okunup doğrulanır, ondan sonra yerinden kaldırılır.
3. Başlangıç kayıtları, kapatılmış Windows araçları, dosya türü kayıtları ve `hosts` dosyası onarılır.
4. Gizlenen dosyalar görünür yapılır; işaretin gerçekten kalktığı geri okunarak doğrulanır.
5. İstenirse aşı konur: virüsün kullandığı adlarda, içi dolu gizli klasörler. O adda klasör varken Windows aynı adla dosya oluşturmaya izin vermez.
6. Aynı yer yeniden taranır.

Taramayla temizlik arasında içeriği değişmiş dosyaya dokunulmaz. Belleğin seri numarası da tutulur; araya başka bir bellek takılırsa iş durur.

Karantina ve kayıtlar yönetici olarak çalışıldıysa `C:\ProgramData\MusallatSilici` altındadır ve oraya yalnız yöneticiler yazabilir. Yoksa bilgisayardaki sınırlı bir kullanıcı, geri alma düğmesine sahte bir kayıt hazırlayabilirdi.

## Silinen Dosyaları Kurtarma

Sürücü ham olarak ve yalnız okunmak üzere açılır; kodda bu sürücüye yazan bir yol yoktur. FAT12, FAT16, FAT32, exFAT ve NTFS desteklenir. Sırasıyla:

1. **Silinmiş klasör kayıtları** okunur. FAT32'de Windows silerken dosyanın başlangıç yerinin yarısını sıfırlar; olası bütün yerler içerikle sınanır.
2. **Çöp kutusu kayıtları** eşleştirilir; kutudan geçmiş dosya özgün adı ve klasörüyle gelir.
3. **Sahipsiz alan** aranır. Bellek işlem bitmeden çekildiyse dosyanın yeri dolu görünür ama hiçbir klasöre bağlı değildir. Böyle dosyalar kendi zincirleri izlenerek alınır; Windows'un onarım sonrası bıraktığı `FILE0000.CHK` dosyaları da öyle.
4. **İçerik imzaları** aranır: adı kaybolmuş fotoğraf, video, PDF ve Office dosyaları.

### "Sağlam" Ne Demek

Dosyanın açılması yetmez. Her dosya türüne göre baştan sona denetlenir: Office ve ZIP dosyalarında bütün parçaların sağlama toplamı, PDF'te dizindeki her nesnenin yeri ve sıkıştırılmış akışlar, fotoğraf ve videoda yapının tamamı.

İki silinmiş dosya aynı yeri sahipleniyorsa hangisinin içeriğinin orada durduğu her zaman anlaşılamaz. O zaman yalnız sağlama toplamı tutan dosyaya "sağlam" denir, ötekiler **Yarım Kalanlar**'a konur. Denetlenemeyen türler (MP3, RAR gibi) ayrıca belirtilir.

### Arızalı Bellek

Okuma hatası veren yer küçük parçalarla yeniden denenir; tek bozuk sektör çevresindeki sağlam veriyi götürmez. Arızalar çoğalınca zorlanmaz, çünkü ölmekte olan belleği zorlamak kalan dosyaları da tehlikeye atar.

## Yönetici Olarak Çalışırken

Program yönetici izniyle çalışabildiği için başkasının hazırladığı tuzaklara karşı da korunur: bağlantı klasörleri izlenmez, geçici dosyalar tahmin edilebilir adla açılmaz, silinecek dosya önce tutamaçla açılıp denetlenir ve aynı tutamaçla silinir, kitaplıklar yalnız `System32`'den yüklenir.

## Dosya Haritası

| Dosya | İçinde |
|---|---|
| `kaynak/Win32.cs` | Uzun yol, tutamaç, imza doğrulama, sürücü bilgisi |
| `kaynak/imza.txt`, `ImzaListesi.cs` | Aranan adlar, adresler ve kayıt yolları; listeyi açan bölüm |
| `kaynak/Imza.cs` | Dosyanın kimliği, `autorun.inf`, kısayol, `hosts` ve Ramnit çözümleme |
| `kaynak/Tarayici.cs` | Gezinti ve hüküm |
| `kaynak/Temizleyici.cs` | Karantina, onarım, aşı, geri alma |
| `kaynak/Kurtarma.cs` | FAT, exFAT, NTFS okuma ve içerik araması |
| `kaynak/Denet.cs` | Dosyaları türüne göre denetleme |
| `kaynak/Ortam.cs` | Kullanıcı klasörleri, karantina yeri; sınamalarda sahte bilgisayar |
| `kaynak/Komut.cs` | Komut satırı |
| `kaynak/Pencere*.cs`, `Pencere.xaml`, `Harita.cs` | Arayüz |

Program .NET Framework 4.5 ile yazıldı, çünkü Windows 8'den beri her bilgisayarda hazır geliyor: indiren kişi hiçbir şey kurmuyor.

## Komut Satırı

Disk imajından kurtarmak ya da betikle çalıştırmak için penceresiz sürüm de var. `dotnet build komut -c Release` ile derlenir, `cikti\musallat-komut.exe` olarak çıkar:

```
musallat-komut tara <sürücü ya da klasör>...
musallat-komut temizle <sürücü ya da klasör>... [--asi]
musallat-komut goster <sürücü ya da klasör>...
musallat-komut geri-al <oturum klasörü>
musallat-komut kurtar <\\.\E: ya da imaj> <hedef klasör> [--hizli] [--belgeler] [--hepsi]
```

`--hizli` yalnız klasör kayıtlarına bakar, `--belgeler` yalnız belge, görsel ve video arar, `--hepsi` silinmemiş dosyaları da alır.

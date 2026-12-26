# Musallat Silici

**Flaş bellekteki MusaLLaT virüsünü temizler, gizlenen ve silinen dosyaları geri getirir.** Windows için ücretsiz, kurulum istemeyen tek dosya.

**[İndir](https://github.com/Ilyas-jpg/musallat-silici/releases/latest/download/MusallatSilici.exe)** (0,5 MB) · [Tanıtım sayfası](https://ilyas-jpg.github.io/musallat-silici/) · [Kullanım kılavuzu](belgeler/kullanim.md) · [Sık sorulanlar](belgeler/sik-sorulanlar.md) · [English](README.en.md)

![Programın ekranı: flaş taranıyor, virüsler bulunuyor, temizleniyor ve dosyalar geri geliyor](belgeler/gorseller/musallat-silici.webp)

<sub>Programın kendi ekranları, örnek verilerle.</sub>

## Bellek Dolu Ama Klasör Boşsa

Okuldan, kırtasiyeden ya da fotokopiciden dönen flaşı takıyorsunuz. Belgeler yok, yerlerinde klasör simgeli `.exe` dosyaları ya da kısayollar var. Oysa bellek hâlâ dolu görünüyor.

Dosyalarınız büyük olasılıkla silinmedi, **gizlendi**. Virüs onları "gizli" ve "sistem" diye işaretliyor; Özellikler penceresindeki Gizli kutusu da soluklaştığı için elle geri açılamıyor. Antivirüs virüsü silse bile dosyalar gizli kalıyor. Bu program ikisini birlikte yapar: virüsü temizler, dosyaları görünür hâle getirir.

## Baştan Söyleyelim

Bu, Claude ile yapılmış **basit ve ücretsiz bir programdır**; profesyonel bir güvenlik ürünü değildir ve öyleymiş gibi davranmaz.

Önceliğiniz her zaman güncel, **profesyonel bir antivirüs programı** ve gerektiğinde **yetkin bir siber güvenlik uzmanı** olmalı. Özellikle iş yeri ya da okul ağına yayılmış bir virüste, fidye notu gördüğünüzde ve tek kopyası o bellekte duran, kaybını göze alamayacağınız dosyalarda önce bir uzmana danışın.

**Sorumluluk tamamen kullanıcıya aittir.** Program veri kaybı ihtimaline karşı defalarca sınandı, yine de hiçbir garanti verilmez. Veri kaybı dahil, kullanımından doğabilecek zararlardan programı hazırlayan, yayımlayan ve katkıda bulunanlar sorumlu tutulamaz. Programı çalıştıran bunu kabul etmiş sayılır.

Eksiği ve hatası olabilir. **Düzeltmelere, önerilere ve yeni isteklere açığız:** [buradan yazmanız](https://github.com/Ilyas-jpg/musallat-silici/issues/new/choose) yeterli, kod bilmeniz gerekmez. GitHub hesabınız yoksa [ilyassaltay.com](https://ilyassaltay.com) üzerinden de ulaşabilirsiniz.

## Neler Yapar

<table>
<tr>
<td width="50%" valign="top"><img src="belgeler/gorseller/04-bulgu.webp" alt="Bulgu listesi"><br><b>Tara ve Temizle</b><br>Virüsleri, gizlenmiş dosyaları ve bozulmuş Windows ayarlarını birlikte arar. Her bulgunun altında nedeni yazar; emin olamadığını seçmez.</td>
<td width="50%" valign="top"><img src="belgeler/gorseller/02-gizli.webp" alt="Gizlenenleri Göster sayfası"><br><b>Gizlenenleri Göster</b><br>Virüsü başka bir program daha önce silmişse geriye kalan gizli dosyaları açar, adı görünmeyen klasörleri düzeltir.</td>
</tr>
<tr>
<td valign="top"><img src="belgeler/gorseller/12-kurtarma-sonuc.webp" alt="Kurtarma sonucu"><br><b>Silinenleri Kurtar</b><br>Silinmiş dosyaları arar, türüne göre açıp denetler; sağlam olanla yarım kalanı ayırır. Aradığı sürücüye hiçbir şey yazmaz.</td>
<td valign="top"><img src="belgeler/gorseller/13-geri.webp" alt="Yapılanı Geri Al sayfası"><br><b>Yapılanı Geri Al</b><br>Virüs dosyaları silinmez, karantinaya alınır. Yanlış giden bir şey olursa bütün işlem tek düğmeyle geri döner.</td>
</tr>
</table>

Kurulmaz, internete bağlanmaz, hiçbir yere veri göndermez.

## Nasıl Kullanılır

1. Flaşı takın ve programı açın. Bellek kendiliğinden listelenir ve seçilir.
2. **Taramayı Başlat**'a basın. Bu aşamada hiçbir dosya değişmez.
3. Listeye göz atıp **Temizle ve Dosyaları Göster**'e basın. İş bitince program yeniden tarayıp sonucu doğrular.

Virüs yok ama klasörler boş görünüyorsa *Gizlenenleri Göster*, dosya orada da çıkmazsa *Silinenleri Kurtar* sayfasını kullanın. Silinmiş dosya arıyorsanız o belleğe yeni dosya atmayın. Ekran ekran anlatım [kullanım kılavuzunda](belgeler/kullanim.md).

> **Tarayıcı ya da Windows uyarı verirse:** Programın dijital imzası yok ve dosya henüz az indirildi. "Windows kişisel bilgisayarınızı korudu" penceresinde **Ek bilgi**, sonra **Yine de çalıştır** deyin; tarayıcıda ne yapılacağı [kılavuzda](belgeler/kullanim.md#tarayıcı-ya-da-windows-uyarırsa). Dosyanın gerçekten bu kaynaktan derlendiğini [nasıl doğrulayacağınız](belgeler/sik-sorulanlar.md#dosyanın-gerçek-olduğunu-nasıl-anlarım) ayrıca anlatıldı.

## Neler Denendi

| Deneme | Sonuç |
|---|---|
| Sahte enfekte bilgisayar ve flaş | 26 belgenin tamamı korundu, bütün virüs taklitleri temizlendi, geri alınca her şey birebir eski hâline döndü |
| 36 zor durum | Temizlik sürerken çekilen, yazmaya kapalı, antivirüsün kilitlediği, çok uzun adlı… 36'sı da geçti |
| Gerçek Windows diskleri | FAT16, FAT32, exFAT ve NTFS diskler Windows'a biçimletilip silindi, işin ortasında çekildi, yerine yanlış bellek takıldı; üç ayrı Windows'ta doğru davrandı |
| Gerçek arızalı bir flaş | Daha önce elle kurtarılmış 567 belgenin tamamı bulundu; "sağlam" denen 577 belgenin hepsi başka programlarla da açıldı |
| Öteki antivirüsler | 1.3 sürümünü [VirusTotal'daki 70 antivirüsün hiçbiri](https://www.virustotal.com/gui/file/73634162e24d7439269dc8700513defbad6e3ceff5be53f6d3f9ac2ac3378a3b) suçlamadı |
| Yanlış suçlama | Dört ayrı bilgisayarın disklerinde 6,7 milyon dosyaya bakıldı, hiçbir masum dosya suçlanmadı |

Denemeler virüsün kendisiyle değil, yaptıklarını taklit eden zararsız dosyalarla yapıldı. Nasıl sınandığı ve **neyin denenmediği** [Sınama](belgeler/sinama.md) sayfasında.

## Belgeler

- [Kullanım Kılavuzu](belgeler/kullanim.md): sayfa sayfa anlatım, karşılaşılabilecek iletiler
- [Sık Sorulanlar](belgeler/sik-sorulanlar.md): Windows uyarısı, SSD, biçimlenmiş bellek, doğrulama
- [MusaLLaT Virüsü](belgeler/musallat-virusu.md): virüs ne yapıyor, ne yapmıyor, nasıl tanınıyor
- [Nasıl Çalışır](belgeler/nasil-calisir.md): kararların nedeni, kurtarma motoru, dosya haritası
- [Sınama](belgeler/sinama.md): ne denendi, ne denenmedi, kendiniz nasıl koşarsınız

## Kaynaktan Derlemek

Windows ve [.NET SDK](https://dotnet.microsoft.com/download) (8 ya da üstü) yeterli:

```powershell
git clone https://github.com/Ilyas-jpg/musallat-silici
cd musallat-silici
dotnet build -c Release
```

Program `cikti\MusallatSilici.exe` olarak çıkar. Katkı için [KATKI.md](KATKI.md), sürüm notları için [CHANGELOG.md](CHANGELOG.md).

## Künye ve Lisans

Araştırması, kodu ve belgeleri [Claude](https://claude.com) (Anthropic) ile hazırlandı. Yayına alan: [İlyas Saltay](https://ilyassaltay.com).

[GPL-3.0](LICENSE) ile lisanslanmış özgür yazılımdır: kullanabilir, inceleyebilir, değiştirebilir ve paylaşabilirsiniz; değiştirip dağıtırsanız kaynağını da aynı lisansla açmanız gerekir. Program hiçbir garanti verilmeden, olduğu gibi sunulur; kullanım sorumluluğu kullanıcıya aittir. Gömülü yazı tipinin lisansı [UCUNCU-TARAF.md](UCUNCU-TARAF.md) dosyasında.

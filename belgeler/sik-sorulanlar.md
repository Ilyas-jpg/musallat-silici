# Sık Sorulanlar

## Dosyalarım silindi mi, gizlendi mi?

Belleğin özelliklerine bakın. "Kullanılan alan" doluysa ama klasör boş görünüyorsa dosyalar büyük olasılıkla gizlenmiştir; **Gizlenenleri Göster** onları birkaç saniyede geri getirir. Kullanılan alan da boşsa silinmişlerdir; **Silinenleri Kurtar** sayfasını deneyin ve o belleğe yeni dosya atmayın.

## Dosyalarım şifrelendi mi?

MusaLLaT dosya şifrelemez. Belgeler yerinde durduğu hâlde açılmıyorsa Windows'un dosya türü kayıtları silinmiştir, program bunları onarır. Belge gerçekten şifrelenmişse bu fidye isteyen başka bir virüstür. Musallat Silici böyle dosyaları ayrıca gösterir ama şifresini çözemez. O dosyaları silmeyin: bazı fidye virüslerinin anahtarı sonradan yayımlanıyor.

## Neden "Windows kişisel bilgisayarınızı korudu" diyor?

Programın dijital imzası yok. İmza sertifikası her yıl ücretli yenilenen bir belge; ücretsiz ve gelirsiz bir projede şimdilik yok. **Ek bilgi**, sonra **Yine de çalıştır** ile açılır. Kaynak kodunun tamamı açık; dosyanın bu koddan derlendiğini aşağıdaki gibi doğrulayabilirsiniz.

## Tarayıcı neden "tehlikeli olabilir" diyor?

Aynı nedenden: imzasız ve henüz az indirilmiş bir dosya. Chrome ve Edge bu uyarıyı dosyada bir şey bulduğu için değil, onu tanımadığı için verir. Yine de temkinli olmakta haklısınız; dosyayı yalnız bu projenin sayfasından indirin ve isterseniz aşağıdaki yöntemle doğrulayın. Tarayıcıda hangi düğmeye basılacağı [Kullanım Kılavuzu](kullanim.md#tarayıcı-ya-da-windows-uyarırsa) sayfasında.

## Dosyanın gerçek olduğunu nasıl anlarım?

Yayınlanan dosya elle yüklenmez; GitHub'ın kendi makinesinde bu projenin kaynağından derlenir. Önce indirdiğiniz yere bakın: tek adres [projenin sürümler sayfası](https://github.com/Ilyas-jpg/musallat-silici/releases).

Sürüm notunda dosyanın SHA-256 özeti yazar. PowerShell'de kendi dosyanızın özetini alıp karşılaştırabilirsiniz:

```powershell
Get-FileHash .\MusallatSilici.exe
```

[GitHub CLI](https://cli.github.com) kuruluysa dosyanın hangi kaynaktan, hangi derlemede çıktığını imzalı kayıttan da okuyabilirsiniz:

```powershell
gh attestation verify .\MusallatSilici.exe --repo Ilyas-jpg/musallat-silici
```

## Çift tıklıyorum, hiç açılmıyor

Windows 11'de **Akıllı Uygulama Denetimi** açıksa imzasız programların açılmasına izin verilmez ve "Yine de çalıştır" düğmesi de görünmez. Durumuna Windows Güvenliği › Uygulama ve tarayıcı denetimi sayfasından bakabilirsiniz. Bu korumayı yalnız bu program için kapatmanızı önermeyiz; belleği başka bir bilgisayarda temizlemek daha doğru.

Windows 7'de .NET Framework 4.5 ya da üstü yoksa program açılırken bunu söyler. Microsoft'un sitesinden ücretsiz kurulur.

## Hangi Windows sürümlerinde çalışır?

Windows 8, 8.1, 10 ve 11'de kurulum gerektirmeden; 32 ve 64 bit. Windows 7'de .NET Framework 4.5 ve üstü gerekir. Neyin nerede gerçekten denendiği, neyin denenmediği [Sınama](sinama.md) sayfasında yazıyor.

## Antivirüsüm bu programı virüs sanıyor

1.1 sürümünde bazıları böyle diyordu: program, aradığı virüsün adlarını içinde düz yazı olarak taşıdığı için onu virüsün kendisi sanıyorlardı. 1.2'de düzeldi; 1.3'ü de yayınlandığı gün [VirusTotal'daki 70 antivirüsün hiçbiri](https://www.virustotal.com/gui/file/73634162e24d7439269dc8700513defbad6e3ceff5be53f6d3f9ac2ac3378a3b) suçlamadı. Eski sürüm sizdeyse [yenisini indirin](https://github.com/Ilyas-jpg/musallat-silici/releases/latest).

Antivirüsler kurallarını her gün değiştirir, bu yüzden ileride yine uyaran çıkabilir. O zaman dosyanın özetini yukarıdaki yöntemle doğrulayın; tutuyorsa antivirüsünüze yanlış alarm bildirimi gönderebilir ve [bize de haber verebilirsiniz](https://github.com/Ilyas-jpg/musallat-silici/issues/new/choose).

## Antivirüs yerine geçer mi?

Hayır. Bu, Claude ile yapılmış basit ve ücretsiz bir program; profesyonel bir güvenlik ürünü değil. MusaLLaT ve ona benzeyen flaş bellek virüslerinin bıraktığı dağınıklığı toplar, o kadar. Önceliğiniz güncel, profesyonel bir antivirüs programı olmalı ve o program açık kalmalı.

## Ne zaman bir uzmana gitmeliyim?

- Virüs iş yerinin ya da okulun birden çok bilgisayarına yayıldıysa
- Ekranda fidye notu gördüyseniz ya da belgelerin içi gerçekten şifrelenmişse
- Kaybını göze alamayacağınız dosyaların tek kopyası o bellekteyse
- Bellek ses çıkarıyor, ısınıyor ya da takılınca hiç görünmüyorsa

Bu durumlarda önce yetkin bir siber güvenlik uzmanına ya da veri kurtarma laboratuvarına danışın; belleği o zamana kadar kullanmayın.

## Masum bir dosyamı siler mi?

Hiçbir şey onayınız olmadan değişmez ve virüs dosyaları silinmez, karantinaya alınır. **Yapılanı Geri Al** sayfasından tek düğmeyle geri dönebilirsiniz. Tek istisna, antivirüsünüzün o anda kilitlediği virüs dosyasıdır: içi okunamadığı için yedeği alınamaz ve doğrudan silinir. Bu dosyalar listede ayrıca belirtilir.

## Dosyama zarar gelirse sorumluluk kimde?

Tamamen kullanıcıda. Program veri kaybı ihtimaline karşı defalarca sınandı, yine de hiçbir garanti verilmez. Veri kaybı dahil, kullanımından doğabilecek zararlardan programı hazırlayan, yayımlayan ve katkıda bulunanlar sorumlu tutulamaz. Programı çalıştıran bunu kabul etmiş sayılır. Kaybını göze alamayacağınız dosyaların tek kopyası o bellekteyse önce [bir uzmana danışın](#ne-zaman-bir-uzmana-gitmeliyim).

## Bilgilerimi bir yere gönderiyor mu?

Hayır. Program internete bağlanmaz, güncelleme denetimi yapmaz, kullanım bilgisi toplamaz. Beklenmeyen bir hata olursa ayrıntıyı yalnız kendi bilgisayarınızdaki geçici klasöre yazar.

## SSD'den silinen dosya neden gelmiyor?

SSD diskler silinen verinin yerini kısa sürede kendileri temizler; hiçbir program onu geri getiremez. Flaş bellekte, hafıza kartında ve eski tip disklerde böyle bir şey olmadığı için şans çok daha yüksektir.

## Belleği yanlışlıkla biçimlendirdim, dosyalar gelir mi?

Hızlı biçimlendirme içeriği silmez. **Silinenleri Kurtar** sayfasında "Adı kaybolmuş dosyaları da ara" seçeneğiyle arayın. Dosya adları çoğunlukla gelir, ana klasörlerin adı gelmeyebilir.

## Telefonun hafıza kartında çalışır mı?

Kartı bir okuyucuyla bilgisayara takarsanız evet. Telefonu kabloyla bağlamak yetmez; Windows onu sürücü olarak görmez.

## Mac ya da Linux sürümü var mı?

Yok. Virüs yalnız Windows'ta çalışır. Mac ya da Linux'ta bellekteki gizli dosyaları zaten görebilirsiniz.

## Hata buldum, bir önerim var ya da yeni bir özellik istiyorum

Hepsine açığız. [Buradan bir kayıt açabilirsiniz](https://github.com/Ilyas-jpg/musallat-silici/issues/new/choose); kod bilmeniz gerekmez. GitHub hesabınız yoksa [ilyassaltay.com](https://ilyassaltay.com) üzerinden de yazabilirsiniz.

## Temizledim ama virüs geri geldi

Belleği taktığınız bilgisayarlardan birinde virüs çalışıyordur. Programı o bilgisayarda da açıp "Tara ve Temizle" sayfasında hem belleği hem bilgisayarın diskini seçin.

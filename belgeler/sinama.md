# Sınama

İnsanlar bu programa tek kopyası flaşta duran dosyalarını emanet ediyor. Bu yüzden her iddia bir denemeye dayanır ve denenmeyen şey de burada yazar.

Hiçbir denemede gerçek virüs yoktur. Virüsün geri çözülmüş kodundan ne yaptığı öğrenildi, aynı düzeni kuran zararsız taklitler yazıldı.

## Ne Denendi

| Deneme | Sonuç |
|---|---|
| Sahte enfekte bilgisayar ve flaş | 26 belgenin tamamı korundu. Aşıdan sonra virüsün kullandığı beş dosya işleminin beşi de engellendi. Geri alınca 83 öge ve 42 kayıt değeri birebir eski hâline döndü |
| Virüsü önceden silinmiş, dosyaları gizli kalmış flaş | 12 gizleme yönteminin 12'si açıldı, Windows'un kendi gizlilerine dokunulmadı |
| 36 zor durum | Temizlik sürerken çekilen bellek, antivirüsün kilitlediği dosya, yetkisiz klasör, 260 harften uzun yol, ezilmeye çalışılan bağlantılı dosya, reklam engelleme listesi ve benzerleri. İki işlemci mimarisinde ve beş dil ayarında geçti |
| Öteki antivirüsler | 1.2 sürümü yayınlandığı gün [VirusTotal'daki 70 antivirüse](https://www.virustotal.com/gui/file/10d92f51fdaeea3179e1c6a5976dc33084e15eb22de2a08fcdbb6c38c01022a1) tarattırıldı, hiçbiri suçlamadı. 1.1'i 69'undan 13'ü virüs sanmıştı; nedeni ve çözümü [burada](nasil-calisir.md#aranan-adlar-nerede-durur) |
| Virüse benzeyen masum düzenler | Aynı motorla yapılmış oyunlar, hizmet sarmalayıcıları, teknisyen ve geliştirici flaşları, Mac'ten kalan dosyalar: hiçbiri suçlanmadı |
| Dört gerçek Windows'un kendi diskleri | Toplam 6.759.742 dosya, yanlış suçlama yok |
| Windows'un biçimlediği sanal diskler | FAT16, FAT32, exFAT, NTFS ve yeniden biçimlenmiş FAT32. Silinen dosyalar kurtarıldı; bilerek iç içe parçalanan bir ikisi gelmedi, onlara da "sağlam" denmedi. 16.000 belgenin bir bölümü açılmışken çekilen disk yeniden takılınca tamamlandı, geri alma aynı harfe takılan başka belleğe dokunmadı |
| Silinmiş dosyalar | NTFS, exFAT, FAT32 ve biçimlenmiş bellekte 36 dosyanın 36'sı birebir |
| Kurtarmanın zor durumları | Üzerine yazılmış, arızalı sektörlü, çok parçalı, çöp kutusundan geçmiş, başka düzenle yeniden biçimlenmiş, işlem bitmeden çekilmiş |
| Rastgele bozulmuş bellek | 600 bozmada çökme ya da takılma yok |
| Gerçek arızalı bir flaşın kopyası | Daha önce elle kurtarılmış 567 belgenin tamamı bulundu. "Sağlam" denen 577 belgenin hepsi programdan bağımsız iki kitaplıkla da açıldı |
| 24.000 ögelik bellek | 4 saniyede temizlendi, pencere en çok 62 milisaniye takıldı |
| Pencere | Gerçek düğmeleriyle uçtan uca sürüldü; 13 sayfa, 5 pencere boyunda taşma yok |

## Nerede Denendi

| Bilgisayar | Nasıl |
|---|---|
| Windows 11 Pro, günlük kullanılan gerçek bilgisayar | Bütün denemeler, olağan kullanıcı olarak |
| Windows 11 (ARM işlemci), Windows Server 2025, Windows Server 2022 | GitHub'ın her seferinde sıfırdan kurulan makineleri; kod her değiştiğinde yönetici olarak yeniden koşar. [Son sonuçlar](https://github.com/Ilyas-jpg/musallat-silici/actions/workflows/derleme.yml) |

Sunucu sürümleri Windows 10 ve 11 ile aynı çekirdeği paylaşır, ama Windows 10'un kendisinde ayrıca çalıştırılmadı.

## Ne Denenmedi

- **Gerçek virüs.** Bilerek indirilmedi. Taklitler virüsün bilinen davranışlarını kapsar; bilinmeyen bir kopya farklı davranabilir.
- **Windows 7, 8, 8.1 ve 10.** Program bu sürümlerde bulunmayan hiçbir .NET işlevini kullanmaz, bunu derleyici denetler; ama o sürümlerin kendisinde çalıştırılmadı.
- **Takılı gerçek bir flaş bellek.** Denemeler sanal diskler, disk imajları ve gerçek bir flaşın bire bir kopyasıyla yapıldı.
- **Öteki antivirüslerle yan yana çalışma.** VirusTotal yalnız dosyayı tarar. Program çalışırken arka planda yalnız Microsoft Defender açıktı.

Bunlardan birinde deneyip sonucu [yazarsanız](https://github.com/Ilyas-jpg/musallat-silici/issues/new/choose) burayı güncelleriz.

## Kendiniz Koşun

Windows, [.NET SDK](https://dotnet.microsoft.com/download) (8 ya da üstü) ve Python (3.10 ya da üstü) yeterli:

```powershell
dotnet build -c Release
pip install -r test/gereksinim.txt
python test/calistir.py
```

Yaklaşık iki dakika sürer. Yalnız `cikti\sinama` klasörüne ve kendi deneme anahtarlarına yazar, sonunda ikisini de siler. Tek bir bölümü koşmak için adını verin: `python test/calistir.py senaryo kurtarma`.

Gerçek Windows sanal disklerini takıp çeken bölüm ayrıdır ve yönetici ister:

```powershell
python test/calistir.py disk --klasor C:\musallat-sinama
```

Bu bölüm FAT16, FAT32, exFAT ve NTFS sanal diskleri Windows'a biçimletir; dosyaları Windows'un kendi işlevleriyle siler, temizliğin ortasında diski çeker, aynı harfe başka bir disk takar, yazmaya kapatır ve bilgisayarın kendi diskini de yalnız okuyarak tarar.

## Sınamalar Nerede

| Dosya | İçinde |
|---|---|
| `test/calistir.py` | Hepsini koşan betik |
| `test/senaryo.py` | 36 zor durum; her biri birkaç satır |
| `test/bulasik_kur.py`, `gizli_kur.py`, `masum_kur.py` | Sahte flaşları kuran betikler |
| `test/imaj.py`, `kurtarma.py`, `kurtarma_zor.py` | Disk imajları ve kurtarma |
| `test/disk.py` | Gerçek Windows sanal diskleri |
| `test/arayuz/Goruntu.cs` | Pencereyi ekran dışında açıp gerçek düğmeleriyle süren program |
| `test/taklit/` | Hiçbir şey yapmayan taklitlerin kaynağı |

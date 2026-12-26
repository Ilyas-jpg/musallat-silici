# Güvenlik

## Açık Bildirme

Program yönetici izniyle çalışabildiği için güvenlik açıkları önemlidir. Bir açık bulduysanız herkese açık kayıt açmayın; [özel bildirim formunu](https://github.com/Ilyas-jpg/musallat-silici/security/advisories/new) kullanın. Sahte bir temizlik kaydıyla başka dosyaların üzerine yazdırmak, karantinadaki dosyayı çalıştırabilir hâle getirmek ya da taranan sürücüye yazdırmak özellikle ilgilendiğimiz durumlardır.

Düzeltmeler yalnız son sürüme yapılır.

## Virüs Örneği Göndermeyin

Bu repoda gerçek virüs yoktur ve hiçbir biçimde kabul edilmez; kayıtlara, tartışmalara ya da isteklere dosya eklemeyin. Yeni bir kopyayı bildirmek için SHA-256 özeti ve varsa [ANY.RUN](https://app.any.run) ya da [VirusTotal](https://www.virustotal.com) rapor bağlantısı yeterlidir.

## Dosyanın Gerçekliği

Yayınlanan program GitHub Actions'ta bu repodaki kaynaktan derlenir ve köken belgesiyle imzalanır:

```powershell
gh attestation verify .\MusallatSilici.exe --repo Ilyas-jpg/musallat-silici
```

Başka sitelerdeki kopyalar bize ait değildir.

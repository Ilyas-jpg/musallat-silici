# Değişiklikler

## 1.3 (27 Aralık 2026)

- Programın ilk ekranına, sayfaya ve belgelere kullanım sorumluluğu bildirimi eklendi: program veri kaybına karşı sınandı, yine de kullanımından doğan sorumluluk tamamen kullanıcıya aittir.
- [VirusTotal'daki 70 antivirüsün hiçbiri](https://www.virustotal.com/gui/file/73634162e24d7439269dc8700513defbad6e3ceff5be53f6d3f9ac2ac3378a3b) bu sürümü suçlamadı.

## 1.2 (26 Aralık 2026)

- Öteki antivirüslerin yanlış alarmı giderildi. Program, aradığı virüsün adlarını ve izlerini içinde düz yazı olarak taşıdığı için 69 antivirüsten 13'ü onu virüsün kendisi sanıyordu. 1.2 sürümünü [VirusTotal'daki 70 antivirüsün hiçbiri](https://www.virustotal.com/gui/file/10d92f51fdaeea3179e1c6a5976dc33084e15eb22de2a08fcdbb6c38c01022a1) suçlamadı.
- Aranan adlar, adresler ve kayıt yolları okunur tek bir listede toplandı: `kaynak/imza.txt`.

## 1.1 (26 Aralık 2026)

Herkese açık ilk sürüm.

- MusaLLaT, Ramnit eklentisi, kısayol virüsleri ve kendini klasör adıyla çoğaltan benzer solucanları tanır ve karantinaya alır.
- Gizli ve sistem işaretli dosyaları, adı görünmeyen ve kılık değiştirmiş klasörleri geri getirir.
- Kapatılmış Windows araçlarını, silinmiş dosya türü kayıtlarını ve `hosts` dosyasını onarır.
- FAT, exFAT ve NTFS sürücülerde silinen dosyaları arar, her birini türüne göre denetler.
- Güvenli çıkarılmadan çekilen bellekte yeri boşaltılmamış dosyaları da bulur.
- Yapılan her değişikliği kaydeder ve geri alabilir.

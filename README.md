# Staj Evrak Doğrulama ve Yönetim Sistemi

Programlama Laboratuvarı III, 2026-2027 Güz dönemi projesi.

## Ekip
- Serhat Türmüş (Backend)
- Abdullah Aydın (Doğrulama)
- Furkan Yıldız (Arayüz)

## Kullanılan teknolojiler
ASP.NET Core MVC, Entity Framework Core, SQLite, BCrypt.

## Nasıl çalıştırılır
1. Repoyu klonlayın.
2. `StajEvrakSistemi` klasöründe `dotnet ef database update` komutunu çalıştırın.
3. Projeyi Visual Studio'dan ya da `dotnet run` ile başlatın.

## Google Form entegrasyonu
Yönetici bir belgeyi `Tamamlandı` durumuna aldığında, belge bilgileri `appsettings.json` içindeki `GoogleForm:ViewUrl` adresinden yayımlanmış forma gönderilir. Formun herkese açık yanıt adresi kullanılmalı; formdaki soru alanları değişirse `GoogleFormServisi` içindeki alan eşlemesi de güncellenmelidir. Servis her gönderim öncesinde yayımlanmış form yapısındaki soru kimliklerini denetler ve eşleşme değişmişse veri göndermeyi durdurur.

Öğrenci ve staj tarihleri Ek-16 kayıtlarından alınır; ad-soyad son kelime soyadı olacak şekilde ayrılır. Staj gün sayısında hesaplanan değer, yoksa belgedeki değer kullanılır. Devam edilmeyen gün sayısı uygulamada tutulmadığından ilgili cevap boş gönderilir. Başarılı gönderim kaydedilir; bağlantı veya eşleme hatasında belge `Tamamlandı` kalır ve yönetici tamamlananlar sayfasından yeniden deneyebilir.

## Test kullanıcıları
- Admin: admin@test.com / Admin123!
- Öğrenci: ogrenci@test.com / Ogrenci123!
- Admin veri seti yüklerse öğrenciler e-postalarıyla, ilk şifre olarak öğrenci numarasıyla giriş yapar.

## Vize kapsamında yapılanlar
- Giriş, şifre hash'leme, 5 hatalı denemede kilitleme, giriş logu
- Rol bazlı yetkilendirme ve 403 sayfası
- Admin CSV veri seti yükleme
- Öğrenci belge yükleme ve kural kontrolleri
- Başvuru listesi, filtreleme, Tamamla ve Tamamlananlar
- Diyagramlar ve rapor (docs klasörü)

## Final için kalanlar
OCR ve Ek-17 üretimi.
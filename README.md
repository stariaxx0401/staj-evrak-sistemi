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

## OCR yapılandırması
PDF ve görüntülerde OCR kullanmak için proje klasöründe Gemini API anahtarını ve hesabınızda kullanılabilir model adını yerel User Secrets'a kaydedin:

```powershell
cd StajEvrakSistemi
dotnet user-secrets set "Gemini:ApiKey" "<Gemini API anahtarınız>"
dotnet user-secrets set "Gemini:Model" "<kullanılabilir Gemini model adı>"
```

Anahtarı kaynak koda veya `appsettings.json` dosyasına eklemeyin. `.docx` belgeleri yerel okuyucuyla işlenir; eski `.doc` dosyaları desteklenmez.

## Google Form entegrasyonu
Yönetici bir belgeyi `Tamamlandı` durumuna aldığında, öğrenci belgeye kendi Google Form adresini kaydettiyse bilgiler o forma; kaydetmediyse `appsettings.json` içindeki `GoogleForm:ViewUrl` varsayılan adresine gönderilir. Formun yayımlanmış olması ve listedeki soru başlıklarını içermesi gerekir. Servis her gönderim öncesinde soru başlıklarını ve formun gönderim adresini denetler; form yapısı beklenenden farklıysa veri göndermeyi durdurur.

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

## Final özellikleri
- PDF ve JPEG/PNG belgelerde Gemini ile form alanı, işveren imza/kaşesi ve öğrenci/danışman onay alanları kontrol edilir. `.docx` dosyaları yerel okuyucuyla işlenir; eski `.doc` dosyaları desteklenmez.
- Admin, Ek-17 Excel listesini `Onaylandı` veya `Tamamlandı` durumundaki belgelerden indirebilir; bölüm ve öğretim yılına göre filtreleyebilir. İndirmenin çalışması için `Templates/Ek17Sablon.xlsx` dosyası gerekir.
- Belge `Tamamlandı` durumuna alındığında, öğrenci bilgileri kaydedilmiş Google Form'a (yoksa varsayılan forma) gönderilir.

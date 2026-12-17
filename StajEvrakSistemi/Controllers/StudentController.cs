using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Models.Entities;
using StajEvrakSistemi.Services;
using StajEvrakSistemi.Validators;

namespace StajEvrakSistemi.Controllers;

// öğrenci ekranları, sadece öğrenci rolü girebilir
[Authorize(Roles = "ROLE_STUDENT")]
public class StudentController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    // Google Form adresi gerçekten açılıyor mu diye bakmak için, 5 saniye bekliyoruz
    private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(5) };

    // veritabanı ve klasör bilgisi otomatik geliyor
    public StudentController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public IActionResult Index() => View();

    // =====================================================
    // 1) EVRAK YÜKLEME FORMU (GET)
    // =====================================================
    [HttpGet]
    public IActionResult EvrakYukle() => View(new EvrakYukleViewModel());

    // =====================================================
    // 2) EVRAK YÜKLEME VE KONTROL (POST)
    // =====================================================
    [HttpPost]
    public async Task<IActionResult> EvrakYukle(EvrakYukleViewModel model, [FromServices] OcrServisi ocr)
    {
        // giriş yapan öğrenciyi e-postasından buluyoruz
        var ogrenci = _db.Students.FirstOrDefault(s => s.Email == User.Identity!.Name);
        if (ogrenci == null)
            return Forbid();

        // dosya seçilmiş mi
        if (model.Dosya == null || model.Dosya.Length == 0)
        {
            ModelState.AddModelError("", "Lütfen bir dosya seçin.");
            return View(model);
        }

        // sunucuda da formatı kontrol ediyoruz, sadece tarayıcıya güvenmiyoruz
        var izinli = new[] { ".docx", ".pdf", ".jpg", ".jpeg", ".png" };
        var uzanti = Path.GetExtension(model.Dosya.FileName).ToLower();
        if (!izinli.Contains(uzanti))
        {
            ModelState.AddModelError("", "Sadece Word (.docx), PDF, JPEG veya PNG yüklenebilir. Eski .doc biçimi desteklenmiyor.");
            return View(model);
        }

        // kontrol sonucunda çıkan sorunlar (alan adı, mesaj)
        var sorunlar = new List<(string Alan, string Mesaj)>();

        // Okuyucuların çıkarabildiği Ek-16 alanları, yükleme formundaki değerlerle aynı olmalı.
        void BelgeIleKarsilastir(EvrakYukleViewModel belgedeki)
        {
            void Metin(string alan, string? belge, string? form)
            {
                if (Farkli(belge, form))
                    sorunlar.Add((alan, $"Belgedeki {alan.ToLower(new CultureInfo("tr-TR"))} ile formdaki bilgi aynı olmalıdır."));
            }

            void Tarih(string alan, DateTime? belge, DateTime? form)
            {
                if (belge?.Date != form?.Date)
                    sorunlar.Add((alan, $"Belgedeki {alan.ToLower(new CultureInfo("tr-TR"))} ile formdaki bilgi aynı olmalıdır."));
            }

            void Sayi(string alan, int? belge, int? form)
            {
                if (belge != form)
                    sorunlar.Add((alan, $"Belgedeki {alan.ToLower(new CultureInfo("tr-TR"))} ile formdaki bilgi aynı olmalıdır."));
            }

            void Secim(string alan, bool belge, bool form)
            {
                if (belge != form)
                    sorunlar.Add((alan, $"Belgedeki {alan.ToLower(new CultureInfo("tr-TR"))} ile formdaki bilgi aynı olmalıdır."));
            }

            Metin("Ad soyad", belgedeki.AdSoyad, model.AdSoyad);
            Metin("T.C. kimlik numarası", belgedeki.TcKimlikNo, model.TcKimlikNo);
            Metin("Uyruk", belgedeki.Uyruk, model.Uyruk);
            Tarih("Doğum tarihi", belgedeki.DogumTarihi, model.DogumTarihi);
            Metin("Öğrenci numarası", belgedeki.OgrenciNo, model.OgrenciNo);
            Metin("Bölüm", belgedeki.Bolum, model.Bolum);
            Sayi("Önceki staj gün sayısı", belgedeki.OncekiStajGunSayisi, model.OncekiStajGunSayisi);
            Metin("Öğretim yılı", belgedeki.OgretimYili, model.OgretimYili);
            Metin("E-posta", belgedeki.Eposta, model.Eposta);
            Metin("Öğrenci telefonu", belgedeki.Telefon, model.Telefon);
            Metin("Adres", belgedeki.Adres, model.Adres);
            Metin("Sağlık yardım statüsü", belgedeki.SaglikYardimiStatusu, model.SaglikYardimiStatusu);
            Metin("İşyeri adı", belgedeki.IsyeriAdi, model.IsyeriAdi);
            Metin("Hizmet alanı", belgedeki.HizmetAlani, model.HizmetAlani);
            Metin("İşyeri telefonu", belgedeki.IsyeriTelefon, model.IsyeriTelefon);
            Metin("İşyeri faksı", belgedeki.IsyeriFaks, model.IsyeriFaks);
            Metin("İşyeri e-postası", belgedeki.IsyeriEposta, model.IsyeriEposta);
            Metin("İşyeri web adresi", belgedeki.IsyeriWeb, model.IsyeriWeb);
            Metin("İşyeri adresi", belgedeki.IsyeriAdres, model.IsyeriAdres);
            Sayi("Mühendis sayısı", belgedeki.MuhendisSayisi, model.MuhendisSayisi);
            Sayi("Çalışan sayısı", belgedeki.CalisanSayisi, model.CalisanSayisi);
            Tarih("Staj başlangıç tarihi", belgedeki.StajBaslangic, model.StajBaslangic);
            Tarih("Staj bitiş tarihi", belgedeki.StajBitis, model.StajBitis);
            Sayi("Staj gün sayısı", belgedeki.BelgedekiGunSayisi, model.BelgedekiGunSayisi);
            Secim("Yurtdışı stajı", belgedeki.Yurtdisi, model.Yurtdisi);
            Secim("Ücret bilgisi", belgedeki.UcretAliyor, model.UcretAliyor);
            Metin("İşveren adı soyadı", belgedeki.IsverenAdSoyad, model.IsverenAdSoyad);
            Metin("İşveren görevi", belgedeki.IsverenGorev, model.IsverenGorev);
            Metin("İşveren e-postası", belgedeki.IsverenEposta, model.IsverenEposta);
            Metin("İşveren telefonu", belgedeki.IsverenTelefon, model.IsverenTelefon);
        }

        // ---- belgedeki öğrenci bilgileri veritabanındaki kayıtla uyuşuyor mu (doküman 4.3) ----
        if (Farkli(model.AdSoyad, ogrenci.AdSoyad))
            sorunlar.Add(("Ad Soyad", "Belgedeki ad soyad sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.TcKimlikNo, ogrenci.TcKimlikNo))
            sorunlar.Add(("TC Kimlik No", "Belgedeki kimlik numarası sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.Uyruk, ogrenci.Uyruk))
            sorunlar.Add(("Uyruk", "Belgedeki uyruk sistemdeki kayıtla uyuşmuyor."));
        if (model.DogumTarihi?.Date != ogrenci.DogumTarihi.Date)
            sorunlar.Add(("Doğum tarihi", "Belgedeki doğum tarihi sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.OgrenciNo, ogrenci.OgrenciNo))
            sorunlar.Add(("Öğrenci no", "Belgedeki öğrenci numarası sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.Bolum, ogrenci.Bolum))
            sorunlar.Add(("Bölüm", "Belgedeki bölüm sistemdeki kayıtla uyuşmuyor."));
        if ((model.OncekiStajGunSayisi ?? 0) != ogrenci.OncekiStajGunSayisi)
            sorunlar.Add(("Önceki staj günü", "Belgedeki önceki staj gün sayısı sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.Eposta, ogrenci.Email))
            sorunlar.Add(("Öğrenci e-posta", "Belgedeki e-posta sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.Telefon, ogrenci.Telefon))
            sorunlar.Add(("Öğrenci telefon", "Belgedeki telefon sistemdeki kayıtla uyuşmuyor."));
        if (Farkli(model.Adres, ogrenci.Adres))
            sorunlar.Add(("Öğrenci adres", "Belgedeki adres sistemdeki kayıtla uyuşmuyor."));

        // ---- doğrulayıcılara verilecek bilgiler (öğrenci bloğu) ----
        var ctx = new ValidationContext
        {
            TcKimlikNo = model.TcKimlikNo ?? "",
            Uyruk = model.Uyruk ?? "T.C.",
            Telefon = model.Telefon ?? "",
            Eposta = model.Eposta ?? "",
            Adres = model.Adres ?? "",
            MuhendisSayisi = model.MuhendisSayisi ?? 0,
            MuhendisBolumu = model.MuhendisBolumu ?? "",
            OgretimYili = model.OgretimYili ?? "",
            StajBaslangic = model.StajBaslangic,
            StajBitis = model.StajBitis,
            TeslimTarihi = TurkiyeSaati.Bugun,
            HaftalikGunler = model.HaftalikGunler ?? new List<DayOfWeek>(),
            BelgedekiGunSayisi = model.BelgedekiGunSayisi ?? 0
        };

        // hepsi BaseValidator, döngüde aynı Validate çağrılıyor (çok biçimlilik)
        var kontroller = new List<(string Alan, BaseValidator Dogrulayici)>
        {
            ("Öğrenci TC kimlik", new TcKimlikValidator()),
            ("Öğrenci telefon", new TelefonValidator()),
            ("Öğrenci e-posta", new EpostaValidator()),
            ("Öğrenci adres", new AdresValidator()),
            ("Mühendis", new MuhendisValidator()),
            ("Öğretim yılı", new OgretimYiliValidator()),
            ("Teslim tarihi", new TeslimTarihiValidator()),
            ("Staj günü", new StajGunValidator())
        };

        foreach (var (alan, dogrulayici) in kontroller)
        {
            var sonuc = dogrulayici.Validate(ctx);
            if (!sonuc.IsValid)
                sorunlar.Add((alan, sonuc.Message!));
        }

        // ---- staj yeri ve işveren için ayrı bilgi paketleri, aynı doğrulayıcılar çalışıyor ----
        var ctxIsyeri = new ValidationContext
        {
            Telefon = model.IsyeriTelefon ?? "",
            Eposta = model.IsyeriEposta ?? "",
            Adres = model.IsyeriAdres ?? ""
        };
        var ctxIsveren = new ValidationContext
        {
            Telefon = model.IsverenTelefon ?? "",
            Eposta = model.IsverenEposta ?? ""
        };

        var blokKontrolleri = new List<(string Alan, BaseValidator Dogrulayici, ValidationContext Baglam)>
        {
            ("Staj yeri telefon", new TelefonValidator(), ctxIsyeri),
            ("Staj yeri e-posta", new EpostaValidator(), ctxIsyeri),
            ("Staj yeri adres", new AdresValidator(), ctxIsyeri),
            ("İşveren telefon", new TelefonValidator(), ctxIsveren),
            ("İşveren e-posta", new EpostaValidator(), ctxIsveren)
        };

        foreach (var (blokAlan, blokDogrulayici, blokBaglam) in blokKontrolleri)
        {
            var blokSonuc = blokDogrulayici.Validate(blokBaglam);
            if (!blokSonuc.IsValid)
                sorunlar.Add((blokAlan, blokSonuc.Message!));
        }

        // işveren kısmı ve staj yeri adı boş olmamalı (doküman 6.4)
        if (string.IsNullOrWhiteSpace(model.IsverenAdSoyad))
            sorunlar.Add(("İşveren ad soyad", "İşveren adı soyadı boş olamaz."));
        if (string.IsNullOrWhiteSpace(model.IsverenGorev))
            sorunlar.Add(("İşveren görev", "İşveren görev/unvan bilgisi boş olamaz."));
        if (string.IsNullOrWhiteSpace(model.IsyeriAdi))
            sorunlar.Add(("Staj yeri adı", "Staj yerinin adı boş olamaz."));

        // tarihler boş ya da ters mi, diğer tarih kuralları doğrulayıcılarda
        if (model.StajBaslangic == null || model.StajBitis == null)
            sorunlar.Add(("Staj tarihleri", "Staj başlangıç ve bitiş tarihi girilmelidir."));
        else if (model.StajBitis < model.StajBaslangic)
            sorunlar.Add(("Staj tarihleri", "Bitiş tarihi başlangıç tarihinden önce olamaz."));

        // ---- Word ve OCR okuyucuları aynı alan karşılaştırmalarından geçiyor ----
        if (uzanti == ".docx")
        {
            try
            {
                using var wordAkim = model.Dosya.OpenReadStream();
                BelgeIleKarsilastir(Ek16Okuyucu.Oku(wordAkim));
            }
            catch (Exception)
            {
                sorunlar.Add(("Belge", "Word belgesi okunamadı, Ek-16 biçiminde olmayabilir."));
            }
        }

        // ---- imza, kaşe ve onay alanları (doküman 6.4), görüntü ve PDF'te OCR ile bakılıyor ----
        if (new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(uzanti))
        {
            try
            {
                using var okuma = model.Dosya.OpenReadStream();
                var ocrSonuc = await ocr.FormOku(okuma, model.Dosya.ContentType);

                BelgeIleKarsilastir(ocrSonuc.Form);

                using var onayOkuma = model.Dosya.OpenReadStream();
                var onayDurumu = await ocr.OnayAlanlariOku(onayOkuma, model.Dosya.ContentType);

                if (!onayDurumu.IsverenImzaVar)
                    sorunlar.Add(("İşveren imzası", "İşveren imzası bulunamadı."));
                if (!onayDurumu.IsverenKaseVar)
                    sorunlar.Add(("İşveren kaşesi", "İşveren kaşesi bulunamadı."));
                if (onayDurumu.OgrenciOnayImzali)
                    sorunlar.Add(("Öğrenci onayı", "Öğrenci onay kısmı boş olmalıdır."));
                if (onayDurumu.DanismanOnayDolu)
                    sorunlar.Add(("Danışman onayı", "Staj danışmanı onay kısmı boş olmalıdır."));
            }
            catch (Exception e)
            {
                // servis yoğun ya da kapalıysa belge onaylanmasın, öğrenci tekrar denesin
                var ayrinti = e.Message.Length > 300 ? e.Message[..300] : e.Message;
                sorunlar.Add(("Belge görüntüsü", "İmza ve kaşe kontrolü yapılamadı: " + ayrinti));
            }
        }


        // ---- dosyayı kaydediyoruz, adı rastgele olsun ki kimse tahmin edemesin ----
        var klasor = Path.Combine(_env.ContentRootPath, "Uploads");
        Directory.CreateDirectory(klasor);
        var kayitAdi = Guid.NewGuid() + uzanti;
        using (var akim = new FileStream(Path.Combine(klasor, kayitAdi), FileMode.Create))
        {
            model.Dosya.CopyTo(akim);
        }

        // ---- belge nesnesi ----
        var belge = new InternshipDocument
        {
            StudentId = ogrenci.Id,
            FilePath = kayitAdi,
            FileType = uzanti,

            // öğrenci bloğu
            OgrenciAdSoyad = model.AdSoyad ?? "",
            TcKimlikNo = model.TcKimlikNo ?? "",
            Uyruk = model.Uyruk ?? "T.C.",
            DogumTarihi = model.DogumTarihi,
            OgrenciNo = model.OgrenciNo ?? "",
            Bolum = model.Bolum ?? "",
            OncekiStajGunSayisi = model.OncekiStajGunSayisi ?? 0,
            SaglikYardimiStatusu = model.SaglikYardimiStatusu ?? "",
            OgretimYili = model.OgretimYili ?? "",
            Telefon = model.Telefon ?? "",
            Eposta = model.Eposta ?? "",
            Adres = model.Adres ?? "",

            // staj bilgileri
            StajBaslangic = model.StajBaslangic,
            StajBitis = model.StajBitis,
            MuhendisSayisi = model.MuhendisSayisi ?? 0,
            MuhendisBolumu = model.MuhendisBolumu ?? "",
            HaftalikGunler = string.Join(",", model.HaftalikGunler ?? new List<DayOfWeek>()),
            BelgedekiGunSayisi = model.BelgedekiGunSayisi ?? 0,
            HesaplananGunSayisi = (model.StajBaslangic != null && model.StajBitis != null)
                ? StajGunHesaplayici.Hesapla(model.StajBaslangic.Value, model.StajBitis.Value,
                                             model.HaftalikGunler ?? new List<DayOfWeek>())
                : 0,

            // staj yeri bloğu
            IsyeriAdi = model.IsyeriAdi ?? "",
            HizmetAlani = model.HizmetAlani ?? "",
            IsyeriTelefon = model.IsyeriTelefon ?? "",
            IsyeriFaks = model.IsyeriFaks,
            IsyeriEposta = model.IsyeriEposta ?? "",
            IsyeriWeb = model.IsyeriWeb ?? "",
            IsyeriAdres = model.IsyeriAdres ?? "",
            Yurtdisi = model.Yurtdisi,
            CalisanSayisi = model.CalisanSayisi ?? 0,
            UcretAliyor = model.UcretAliyor,

            // işveren bloğu
            IsverenAdSoyad = model.IsverenAdSoyad ?? "",
            IsverenGorev = model.IsverenGorev ?? "",
            IsverenEposta = model.IsverenEposta ?? "",
            IsverenTelefon = model.IsverenTelefon ?? ""
        };

        // Yüklendi → İnceleniyor
        belge.ChangeStatus(DocumentStatus.Inceleniyor);

        // sorun varsa Hatalı/Eksik, yoksa Onaylandı (Tamamlandı'ya geçiş admin tarafında)
        belge.ChangeStatus(sorunlar.Count == 0 ? DocumentStatus.Onaylandi : DocumentStatus.HataliEksik);

        // ---- rapor ve içindeki hatalar ----
        var rapor = new ValidationReport { Document = belge };
        foreach (var (alan, mesaj) in sorunlar)
            rapor.Issues.Add(new ValidationIssue { FieldName = alan, Message = mesaj });

        _db.Documents.Add(belge);
        _db.ValidationReports.Add(rapor);
        _db.SaveChanges();

        return RedirectToAction("Rapor", new { id = belge.Id });
    }

    // =====================================================
    // 3) GOOGLE FORM ADRESİNİ KAYDETME (doküman 4.6)
    // =====================================================
    [HttpPost]
    public async Task<IActionResult> FormUrlKaydet(int id, string? url)
    {
        var ogrenci = _db.Students.FirstOrDefault(s => s.Email == User.Identity!.Name);
        if (ogrenci == null)
            return Forbid();

        // öğrenci sadece kendi belgesine adres girebilir
        var belge = _db.Documents.FirstOrDefault(d => d.Id == id && d.StudentId == ogrenci.Id);
        if (belge == null)
            return NotFound();

        // tamamlanan belge güncellenemez (doküman bölüm 5)
        if (belge.Status == DocumentStatus.Tamamlandi)
        {
            TempData["Popup"] = "Tamamlanan belge güncellenemez.";
            return RedirectToAction("Rapor", new { id });
        }

        // önce biçim kontrolü
        var sonuc = new GoogleFormUrlValidator().Validate(new ValidationContext { GoogleFormUrl = url ?? "" });
        if (!sonuc.IsValid)
        {
            TempData["Popup"] = sonuc.Message;
            return RedirectToAction("Rapor", new { id });
        }

        // sonra adres gerçekten açılıyor mu
        try
        {
            var yanit = await _http.GetAsync(url!.Trim());
            if (!yanit.IsSuccessStatusCode)
            {
                TempData["Popup"] = $"Form adresi açılamadı (durum kodu {(int)yanit.StatusCode}). Bağlantıyı kontrol edin.";
                return RedirectToAction("Rapor", new { id });
            }
        }
        catch (Exception)
        {
            TempData["Popup"] = "Form adresine ulaşılamadı. Bağlantıyı ya da internet bağlantınızı kontrol edin.";
            return RedirectToAction("Rapor", new { id });
        }

        belge.GoogleFormUrl = url!.Trim();
        _db.SaveChanges();

        TempData["Mesaj"] = "Google Form adresi kaydedildi.";
        return RedirectToAction("Rapor", new { id });
    }

    // =====================================================
    // 4) WORD BELGESİNDEN FORMU DOLDURMA (henüz kaydetmez)
    // =====================================================
    [HttpPost]
    public async Task<IActionResult> BelgedenDoldur(EvrakYukleViewModel model, [FromServices] OcrServisi ocr)
    {
        if (model.Dosya == null || model.Dosya.Length == 0)
        {
            ModelState.AddModelError("", "Önce bir dosya seçin.");
            return View("EvrakYukle", model);
        }

        var uzanti = Path.GetExtension(model.Dosya.FileName).ToLower();
        try
        {
            using var akim = model.Dosya.OpenReadStream();
            EvrakYukleViewModel okunan;

            if (uzanti == ".docx")
                okunan = Ek16Okuyucu.Oku(akim);                  // Word: tablolardan okunuyor
            else if (new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(uzanti))
                okunan = (await ocr.FormOku(akim, model.Dosya.ContentType)).Form;   // görüntü: OCR
            else
            {
                ModelState.AddModelError("", "Otomatik doldurma .docx, PDF, JPEG ve PNG için çalışır. Eski .doc biçimi desteklenmiyor.");
                return View("EvrakYukle", model);
            }

            ModelState.Clear(); // formda eski değerler değil okunanlar görünsün
            return View("EvrakYukle", okunan);
        }
        catch (Exception)
        {
            ModelState.AddModelError("", "Belge okunamadı. Daha düz ve aydınlık bir fotoğraf deneyin.");
            return View("EvrakYukle", model);
        }
    }

    // =====================================================
    // 6) RAPOR SAYFASI, öğrenci sadece kendi belgesini görebilir
    // =====================================================
    public IActionResult Rapor(int id)
    {
        var ogrenci = _db.Students.FirstOrDefault(s => s.Email == User.Identity!.Name);
        if (ogrenci == null)
            return Forbid();

        var rapor = _db.ValidationReports
            .Include(r => r.Issues)
            .Include(r => r.Document)
            .Where(r => r.DocumentId == id && r.Document!.StudentId == ogrenci.Id)
            .OrderByDescending(r => r.Id)
            .FirstOrDefault();

        if (rapor == null)
            return NotFound();

        return View(rapor);
    }

    // =====================================================
    // YARDIMCI: iki metni büyük küçük harf ve Türkçe karaktere dikkat ederek karşılaştırıyor
    // =====================================================
    private static bool Farkli(string? a, string? b)
    {
        return string.Compare((a ?? "").Trim(), (b ?? "").Trim(),
            new CultureInfo("tr-TR"), CompareOptions.IgnoreCase) != 0;
    }
}
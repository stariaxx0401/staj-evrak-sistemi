using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Models.Entities;
using StajEvrakSistemi.Validators;

namespace StajEvrakSistemi.Controllers;

// öğrenci ekranları, sadece öğrenci rolü girebilir
[Authorize(Roles = "ROLE_STUDENT")]
public class StudentController : Controller
{
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    // veritabanı ve klasör bilgisi otomatik geliyor
    public StudentController(AppDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    public IActionResult Index() => View();

    [HttpGet]
    public IActionResult EvrakYukle() => View(new EvrakYukleViewModel());

    [HttpPost]
    public IActionResult EvrakYukle(EvrakYukleViewModel model)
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
        var izinli = new[] { ".doc", ".docx", ".pdf", ".jpg", ".jpeg", ".png" };
        var uzanti = Path.GetExtension(model.Dosya.FileName).ToLower();
        if (!izinli.Contains(uzanti))
        {
            ModelState.AddModelError("", "Sadece Word (.doc/.docx), PDF, JPEG veya PNG yüklenebilir.");
            return View(model);
        }

        // kontrol sonucunda çıkan sorunlar (alan adı, mesaj)
        var sorunlar = new List<(string Alan, string Mesaj)>();

        // belgedeki öğrenci bilgileri veritabanındaki kayıtla uyuşuyor mu (doküman 4.3)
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

        // doğrulayıcılara verilecek bilgiler (öğrenci bloğu)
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
            TeslimTarihi = DateTime.Today,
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

        // staj yeri ve işveren için ayrı bilgi paketleri, aynı doğrulayıcılar çalışıyor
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

        // işveren kısmı ve staj yeri adı boş olmamalı (doküman 6.4, imza ve kaşe OCR ile finalde)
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

        // dosyayı kaydediyoruz, adı rastgele olsun ki kimse tahmin edemesin
        var klasor = Path.Combine(_env.ContentRootPath, "Uploads");
        Directory.CreateDirectory(klasor);
        var kayitAdi = Guid.NewGuid() + uzanti;
        using (var akim = new FileStream(Path.Combine(klasor, kayitAdi), FileMode.Create))
        {
            model.Dosya.CopyTo(akim);
        }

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

        // rapor ve içindeki hatalar
        var rapor = new ValidationReport { Document = belge };
        foreach (var (alan, mesaj) in sorunlar)
            rapor.Issues.Add(new ValidationIssue { FieldName = alan, Message = mesaj });

        _db.Documents.Add(belge);
        _db.ValidationReports.Add(rapor);
        _db.SaveChanges();

        return RedirectToAction("Rapor", new { id = belge.Id });
    }

    // belgenin kontrol raporunu gösteriyor, öğrenci sadece kendi belgesini görebilir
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

    // iki metni büyük küçük harf ve Türkçe karaktere dikkat ederek karşılaştırıyor
    private static bool Farkli(string? a, string? b)
    {
        return string.Compare((a ?? "").Trim(), (b ?? "").Trim(),
            new CultureInfo("tr-TR"), CompareOptions.IgnoreCase) != 0;
    }
}
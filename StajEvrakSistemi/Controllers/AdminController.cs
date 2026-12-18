using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models.Entities;
using StajEvrakSistemi.Services;

namespace StajEvrakSistemi.Controllers;

// admin paneli, sadece admin rolü girebilir
[Authorize(Roles = "ROLE_ADMIN")]
public class AdminController : Controller
{
    private readonly AppDbContext _db;
    private readonly GoogleFormServisi _googleFormServisi;

    // veritabanı Program.cs'teki ayardan buraya otomatik geliyor
    public AdminController(AppDbContext db, GoogleFormServisi googleFormServisi)
    {
        _db = db;
        _googleFormServisi = googleFormServisi;
    }

    public IActionResult Index() => View();

    // veri seti yükleme sayfası
    [HttpGet]
    public IActionResult VeriSeti() => View();

    // yüklenen CSV'yi okuyup öğrencileri veritabanına kaydediyor
    [HttpPost]
    public IActionResult VeriSeti(IFormFile dosya)
    {
        if (dosya == null || dosya.Length == 0)
        {
            TempData["Mesaj"] = "Lütfen bir dosya seçin.";
            return RedirectToAction("VeriSeti");
        }

        // sunucuda da uzantıyı kontrol ediyoruz, sadece tarayıcıya güvenmiyoruz
        if (Path.GetExtension(dosya.FileName).ToLower() != ".csv")
        {
            TempData["Mesaj"] = "Sadece .csv dosyası yüklenebilir.";
            return RedirectToAction("VeriSeti");
        }

        var tarihFormatlari = new[] { "dd.MM.yyyy", "yyyy-MM-dd", "dd/MM/yyyy" };
        var gorulenler = new HashSet<string>(); // aynı dosyada tekrar eden kayıtlar için
        int eklenen = 0, atlanan = 0;
        var hatalar = new List<string>();

        using var okuyucu = new StreamReader(dosya.OpenReadStream());

        // ilk satır başlık, ayırıcının ; mü , mü olduğunu buradan anlıyoruz
        var baslik = okuyucu.ReadLine();
        if (baslik == null)
        {
            TempData["Mesaj"] = "Dosya boş.";
            return RedirectToAction("VeriSeti");
        }
        char ayirici = baslik.Contains(';') ? ';' : ',';

        string? satirMetni;
        int satir = 1;

        while ((satirMetni = okuyucu.ReadLine()) != null)
        {
            satir++;
            if (string.IsNullOrWhiteSpace(satirMetni))
                continue;

            // satırı sütunlara ayırıyoruz, sıra dokümandaki veri seti sırası
            var a = satirMetni.Split(ayirici);
            if (a.Length < 12)
            {
                hatalar.Add($"{satir}. satır eksik sütun");
                continue;
            }

            var adSoyad = a[0].Trim();
            var tc = a[1].Trim();
            var uyruk = a[2].Trim();
            var ogrNo = a[3].Trim();
            var dogumMetni = a[4].Trim();
            var adres = a[5].Trim();
            var bolum = a[6].Trim();
            var teslimYili = a[7].Trim();
            var oncekiGunMetni = a[8].Trim();
            var eposta = a[9].Trim();
            var telefon = a[10].Trim();
            var saglik = a[11].Trim();

            // giriş için en az bunlar lazım
            if (eposta == "" || ogrNo == "" || adSoyad == "")
            {
                hatalar.Add($"{satir}. satır eksik");
                continue;
            }

            // aynı öğrenci veritabanında ya da dosyada zaten varsa atla
            if (!gorulenler.Add(ogrNo) ||
                _db.Students.Any(s => s.OgrenciNo == ogrNo || s.Email == eposta))
            {
                atlanan++;
                continue;
            }

            DateTime.TryParseExact(dogumMetni, tarihFormatlari, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var dogum);
            int.TryParse(oncekiGunMetni, out var oncekiGun);

            // ilk şifre geçici olarak öğrenci numarası (hocalara sorulacak)
            var ogrenci = new Student(eposta, ogrNo)
            {
                AdSoyad = adSoyad,
                TcKimlikNo = tc,
                Uyruk = uyruk,
                OgrenciNo = ogrNo,
                DogumTarihi = dogum,
                Adres = adres,
                Bolum = bolum,
                Ek16TeslimYili = teslimYili,
                OncekiStajGunSayisi = oncekiGun,
                Telefon = telefon,
                SaglikYardimiStatusu = saglik
            };

            _db.Students.Add(ogrenci);
            eklenen++;
        }

        _db.SaveChanges();

        var mesaj = $"{eklenen} öğrenci eklendi, {atlanan} kayıt zaten vardı.";
        if (hatalar.Count > 0)
            mesaj += " Sorunlu satırlar: " + string.Join(", ", hatalar);

        TempData["Mesaj"] = mesaj;
        return RedirectToAction("VeriSeti");
    }

    // tüm başvurular (Tamamlandı olanlar ayrı sekmede), isteğe bağlı durum ve arama filtresi
    public IActionResult Basvurular(string? durum, string? ara, string? bolum, string? yil)
    {
        // her durumda kaç belge var (tamamlananlar dahil)
        ViewBag.Sayilar = _db.Documents
            .GroupBy(d => d.Status)
            .Select(g => new { g.Key, Adet = g.Count() })
            .ToDictionary(x => x.Key.ToString(), x => x.Adet);

        var sorgu = _db.Documents.Include(d => d.Student)
            .Where(d => d.Status != DocumentStatus.Tamamlandi);

        if (Enum.TryParse<DocumentStatus>(durum, out var secilen))
            sorgu = sorgu.Where(d => d.Status == secilen);

        if (!string.IsNullOrWhiteSpace(ara))
            sorgu = sorgu.Where(d => d.OgrenciAdSoyad.Contains(ara) || d.TcKimlikNo.Contains(ara));

        if (!string.IsNullOrWhiteSpace(bolum))
            sorgu = sorgu.Where(d => d.Bolum.Contains(bolum));

        if (!string.IsNullOrWhiteSpace(yil))
            sorgu = sorgu.Where(d => d.OgretimYili.Contains(yil));

        return View(sorgu.OrderByDescending(d => d.UploadedAt).ToList());
    }

    // tamamlanan başvurular, ayrı sekmede listeleniyor
    public IActionResult Tamamlandi()
    {
       var liste = _db.Documents.Include(d => d.Student)
            .Where(d => d.Status == DocumentStatus.Tamamlandi)
            .OrderByDescending(d => d.CompletedAt)
            .ToList();
        return View(liste);
    }

    // bir belgenin kontrol raporunu admin görüyor
    public IActionResult Detay(int id)
    {
        var rapor = _db.ValidationReports
            .Include(r => r.Issues)
            .Include(r => r.Document)
            .Where(r => r.DocumentId == id)
            .OrderByDescending(r => r.Id)
            .FirstOrDefault();

        if (rapor == null)
            return NotFound();

        return View(rapor);
    }

    // Onaylandı durumundaki belgeyi Tamamlandı yapıyor
    [HttpPost]
    public async Task<IActionResult> Tamamla(int id, CancellationToken cancellationToken)
    {
        var belge = _db.Documents.FirstOrDefault(d => d.Id == id);
        if (belge == null)
            return NotFound();

        // sadece onaylanmış belge tamamlanabilir
        if (belge.Status != DocumentStatus.Onaylandi)
        {
            TempData["Mesaj"] = "Sadece Onaylandı durumundaki belge tamamlanabilir.";
            return RedirectToAction("Basvurular");
        }

        belge.ChangeStatus(DocumentStatus.Tamamlandi);
        _db.SaveChanges();

        TempData["Mesaj"] = await FormuGonder(belge, cancellationToken);
        return RedirectToAction("Tamamlandi");
    }

    // admin belgeyi siliyor (doküman bölüm 5: silme sadece admin sayfasından)
    [HttpPost]
    public IActionResult Sil(int id, [FromServices] IWebHostEnvironment env)
    {
        var belge = _db.Documents.FirstOrDefault(d => d.Id == id);
        if (belge == null)
            return NotFound();

        // belgeye bağlı raporları ve içindeki hataları da siliyoruz
        var raporlar = _db.ValidationReports.Include(r => r.Issues).Where(r => r.DocumentId == id).ToList();
        foreach (var r in raporlar)
            _db.ValidationIssues.RemoveRange(r.Issues);
        _db.ValidationReports.RemoveRange(raporlar);

        // yüklenen dosyayı da diskten siliyoruz
        var yol = Path.Combine(env.ContentRootPath, "Uploads", belge.FilePath);
        if (System.IO.File.Exists(yol))
            System.IO.File.Delete(yol);

        _db.Documents.Remove(belge);
        _db.SaveChanges();

        TempData["Mesaj"] = "Belge silindi.";
        return RedirectToAction("Tamamlandi");
    }

    // admin Tamamlandı belgenin bazı alanlarını düzeltebiliyor (doküman bölüm 5: güncelleme sadece admin sayfasında)(ad soyad, staj başlangıç, staj bitiş, belgedeki gün sayısı) ve işyeri adın
    [HttpGet]
    public IActionResult Duzenle(int id)
    {
        var belge = _db.Documents.FirstOrDefault(d => d.Id == id);
        if (belge == null)
            return NotFound();

        return View(belge);
    }

    [HttpPost]
    public IActionResult Duzenle(int id, string ogrenciAdSoyad, string isyeriAdi,
        DateTime? stajBaslangic, DateTime? stajBitis, int belgedekiGunSayisi)
    {
        var belge = _db.Documents.FirstOrDefault(d => d.Id == id);
        if (belge == null)
            return NotFound();

        // sadece bu alanları alıyoruz, formdan başka alan gelse bile değişmez
        if (string.IsNullOrWhiteSpace(ogrenciAdSoyad) || string.IsNullOrWhiteSpace(isyeriAdi))
        {
            TempData["Mesaj"] = "Ad soyad ve işyeri adı boş olamaz.";
            return RedirectToAction("Duzenle", new { id });
        }

        if (stajBaslangic == null || stajBitis == null || stajBitis < stajBaslangic)
        {
            TempData["Mesaj"] = "Staj tarihleri eksik ya da bitiş başlangıçtan önce.";
            return RedirectToAction("Duzenle", new { id });
        }

        belge.OgrenciAdSoyad = ogrenciAdSoyad.Trim();
        belge.IsyeriAdi = isyeriAdi.Trim();
        belge.StajBaslangic = stajBaslangic;
        belge.StajBitis = stajBitis;
        belge.BelgedekiGunSayisi = belgedekiGunSayisi;
        _db.SaveChanges();

        TempData["Mesaj"] = "Belge güncellendi.";
        return RedirectToAction("Tamamlandi");
    }

    [HttpPost]
    public async Task<IActionResult> GoogleFormaGonder(int id, CancellationToken cancellationToken)
    {
        var belge = _db.Documents.FirstOrDefault(d => d.Id == id);
        if (belge == null)
            return NotFound();

        if (belge.Status != DocumentStatus.Tamamlandi)
        {
            TempData["Mesaj"] = "Google Form yalnızca Tamamlandı durumundaki belge için gönderilebilir.";
            return RedirectToAction("Tamamlandi");
        }

        if (belge.GoogleFormSubmittedAt.HasValue)
        {
            TempData["Mesaj"] = "Bu belgenin bilgileri Google Form'a zaten gönderildi.";
            return RedirectToAction("Tamamlandi");
        }

        TempData["Mesaj"] = await FormuGonder(belge, cancellationToken);
        return RedirectToAction("Tamamlandi");
    }

    private async Task<string> FormuGonder(
        InternshipDocument belge,
        CancellationToken cancellationToken)
    {
        var sonuc = await _googleFormServisi.GonderAsync(belge, cancellationToken);
        if (!sonuc.Basarili)
        {
            return $"Belge Tamamlandı; Google Form gönderimi başarısız oldu: {sonuc.Hata} " +
                   "Tamamlananlar sayfasından tekrar deneyebilirsiniz.";
        }

        belge.GoogleFormSubmittedAt = DateTime.UtcNow;
        _db.SaveChanges();
        return "Belge Tamamlandı ve öğrenci bilgileri Google Form'a gönderildi.";
    }

    // onaylanan ve tamamlanan belgelerden Ek-17 staj başvuru listesini (Excel) üretiyor,
    // bölüm ve öğretim yılı doluysa sadece onlar, boşsa hepsi
    public IActionResult Ek17Indir(string? bolum, string? yil, [FromServices] IWebHostEnvironment env)
    {
        var sorgu = _db.Documents
            .Where(d => d.Status == DocumentStatus.Onaylandi || d.Status == DocumentStatus.Tamamlandi);

        if (!string.IsNullOrWhiteSpace(bolum))
            sorgu = sorgu.Where(d => d.Bolum.Contains(bolum));

        if (!string.IsNullOrWhiteSpace(yil))
            sorgu = sorgu.Where(d => d.OgretimYili.Contains(yil));

        var belgeler = sorgu.ToList();
        if (belgeler.Count == 0)
        {
            TempData["Mesaj"] = "Ek-17 için Onaylandı ya da Tamamlandı durumunda belge bulunamadı.";
            return RedirectToAction("Basvurular");
        }

        var sablon = Path.Combine(env.ContentRootPath, "Templates", "Ek17Sablon.xlsx");
        if (!System.IO.File.Exists(sablon))
        {
            TempData["Mesaj"] = "Ek-17 şablonu bulunamadı (Templates/Ek17Sablon.xlsx).";
            return RedirectToAction("Basvurular");
        }

        var dosya = Ek17Uretici.Uret(belgeler, sablon);
        return File(dosya,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Ek17_{TurkiyeSaati.Simdi:yyyyMMdd_HHmm}.xlsx");
    }

}
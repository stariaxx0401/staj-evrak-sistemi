namespace StajEvrakSistemi.Models;

// evrak yükleme formundan gelen bilgiler
// OCR olmadığı için belgedeki alanları öğrenci elle giriyor
public class EvrakYukleViewModel
{
    public IFormFile? Dosya { get; set; }

    // belgede yazan öğrenci bilgileri (veritabanıyla karşılaştırılacak)
    public string? AdSoyad { get; set; }
    public string? TcKimlikNo { get; set; }
    public string? Uyruk { get; set; } = "T.C.";

    public string? OgretimYili { get; set; }
    public DateTime? StajBaslangic { get; set; }
    public DateTime? StajBitis { get; set; }

    public string? Telefon { get; set; }
    public string? Eposta { get; set; }
    public string? Adres { get; set; }
    public int? MuhendisSayisi { get; set; }
    public string? MuhendisBolumu { get; set; }
    public List<DayOfWeek> HaftalikGunler { get; set; } = new();
    public int? BelgedekiGunSayisi { get; set; }

    // öğrenci bloğu
    public DateTime? DogumTarihi { get; set; }
    public string? OgrenciNo { get; set; }
    public string? Bolum { get; set; }
    public int? OncekiStajGunSayisi { get; set; }
    public string? SaglikYardimiStatusu { get; set; }

    // staj yeri bloğu
    public string? IsyeriAdi { get; set; }
    public string? HizmetAlani { get; set; }
    public string? IsyeriTelefon { get; set; }
    public string? IsyeriFaks { get; set; }
    public string? IsyeriEposta { get; set; }
    public string? IsyeriWeb { get; set; }
    public string? IsyeriAdres { get; set; }
    public bool Yurtdisi { get; set; }
    public int? CalisanSayisi { get; set; }
    public bool UcretAliyor { get; set; }

    // işveren bloğu
    public string? IsverenAdSoyad { get; set; }
    public string? IsverenGorev { get; set; }
    public string? IsverenEposta { get; set; }
    public string? IsverenTelefon { get; set; }
}
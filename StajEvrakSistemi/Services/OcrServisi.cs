using System.Globalization;
using System.Text.Json;
using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services;

// Ek-16 görüntüsünü Gemini'ye gönderip bilgileri JSON olarak alıyor
public class OcrServisi
{
    private readonly HttpClient _http;
    private readonly IConfiguration _ayar;

    public OcrServisi(HttpClient http, IConfiguration ayar)
    {
        _http = http;
        _ayar = ayar;
    }

    // =====================================================
    // İSTEM 1: form alanlarını okuma
    // =====================================================
    private const string Istem = """
        Bu bir Ek-16 staj formu. El yazılarını oku ve sadece JSON döndür.
        Gördüğünü aynen yaz, tahmin etme ve düzeltme. Boş alan için "" yaz.
        Tarihler yyyy-MM-dd olsun.
        Anahtarlar: AdSoyad, TcKimlikNo, Uyruk, DogumTarihi, OgrenciNo, Bolum,
        OncekiStajGunSayisi, OgretimYili, Eposta, Telefon, Adres, SaglikYardimiStatusu,
        IsyeriAdi, HizmetAlani, IsyeriTelefon, IsyeriFaks, IsyeriEposta, IsyeriWeb,
        IsyeriAdres, Yurtdisi, StajBaslangic, StajBitis, BelgedekiGunSayisi,
        CalisanSayisi, MuhendisSayisi, UcretAliyor, IsverenAdSoyad, IsverenGorev,
        IsverenEposta, IsverenTelefon.
        """;

    // =====================================================
    // İSTEM 2: sadece imza, kaşe ve onay alanları (ayrı istek, tanımlı)
    // =====================================================
    private const string OnayIstemi = """
        Bu bir Ek-16 staj formunun görüntüsü. Sadece şu üç alana bak:
        1. "İşveren veya yetkilinin" bloğundaki imza ve kaşe alanı
        2. "Öğrencinin onayı" alanı
        3. "Staj danışmanının onayı" alanı

        Tanımlar:
        - İmza: kalemle ya da mürekkeple atılmış el yazısı çizgi veya paraf.
          Basılı yazı ("İmza", "Kaşe", "Ad Soyad" gibi etiketler) imza sayılmaz.
        - Kaşe: kurum adı ya da unvan içeren kauçuk mühür izi (çoğunlukla daire
          veya dikdörtgen çerçeveli, renkli mürekkep). Düz basılı metin ve imza kaşe sayılmaz.
        - Bir alanda sadece basılı etiket ya da boşluk varsa o alan BOŞ sayılır.
        - Emin değilsen false yaz. Tahmin etme.

        Sadece aşağıdaki JSON'u döndür. Anahtar sırasını değiştirme, her alan için
        önce ne gördüğünü kısaca yaz, sonra kararı ver:
        {
          "IsverenGorunen": "işveren imza/kaşe alanında gördüklerin",
          "IsverenImzaVar": true veya false,
          "IsverenKaseVar": true veya false,
          "OgrenciGorunen": "öğrenci onay alanında gördüklerin",
          "OgrenciOnayImzali": true veya false,
          "DanismanGorunen": "danışman onay alanında gördüklerin",
          "DanismanOnayDolu": true veya false
        }
        """;

    // =====================================================
    // GEMINI ÇAĞRISI, hata olursa "HATA ..." ile başlayan metin dönüyor
    // =====================================================
    // =====================================================
    // GEMINI ÇAĞRISI, hata olursa "HATA ..." ile başlayan metin dönüyor
    // =====================================================
    public async Task<string> Oku(Stream dosya, string tur, string? istem = null)
    {
        if (string.IsNullOrWhiteSpace(_ayar["Gemini:ApiKey"]) || string.IsNullOrWhiteSpace(_ayar["Gemini:Model"]))
            return "HATA: Gemini anahtarı ya da model adı bu bilgisayarda kayıtlı değil (user-secrets).";

        using var bellek = new MemoryStream();
        await dosya.CopyToAsync(bellek);
        var veri = Convert.ToBase64String(bellek.ToArray());

        // önce asıl model, olmazsa yedek model
        var modeller = new[] { _ayar["Gemini:Model"]!, _ayar["Gemini:YedekModel"] ?? "gemini-3.1-flash-lite" };
        var sonHata = "";

        foreach (var model in modeller)
        {
            for (int deneme = 0; deneme < 2; deneme++)
            {
                var adres = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent";
                var istek = new HttpRequestMessage(HttpMethod.Post, adres)
                {
                    Content = JsonContent.Create(new
                    {
                        contents = new[] { new { parts = new object[] {
                        new { text = istem ?? Istem },
                        new { inline_data = new { mime_type = tur, data = veri } }
                    } } },
                        // temperature 0: aynı belgeye her seferinde aynı cevap
                        generationConfig = new { response_mime_type = "application/json", temperature = 0 }
                    })
                };
                istek.Headers.Add("x-goog-api-key", _ayar["Gemini:ApiKey"]);

                HttpResponseMessage yanit;
                string json;
                try
                {
                    // her model için en fazla 45 saniye bekliyoruz
                    using var sure = new CancellationTokenSource(TimeSpan.FromSeconds(45));
                    yanit = await _http.SendAsync(istek, sure.Token);
                    json = await yanit.Content.ReadAsStringAsync(sure.Token);
                }
                catch (OperationCanceledException)
                {
                    // model cevap vermedi, bekleme sıradaki modele geç
                    sonHata = $"HATA zaman aşımı ({model}): model 45 saniyede cevap vermedi.";
                    break;
                }

                if (yanit.IsSuccessStatusCode)
                {
                    using var belge = JsonDocument.Parse(json);
                    return belge.RootElement.GetProperty("candidates")[0]
                        .GetProperty("content").GetProperty("parts")[0]
                        .GetProperty("text").GetString() ?? "";
                }

                sonHata = $"HATA {(int)yanit.StatusCode} {yanit.ReasonPhrase} ({model}): " + json;

                // 503 yoğunluk: biraz bekleyip aynı modeli tekrar dene, diğerlerinde sıradaki modele geç
                if ((int)yanit.StatusCode == 503 && deneme == 0)
                    await Task.Delay(3000);
                else
                    break;
            }
        }

        return sonHata;
    }

    // model bazen JSON'u ``` bloğu içinde döndürüyor
    private static string Temizle(string ham)
    {
        ham = ham.Trim();
        if (ham.StartsWith("```"))
        {
            ham = ham.Trim('`').Trim();
            if (ham.StartsWith("json", StringComparison.OrdinalIgnoreCase))
                ham = ham[4..].Trim();
        }
        return ham;
    }

    // =====================================================
    // İMZA, KAŞE VE ONAY ALANLARI (ayrı ve tanımlı istek)
    // =====================================================
    public async Task<OnayDurumu> OnayAlanlariOku(Stream dosya, string tur)
    {
        var ham = await Oku(dosya, tur, OnayIstemi);
        if (ham.StartsWith("HATA"))
            throw new InvalidOperationException(ham);

        using var belge = JsonDocument.Parse(Temizle(ham));
        var k = belge.RootElement.ValueKind == JsonValueKind.Array ? belge.RootElement[0] : belge.RootElement;

        bool B(string ad) => k.TryGetProperty(ad, out var v) && v.ValueKind == JsonValueKind.True;
        string Y(string ad) => k.TryGetProperty(ad, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? "" : "";

        return new OnayDurumu
        {
            IsverenImzaVar = B("IsverenImzaVar"),
            IsverenKaseVar = B("IsverenKaseVar"),
            OgrenciOnayImzali = B("OgrenciOnayImzali"),
            DanismanOnayDolu = B("DanismanOnayDolu"),
            IsverenGorunen = Y("IsverenGorunen"),
            OgrenciGorunen = Y("OgrenciGorunen"),
            DanismanGorunen = Y("DanismanGorunen")
        };
    }

    // =====================================================
    // FORM ALANLARI (Belgeden doldur düğmesi için)
    // =====================================================
    public async Task<OcrSonuc> FormOku(Stream dosya, string tur)
    {
        var ham = await Oku(dosya, tur);
        if (ham.StartsWith("HATA"))
            throw new InvalidOperationException(ham);

        using var belge = JsonDocument.Parse(Temizle(ham));
        var k = belge.RootElement.ValueKind == JsonValueKind.Array ? belge.RootElement[0] : belge.RootElement;

        // alan yazı da olabilir sayı da, hepsini metne çeviriyoruz
        string S(string ad)
        {
            if (!k.TryGetProperty(ad, out var v)) return "";
            return v.ValueKind switch
            {
                JsonValueKind.String => v.GetString()?.Trim() ?? "",
                JsonValueKind.Number => v.ToString(),
                JsonValueKind.True => "true",
                _ => ""
            };
        }
        int? N(string ad) => int.TryParse(S(ad), out var n) ? n : null;
        DateTime? T(string ad) => DateTime.TryParseExact(S(ad), new[] { "yyyy-MM-dd", "d.M.yyyy", "d/M/yyyy" },
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
        bool E(string ad)
        {
            // sadece tek başına E / EVET / TRUE kabul, "E / H" gibi etiketler Evet sayılmasın
            var s = S(ad).ToUpper(new CultureInfo("tr-TR")).Trim(' ', '.', '(', ')');
            return s == "E" || s == "EVET" || s == "TRUE";
        }

        return new OcrSonuc
        {
            Form = new EvrakYukleViewModel
            {
                AdSoyad = S("AdSoyad"),
                TcKimlikNo = S("TcKimlikNo"),
                Uyruk = S("Uyruk"),
                DogumTarihi = T("DogumTarihi"),
                OgrenciNo = S("OgrenciNo"),
                Bolum = S("Bolum"),
                OncekiStajGunSayisi = N("OncekiStajGunSayisi"),
                OgretimYili = S("OgretimYili"),
                Eposta = S("Eposta"),
                Telefon = S("Telefon"),
                Adres = S("Adres"),
                SaglikYardimiStatusu = S("SaglikYardimiStatusu"),

                IsyeriAdi = S("IsyeriAdi"),
                HizmetAlani = S("HizmetAlani"),
                IsyeriTelefon = S("IsyeriTelefon"),
                IsyeriFaks = S("IsyeriFaks"),
                IsyeriEposta = S("IsyeriEposta"),
                IsyeriWeb = S("IsyeriWeb"),
                IsyeriAdres = S("IsyeriAdres"),
                Yurtdisi = E("Yurtdisi"),
                StajBaslangic = T("StajBaslangic"),
                StajBitis = T("StajBitis"),
                BelgedekiGunSayisi = N("BelgedekiGunSayisi"),
                CalisanSayisi = N("CalisanSayisi"),
                MuhendisSayisi = N("MuhendisSayisi"),
                UcretAliyor = E("UcretAliyor"),

                IsverenAdSoyad = S("IsverenAdSoyad"),
                IsverenGorev = S("IsverenGorev"),
                IsverenEposta = S("IsverenEposta"),
                IsverenTelefon = S("IsverenTelefon")
            }
        };
    }
}
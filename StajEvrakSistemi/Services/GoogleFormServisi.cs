using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using StajEvrakSistemi.Models.Entities;

namespace StajEvrakSistemi.Services;

public sealed class GoogleFormServisi
{
    private static readonly IReadOnlyDictionary<string, string> BeklenenGirisler =
        new Dictionary<string, string>
        {
            ["Adı"] = "234788208",
            ["T.C. Kimlik Numarası"] = "337068991",
            ["Öğrenci Numarası"] = "1516875832",
            ["Öğrenci E-posta Adresi"] = "523971480",
            ["Öğrenci Telefonu"] = "45003180",
            ["İkametgâh Adresi"] = "2105459398",
            ["İşletme Adı ve Adresi"] = "1881658570",
            ["Soyadı"] = "435440696",
            ["Doğum Tarihi (YYYY-AA-GG)"] = "1100124714",
            ["Sağlık Yardım Statüsü (1-6)"] = "437699880",
            ["Staj Bitiş Tarihi (YYYY-AA-GG)"] = "860844193",
            ["Staj Gün Sayısı"] = "1019949109",
            ["Devam Etmediği Günler"] = "314286119",
            ["Yurtdışı Stajı (E/H)"] = "540575269",
            ["Staj Başlangıç Tarihi (YYYY-AA-GG)"] = "1765220"
        };

    private static readonly Regex SoruBloguDeseni = new(
        "<div\\b[^>]*jsmodel=\"CP1oW\"[^>]*data-params=\"(?<params>[^\"]+)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex GirisKimligiDeseni = new(
        "\\[\\d+,\"(?<label>[^\"]+)\"\\s*,[^,]*,\\d+,\\[\\[(?<id>\\d+)",
        RegexOptions.Compiled);

    private static readonly Regex FormDeseni = new(
        "<form\\b(?<attributes>[^>]*)>(?<body>.*?)</form>",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

    private readonly HttpClient _http;
    private readonly ILogger<GoogleFormServisi> _logger;
    private readonly string? _formGoruntulemeAdresi;

    public GoogleFormServisi(
        HttpClient http,
        IConfiguration configuration,
        ILogger<GoogleFormServisi> logger)
    {
        _http = http;
        _logger = logger;
        _formGoruntulemeAdresi = configuration["GoogleForm:ViewUrl"];
    }

    public async Task<GoogleFormGonderimSonucu> GonderAsync(
        InternshipDocument belge,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(_formGoruntulemeAdresi, UriKind.Absolute, out var formAdresi) ||
            formAdresi.Scheme != Uri.UriSchemeHttps ||
            formAdresi.Host != "docs.google.com" ||
            !formAdresi.AbsolutePath.StartsWith("/forms/d/e/", StringComparison.Ordinal) ||
            !formAdresi.AbsolutePath.EndsWith("/viewform", StringComparison.Ordinal))
        {
            return GoogleFormGonderimSonucu.Basarisiz("Google Form adresi geçerli değil.");
        }

        try
        {
            using var formYaniti = await _http.GetAsync(formAdresi, cancellationToken);
            if (!formYaniti.IsSuccessStatusCode)
            {
                return GoogleFormGonderimSonucu.Basarisiz(
                    $"Google Form sayfası açılamadı (HTTP {(int)formYaniti.StatusCode}).");
            }

            var sayfaIcerigi = await formYaniti.Content.ReadAsStringAsync(cancellationToken);
            var formBilgisi = FormuCoz(sayfaIcerigi);
            if (!formBilgisi.Basarili)
                return GoogleFormGonderimSonucu.Basarisiz(formBilgisi.Hata!);

            var gonderilecekAlanlar = new List<KeyValuePair<string, string>>(formBilgisi.GizliAlanlar);
            gonderilecekAlanlar.AddRange(CevaplariOlustur(belge));

            using var icerik = new FormUrlEncodedContent(gonderilecekAlanlar);
            using var gonderimYaniti = await _http.PostAsync(
                formBilgisi.YanitAdresi!,
                icerik,
                cancellationToken);

            if (!gonderimYaniti.IsSuccessStatusCode)
            {
                return GoogleFormGonderimSonucu.Basarisiz(
                    $"Google Form yanıtı kabul etmedi (HTTP {(int)gonderimYaniti.StatusCode}).");
            }

            return GoogleFormGonderimSonucu.Gonderildi();
        }
        catch (HttpRequestException exception)
        {
            _logger.LogWarning(exception, "Belge {BelgeId} için Google Form gönderimi başarısız oldu.", belge.Id);
            return GoogleFormGonderimSonucu.Basarisiz("Google Form'a bağlanılamadı.");
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(exception, "Belge {BelgeId} için Google Form gönderimi zaman aşımına uğradı.", belge.Id);
            return GoogleFormGonderimSonucu.Basarisiz("Google Form bağlantısı zaman aşımına uğradı.");
        }
    }

    private static (bool Basarili, string? Hata, Uri? YanitAdresi, List<KeyValuePair<string, string>> GizliAlanlar)
        FormuCoz(string sayfaIcerigi)
    {
        var bulunanGirisler = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match soruBlogu in SoruBloguDeseni.Matches(sayfaIcerigi))
        {
            var soruParametreleri = WebUtility.HtmlDecode(soruBlogu.Groups["params"].Value);
            var girisEslesmesi = GirisKimligiDeseni.Match(soruParametreleri);
            if (girisEslesmesi.Success)
                bulunanGirisler[girisEslesmesi.Groups["label"].Value] = girisEslesmesi.Groups["id"].Value;
        }

        foreach (var beklenenGiris in BeklenenGirisler)
        {
            if (!bulunanGirisler.TryGetValue(beklenenGiris.Key, out var bulunanKimlik) ||
                bulunanKimlik != beklenenGiris.Value)
            {
                return (false,
                    $"Google Form alanı değişmiş veya bulunamıyor: {beklenenGiris.Key}. Form alan eşlemesini güncelleyin.",
                    null,
                    new());
            }
        }

        var formEslesmesi = FormDeseni.Match(sayfaIcerigi);
        if (!formEslesmesi.Success)
            return (false, "Google Form gönderim bilgileri okunamadı.", null, new());

        var gonderimAdresi = NitelikOku(formEslesmesi.Groups["attributes"].Value, "action");
        if (!Uri.TryCreate(gonderimAdresi, UriKind.Absolute, out var yanitAdresi) ||
            yanitAdresi.Scheme != Uri.UriSchemeHttps ||
            yanitAdresi.Host != "docs.google.com" ||
            !yanitAdresi.AbsolutePath.StartsWith("/forms/d/e/", StringComparison.Ordinal) ||
            !yanitAdresi.AbsolutePath.EndsWith("/formResponse", StringComparison.Ordinal))
        {
            return (false, "Google Form gönderim adresi geçerli değil.", null, new());
        }

        var gizliAlanlar = new List<KeyValuePair<string, string>>();
        foreach (Match alanEslesmesi in Regex.Matches(
                     formEslesmesi.Groups["body"].Value,
                     "<input\\b[^>]*>",
                     RegexOptions.IgnoreCase))
        {
            var alanEtiketi = alanEslesmesi.Value;
            if (!string.Equals(NitelikOku(alanEtiketi, "type"), "hidden", StringComparison.OrdinalIgnoreCase))
                continue;

            var alanAdi = NitelikOku(alanEtiketi, "name");
            if (!string.IsNullOrEmpty(alanAdi))
                gizliAlanlar.Add(new(alanAdi, NitelikOku(alanEtiketi, "value") ?? ""));
        }

        var zorunluAlanlar = new[] { "fvv", "partialResponse", "pageHistory", "fbzx" };
        if (zorunluAlanlar.Any(zorunluAlan => gizliAlanlar.All(alan => alan.Key != zorunluAlan)))
            return (false, "Google Form oturum bilgileri okunamadı.", null, new());

        return (true, null, yanitAdresi, gizliAlanlar);
    }

    private static string? NitelikOku(string nitelikler, string ad)
    {
        var eslesme = Regex.Match(
            nitelikler,
            $"\\b{Regex.Escape(ad)}=\"([^\"]*)\"",
            RegexOptions.IgnoreCase);
        return eslesme.Success ? WebUtility.HtmlDecode(eslesme.Groups[1].Value) : null;
    }

    private static IEnumerable<KeyValuePair<string, string>> CevaplariOlustur(InternshipDocument belge)
    {
        var (ad, soyad) = AdSoyadiAyir(belge.OgrenciAdSoyad);
        var gunSayisi = belge.HesaplananGunSayisi > 0
            ? belge.HesaplananGunSayisi
            : belge.BelgedekiGunSayisi;
        var isletme = string.IsNullOrWhiteSpace(belge.IsyeriAdres)
            ? belge.IsyeriAdi.Trim()
            : $"{belge.IsyeriAdi.Trim()} - {belge.IsyeriAdres.Trim()}";

        var cevaplar = new List<KeyValuePair<string, string>>
        {
            Cevap("Adı", ad),
            Cevap("T.C. Kimlik Numarası", belge.TcKimlikNo),
            Cevap("Öğrenci Numarası", belge.OgrenciNo),
            Cevap("Öğrenci E-posta Adresi", belge.Eposta),
            Cevap("Öğrenci Telefonu", belge.Telefon),
            Cevap("İkametgâh Adresi", belge.Adres),
            Cevap("İşletme Adı ve Adresi", isletme),
            Cevap("Soyadı", soyad),
            Cevap("Sağlık Yardım Statüsü (1-6)", belge.SaglikYardimiStatusu),
            Cevap("Staj Gün Sayısı", gunSayisi.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            Cevap("Devam Etmediği Günler", ""),
            Cevap("Yurtdışı Stajı (E/H)", belge.Yurtdisi ? "Evet" : "Hayır")
        };

        TarihEkle(cevaplar, "Doğum Tarihi (YYYY-AA-GG)", belge.DogumTarihi);
        TarihEkle(cevaplar, "Staj Bitiş Tarihi (YYYY-AA-GG)", belge.StajBitis);
        TarihEkle(cevaplar, "Staj Başlangıç Tarihi (YYYY-AA-GG)", belge.StajBaslangic);

        return cevaplar;
    }

    private static KeyValuePair<string, string> Cevap(string alan, string? deger)
        => new($"entry.{BeklenenGirisler[alan]}", deger?.Trim() ?? "");

    private static void TarihEkle(
        ICollection<KeyValuePair<string, string>> cevaplar,
        string alan,
        DateTime? tarih)
    {
        if (!tarih.HasValue)
            return;

        var onek = $"entry.{BeklenenGirisler[alan]}";
        cevaplar.Add(new($"{onek}_year", tarih.Value.Year.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        cevaplar.Add(new($"{onek}_month", tarih.Value.Month.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        cevaplar.Add(new($"{onek}_day", tarih.Value.Day.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static (string Ad, string Soyad) AdSoyadiAyir(string adSoyad)
    {
        var parcalar = adSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parcalar.Length switch
        {
            0 => ("", ""),
            1 => (parcalar[0], ""),
            _ => (string.Join(' ', parcalar[..^1]), parcalar[^1])
        };
    }
}

public sealed record GoogleFormGonderimSonucu(bool Basarili, string? Hata)
{
    public static GoogleFormGonderimSonucu Gonderildi() => new(true, null);
    public static GoogleFormGonderimSonucu Basarisiz(string hata) => new(false, hata);
}

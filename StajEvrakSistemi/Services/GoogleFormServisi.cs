using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using StajEvrakSistemi.Models.Entities;

namespace StajEvrakSistemi.Services;

public sealed class GoogleFormServisi
{
    private static readonly string[] BeklenenAlanlar =
    {
        "Adı",
        "T.C. Kimlik Numarası",
        "Öğrenci Numarası",
        "Öğrenci E-posta Adresi",
        "Öğrenci Telefonu",
        "İkametgâh Adresi",
        "İşletme Adı ve Adresi",
        "Soyadı",
        "Doğum Tarihi (YYYY-AA-GG)",
        "Sağlık Yardım Statüsü (1-6)",
        "Staj Bitiş Tarihi (YYYY-AA-GG)",
        "Staj Gün Sayısı",
        "Devam Etmediği Günler",
        "Yurtdışı Stajı (E/H)",
        "Staj Başlangıç Tarihi (YYYY-AA-GG)"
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
    private readonly IHttpClientFactory _httpIstemcisiUretici;
    private readonly ILogger<GoogleFormServisi> _logger;
    private readonly string? _formGoruntulemeAdresi;

    public GoogleFormServisi(
        HttpClient http,
        IHttpClientFactory httpIstemcisiUretici,
        IConfiguration configuration,
        ILogger<GoogleFormServisi> logger)
    {
        _http = http;
        _httpIstemcisiUretici = httpIstemcisiUretici;
        _logger = logger;
        _formGoruntulemeAdresi = configuration["GoogleForm:ViewUrl"];
    }

    public async Task<GoogleFormGonderimSonucu> GonderAsync(
        InternshipDocument belge,
        CancellationToken cancellationToken = default)
    {
        var kullanilacakAdres = string.IsNullOrWhiteSpace(belge.GoogleFormUrl)
            ? _formGoruntulemeAdresi
            : belge.GoogleFormUrl;

        if (!Uri.TryCreate(kullanilacakAdres, UriKind.Absolute, out var formAdresi) ||
            !FormGoruntulemeAdresiGecerliMi(formAdresi, kisaAdresOlabilir: true))
        {
            return GoogleFormGonderimSonucu.Basarisiz("Google Form adresi geçerli değil.");
        }

        try
        {
            var (sonAdres, sayfaIcerigi, hata) = await FormSayfasiniGetirAsync(formAdresi, cancellationToken);
            if (hata != null)
                return GoogleFormGonderimSonucu.Basarisiz(hata);

            var formBilgisi = FormuCoz(sayfaIcerigi!, sonAdres!);
            if (!formBilgisi.Basarili)
                return GoogleFormGonderimSonucu.Basarisiz(formBilgisi.Hata!);

            var gonderilecekAlanlar = new List<KeyValuePair<string, string>>(formBilgisi.GizliAlanlar);
            gonderilecekAlanlar.AddRange(CevaplariOlustur(belge, formBilgisi.AlanKimlikleri!));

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

    private async Task<(Uri? SonAdres, string? SayfaIcerigi, string? Hata)> FormSayfasiniGetirAsync(
        Uri formAdresi,
        CancellationToken cancellationToken)
    {
        var mevcutAdres = formAdresi;
        using var formIstemcisi = _httpIstemcisiUretici.CreateClient("GoogleFormOku");
        for (var yonlendirmeSayisi = 0; yonlendirmeSayisi <= 5; yonlendirmeSayisi++)
        {
            using var yanit = await formIstemcisi.GetAsync(mevcutAdres, cancellationToken);
            if (!YonlendirmeMi(yanit.StatusCode))
            {
                if (!yanit.IsSuccessStatusCode)
                {
                    return (null, null,
                        $"Google Form sayfası açılamadı (HTTP {(int)yanit.StatusCode}).");
                }

                if (!FormGoruntulemeAdresiGecerliMi(mevcutAdres, kisaAdresOlabilir: false))
                    return (null, null, "Google Form yönlendirme adresi geçerli değil.");

                return (mevcutAdres,
                    await yanit.Content.ReadAsStringAsync(cancellationToken),
                    null);
            }

            if (yonlendirmeSayisi == 5 || yanit.Headers.Location == null)
                return (null, null, "Google Form adresi çok fazla yönlendirme yaptı.");

            var yeniAdres = yanit.Headers.Location.IsAbsoluteUri
                ? yanit.Headers.Location
                : new Uri(mevcutAdres, yanit.Headers.Location);
            if (!FormGoruntulemeAdresiGecerliMi(yeniAdres, kisaAdresOlabilir: false))
                return (null, null, "Google Form güvenli olmayan bir adrese yönlendirdi.");

            mevcutAdres = yeniAdres;
        }

        return (null, null, "Google Form sayfası açılamadı.");
    }

    private static bool FormGoruntulemeAdresiGecerliMi(Uri adres, bool kisaAdresOlabilir)
    {
        if (adres.Scheme != Uri.UriSchemeHttps)
            return false;

        if (kisaAdresOlabilir && adres.Host.Equals("forms.gle", StringComparison.OrdinalIgnoreCase))
            return true;

        return adres.Host.Equals("docs.google.com", StringComparison.OrdinalIgnoreCase) &&
               FormKimliginiBul(adres, "viewform") != null;
    }

    private static bool YonlendirmeMi(HttpStatusCode kod)
        => kod is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Redirect
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    private static (
        bool Basarili,
        string? Hata,
        Uri? YanitAdresi,
        List<KeyValuePair<string, string>> GizliAlanlar,
        IReadOnlyDictionary<string, string>? AlanKimlikleri)
        FormuCoz(string sayfaIcerigi, Uri goruntulemeAdresi)
    {
        var bulunanGirisler = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match soruBlogu in SoruBloguDeseni.Matches(sayfaIcerigi))
        {
            var soruParametreleri = WebUtility.HtmlDecode(soruBlogu.Groups["params"].Value);
            var girisEslesmesi = GirisKimligiDeseni.Match(soruParametreleri);
            if (girisEslesmesi.Success)
                bulunanGirisler[girisEslesmesi.Groups["label"].Value] = girisEslesmesi.Groups["id"].Value;
        }

        foreach (var beklenenAlan in BeklenenAlanlar)
        {
            if (!bulunanGirisler.ContainsKey(beklenenAlan))
            {
                return (false,
                    $"Google Form alanı değişmiş veya bulunamıyor: {beklenenAlan}. Form alan eşlemesini kontrol edin.",
                    null,
                    new(),
                    null);
            }
        }

        var formEslesmesi = FormDeseni.Match(sayfaIcerigi);
        if (!formEslesmesi.Success)
            return (false, "Google Form gönderim bilgileri okunamadı.", null, new(), null);

        var gonderimAdresi = NitelikOku(formEslesmesi.Groups["attributes"].Value, "action");
        if (!Uri.TryCreate(gonderimAdresi, UriKind.Absolute, out var yanitAdresi) ||
            yanitAdresi.Scheme != Uri.UriSchemeHttps ||
            yanitAdresi.Host != "docs.google.com" ||
            FormKimliginiBul(yanitAdresi, "formResponse") == null)
        {
            return (false, "Google Form gönderim adresi geçerli değil.", null, new(), null);
        }

        if (!AyniFormMu(goruntulemeAdresi, yanitAdresi))
            return (false, "Google Form yanıt adresi açılan formla eşleşmiyor.", null, new(), null);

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
            return (false, "Google Form oturum bilgileri okunamadı.", null, new(), null);

        return (true, null, yanitAdresi, gizliAlanlar, bulunanGirisler);
    }

    private static bool AyniFormMu(Uri goruntulemeAdresi, Uri yanitAdresi)
    {
        var goruntulemeKimligi = FormKimliginiBul(goruntulemeAdresi, "viewform");
        var yanitKimligi = FormKimliginiBul(yanitAdresi, "formResponse");
        return goruntulemeKimligi != null &&
               string.Equals(goruntulemeKimligi, yanitKimligi, StringComparison.Ordinal);
    }

    private static string? FormKimliginiBul(Uri adres, string sonBolum)
    {
        var bolumler = adres.AbsolutePath.Split('/');
        if (bolumler.Length == 6 &&
            bolumler[1] == "forms" &&
            bolumler[2] == "d" &&
            bolumler[3] == "e" &&
            bolumler[4].Length > 0 &&
            bolumler[5] == sonBolum)
        {
            return bolumler[4];
        }

        if (bolumler.Length == 5 &&
            bolumler[1] == "forms" &&
            bolumler[2] == "d" &&
            bolumler[3].Length > 0 &&
            bolumler[4] == sonBolum)
        {
            return bolumler[3];
        }

        return null;
    }

    private static string? NitelikOku(string nitelikler, string ad)
    {
        var eslesme = Regex.Match(
            nitelikler,
            $"\\b{Regex.Escape(ad)}=\"([^\"]*)\"",
            RegexOptions.IgnoreCase);
        return eslesme.Success ? WebUtility.HtmlDecode(eslesme.Groups[1].Value) : null;
    }

    private static IEnumerable<KeyValuePair<string, string>> CevaplariOlustur(
        InternshipDocument belge,
        IReadOnlyDictionary<string, string> alanKimlikleri)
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
            Cevap(alanKimlikleri, "Adı", ad),
            Cevap(alanKimlikleri, "T.C. Kimlik Numarası", belge.TcKimlikNo),
            Cevap(alanKimlikleri, "Öğrenci Numarası", belge.OgrenciNo),
            Cevap(alanKimlikleri, "Öğrenci E-posta Adresi", belge.Eposta),
            Cevap(alanKimlikleri, "Öğrenci Telefonu", belge.Telefon),
            Cevap(alanKimlikleri, "İkametgâh Adresi", belge.Adres),
            Cevap(alanKimlikleri, "İşletme Adı ve Adresi", isletme),
            Cevap(alanKimlikleri, "Soyadı", soyad),
            Cevap(alanKimlikleri, "Sağlık Yardım Statüsü (1-6)", belge.SaglikYardimiStatusu),
            Cevap(alanKimlikleri, "Staj Gün Sayısı", gunSayisi.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            Cevap(alanKimlikleri, "Devam Etmediği Günler", ""),
            Cevap(alanKimlikleri, "Yurtdışı Stajı (E/H)", belge.Yurtdisi ? "Evet" : "Hayır")
        };

        TarihEkle(cevaplar, alanKimlikleri, "Doğum Tarihi (YYYY-AA-GG)", belge.DogumTarihi);
        TarihEkle(cevaplar, alanKimlikleri, "Staj Bitiş Tarihi (YYYY-AA-GG)", belge.StajBitis);
        TarihEkle(cevaplar, alanKimlikleri, "Staj Başlangıç Tarihi (YYYY-AA-GG)", belge.StajBaslangic);

        return cevaplar;
    }

    private static KeyValuePair<string, string> Cevap(
        IReadOnlyDictionary<string, string> alanKimlikleri,
        string alan,
        string? deger)
        => new($"entry.{alanKimlikleri[alan]}", deger?.Trim() ?? "");

    private static void TarihEkle(
        ICollection<KeyValuePair<string, string>> cevaplar,
        IReadOnlyDictionary<string, string> alanKimlikleri,
        string alan,
        DateTime? tarih)
    {
        if (!tarih.HasValue)
            return;

        var onek = $"entry.{alanKimlikleri[alan]}";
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

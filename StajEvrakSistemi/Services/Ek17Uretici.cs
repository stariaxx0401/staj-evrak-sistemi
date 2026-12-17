using System.Globalization;
using ClosedXML.Excel;
using StajEvrakSistemi.Models.Entities;

namespace StajEvrakSistemi.Services;

// Ek-17 "Staj Başvuru Listesi" şablonunu belgelerle doldurup Excel olarak üretiyor.
// Bölüm ve öğretim yılı başına ayrı liste, her sayfada en fazla 17 öğrenci.
public static class Ek17Uretici
{
    private static readonly CultureInfo Tr = new("tr-TR");

    private const string SablonSayfasi = "Ek17 Formu";
    private const int IlkSatir = 6;        // şablonda ilk öğrenci satırı
    private const int SayfadakiSatir = 17; // şablonda 6 ile 22 arası

    public static byte[] Uret(IEnumerable<InternshipDocument> belgeler, string sablonYolu)
    {
        using var kitap = new XLWorkbook(sablonYolu);
        var sablon = kitap.Worksheet(SablonSayfasi);
        var sirala = StringComparer.Create(Tr, true);

        // aynı bölüm ve aynı dönemdeki belgeler aynı listede
        var gruplar = belgeler
            .GroupBy(b => (Bolum: b.Bolum.Trim(), Donem: b.OgretimYili.Trim()))
            .OrderBy(g => g.Key.Bolum, sirala)
            .ThenBy(g => g.Key.Donem, sirala);

        int sayfaNo = 0;
        foreach (var grup in gruplar)
        {
            var ogrenciler = grup.OrderBy(b => b.OgrenciAdSoyad, sirala).ToList();

            // 17'den fazla öğrenci varsa şablon kopyalanıp yeni sayfa açılıyor
            for (int baslangic = 0; baslangic < ogrenciler.Count; baslangic += SayfadakiSatir)
            {
                sayfaNo++;
                var ws = sablon.CopyTo($"Ek17-{sayfaNo}");

                SayfaAyarla(ws);
                BaslikDoldur(ws, grup.Key.Bolum, grup.Key.Donem);

                var parca = ogrenciler.Skip(baslangic).Take(SayfadakiSatir).ToList();
                for (int i = 0; i < parca.Count; i++)
                    SatirDoldur(ws, IlkSatir + i, parca[i]);
            }
        }

        // boş şablon sayfası ve şablondaki ikinci boş sayfa çıktıda kalmasın
        sablon.Delete();
        if (kitap.Worksheets.Contains("Sayfa2"))
            kitap.Worksheet("Sayfa2").Delete();

        using var bellek = new MemoryStream();
        kitap.SaveAs(bellek);
        return bellek.ToArray();
    }

    // şablondaki H ve I sütunları tarih için dar, E de 11 haneli TC için dar kalıyor
    private static void SayfaAyarla(IXLWorksheet ws)
    {
        ws.Column("E").Width = 13.5;
        ws.Column("H").Width = 10.8;
        ws.Column("I").Width = 10.8;
        ws.Column("J").Width = 8.5;

        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.FitToPages(1, 1);
    }

    private static void BaslikDoldur(IXLWorksheet ws, string bolum, string donem)
    {
        // şablonda "…… MÜHENDİSLİĞİ BÖLÜMÜ" yazıyor, boşluğa bölüm adı geliyor
        var bolumBuyuk = bolum.ToUpper(Tr);
        const string ek = "MÜHENDİSLİĞİ";
        if (bolumBuyuk.EndsWith(ek))
            bolumBuyuk = bolumBuyuk[..^ek.Length].Trim();

        ws.Cell("B2").Value = $"KOCAELİ ÜNİVERSİTESİ {bolumBuyuk} MÜHENDİSLİĞİ BÖLÜMÜ";
        ws.Cell("B3").Value = $"{donem.ToUpper(Tr)}   EĞİTİM ÖĞRETİM DÖNEMİ STAJ BAŞVURU LİSTESİ";

        ws.Cell("C27").Value = "Tarih : " + TurkiyeSaati.Bugun.ToString("dd.MM.yyyy");
    }

    private static void SatirDoldur(IXLWorksheet ws, int satir, InternshipDocument b)
    {
        var (ad, soyad) = AdSoyadAyir(b.OgrenciAdSoyad);

        // 99 ile başlayan TC yabancı uyrukludur, dipnota göre uyruk da yazılıyor
        var tc = b.TcKimlikNo.Trim();
        bool yabanci = tc.StartsWith("99");
        var tcMetni = yabanci ? tc + "\n" + b.Uyruk.Trim() : tc;

        int gun = b.HesaplananGunSayisi > 0 ? b.HesaplananGunSayisi : b.BelgedekiGunSayisi;

        var isletme = string.IsNullOrWhiteSpace(b.IsyeriAdres)
            ? b.IsyeriAdi.Trim()
            : $"{b.IsyeriAdi.Trim()} - {b.IsyeriAdres.Trim()}";

        Yaz(ws, satir, "C", ad, ortala: false);
        Yaz(ws, satir, "D", soyad, ortala: false);
        Yaz(ws, satir, "E", tcMetni);

        if (b.DogumTarihi.HasValue)
            Yaz(ws, satir, "F", b.DogumTarihi.Value, bicim: "dd.mm.yyyy");

        // şablonda G sütunu tarih biçimli, 1-6 arası rakam tarih gibi görünmesin diye metin yazıyoruz
        Yaz(ws, satir, "G", b.SaglikYardimiStatusu.Trim(), bicim: "@");

        if (b.StajBaslangic.HasValue)
            Yaz(ws, satir, "H", b.StajBaslangic.Value, bicim: "dd.mm.yyyy");
        if (b.StajBitis.HasValue)
            Yaz(ws, satir, "I", b.StajBitis.Value, bicim: "dd.mm.yyyy");

        Yaz(ws, satir, "J", gun);

        // "Devam Etmediği Günler" sistemde tutulmuyor, elle doldurulsun diye boş bırakıyoruz
        Yaz(ws, satir, "K", "");

        Yaz(ws, satir, "L", b.Yurtdisi ? "E" : "H");
        Yaz(ws, satir, "M", isletme, boyut: 8);

        // uzun işletme adresi sığsın diye satır yüksekliği metne göre
        int satirSayisi = Math.Max(yabanci ? 2 : 1, (int)Math.Ceiling(isletme.Length / 32.0));
        ws.Row(satir).Height = Math.Max(15, 10.5 * satirSayisi + 4);

        // sıra numarasını ortalıyoruz
        var sira = ws.Cell($"B{satir}").Style.Alignment;
        sira.Horizontal = XLAlignmentHorizontalValues.Center;
        sira.Vertical = XLAlignmentVerticalValues.Center;
    }

    // hücreye değeri yazıp şablondaki tutarsız hizalamayı düzeltiyor
    private static void Yaz(IXLWorksheet ws, int satir, string sutun, XLCellValue deger,
                            bool ortala = true, string? bicim = null, double? boyut = null)
    {
        var hucre = ws.Cell($"{sutun}{satir}");
        if (bicim != null)
            hucre.Style.NumberFormat.Format = bicim;
        hucre.Value = deger;

        hucre.Style.Alignment.Horizontal = ortala
            ? XLAlignmentHorizontalValues.Center
            : XLAlignmentHorizontalValues.Left;
        hucre.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        hucre.Style.Alignment.WrapText = true;

        if (boyut.HasValue)
            hucre.Style.Font.FontSize = boyut.Value;
    }

    // soyadı son kelime, kalan kısım ad ("Ayşe Nur Kaya" gibi)
    private static (string Ad, string Soyad) AdSoyadAyir(string adSoyad)
    {
        var parcalar = adSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parcalar.Length == 0) return ("", "");
        if (parcalar.Length == 1) return (parcalar[0], "");
        return (string.Join(' ', parcalar[..^1]), parcalar[^1]);
    }
}

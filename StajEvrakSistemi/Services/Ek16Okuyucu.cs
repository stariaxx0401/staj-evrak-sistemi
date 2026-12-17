using System.Globalization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services;

// Word biçimindeki Ek-16'nın tablolarından bilgileri okuyor
public static class Ek16Okuyucu
{
    private static readonly CultureInfo Tr = new("tr-TR");

    public static EvrakYukleViewModel Oku(Stream dosya)
    {
        using var word = WordprocessingDocument.Open(dosya, false);
        var tablolar = word.MainDocumentPart!.Document.Body!.Descendants<Table>().ToList();
        if (tablolar.Count < 3)
            throw new InvalidDataException("Belge Ek-16 biçiminde değil.");

        var ogr = Alanlar(tablolar[0]);
        var yer = Alanlar(tablolar[1]);
        var isv = Alanlar(tablolar[2]);

        var kimlik = Al(ogr, "TCKİMLİK").Split('/');
        var iletisim = Al(ogr, "EPOSTA").Split('/');
        var saglik = Al(ogr, "SAĞLIK").Replace(" ", "");
        var isaret = saglik.IndexOf('☒');

        return new EvrakYukleViewModel
        {
            TcKimlikNo = kimlik[0].Trim(),
            Uyruk = kimlik.Length > 1 ? kimlik[1].Trim() : "",
            AdSoyad = Al(ogr, "ADISOYADI"),
            DogumTarihi = Tarih(Al(ogr, "DOĞUMTARİHİ")),
            OgrenciNo = Al(ogr, "ÖĞRENCİNUMARASI"),
            Adres = Al(ogr, "İKAMETG"),
            Bolum = Al(ogr, "BÖLÜMÜ"),
            OncekiStajGunSayisi = Sayi(Al(ogr, "DAHAÖNCE")),
            OgretimYili = Al(ogr, "ÖĞRETİMYILI"),
            Eposta = iletisim[0].Trim(),
            Telefon = iletisim.Length > 1 ? iletisim[1].Trim() : "",
            // "1-☒" yazımında işaretin iki karakter öncesi seçenek numarası
            SaglikYardimiStatusu = isaret >= 2 ? saglik[isaret - 2].ToString() : "",

            IsyeriAdi = Al(yer, "ADI"),
            HizmetAlani = Al(yer, "HİZMETALANI"),
            IsyeriTelefon = Al(yer, "TELEFON"),
            IsyeriFaks = Al(yer, "FAX"),
            IsyeriEposta = Al(yer, "EPOSTA"),
            IsyeriWeb = Al(yer, "WEB"),
            IsyeriAdres = Al(yer, "ADRESBİLGİSİ"),
            MuhendisSayisi = Sayi(Al(yer, "MÜHENDİS")),
            CalisanSayisi = Sayi(Al(yer, "ÇALIŞAN")),
            StajBaslangic = Tarih(Al(yer, "STAJBAŞLAMA")),
            StajBitis = Tarih(Al(yer, "STAJBİTİŞ")),
            BelgedekiGunSayisi = Sayi(Al(yer, "STAJGÜN")),
            Yurtdisi = Evet(Al(yer, "YURTDIŞI")),
            UcretAliyor = Evet(Al(yer, "ÜCRET")),

            IsverenAdSoyad = Al(isv, "ADISOYADI"),
            IsverenGorev = Al(isv, "GÖREV"),
            IsverenEposta = Al(isv, "EPOSTA"),
            IsverenTelefon = Al(isv, "TELEFON")
        };
    }

    // her satırda hücreler (başlık, değer) çiftleri halinde
    private static Dictionary<string, string> Alanlar(Table tablo)
    {
        var sonuc = new Dictionary<string, string>();
        foreach (var satir in tablo.Descendants<TableRow>())
        {
            var h = satir.Descendants<TableCell>()
                .Select(c => string.Join(" ", c.Descendants<Paragraph>().Select(p => p.InnerText)).Trim())
                .ToList();

            for (int i = 0; i + 1 < h.Count; i += 2)
            {
                // başlıkta sadece harfleri bırakıyoruz, boşluk ve noktalama fark etmesin
                var baslik = new string(h[i].ToUpper(Tr).Where(char.IsLetter).ToArray());
                sonuc[baslik] = h[i + 1];
            }
        }
        return sonuc;
    }

    private static string Al(Dictionary<string, string> d, string baslangic)
        => d.FirstOrDefault(x => x.Key.StartsWith(baslangic)).Value ?? "";

    private static int? Sayi(string s) => int.TryParse(s, out var n) ? n : null;

    private static bool Evet(string s)
    {
        var t = s.Trim().ToUpper(Tr).Trim(' ', '.', '(', ')');
        return t == "E" || t == "EVET";
    }

    private static DateTime? Tarih(string s)
        => DateTime.TryParseExact(s.Trim(), new[] { "d.M.yyyy", "d/M/yyyy", "yyyy-M-d" },
            CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : null;
}
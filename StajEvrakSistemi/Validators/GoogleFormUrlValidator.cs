namespace StajEvrakSistemi.Validators;

// Google Form adresinin biçimini kontrol ediyor (doküman 4.6)
public class GoogleFormUrlValidator : BaseValidator
{
    public override ValidationResult Validate(ValidationContext context)
    {
        var adres = context.GoogleFormUrl.Trim();

        if (adres == "")
            return ValidationResult.Fail("Google Form adresi boş olamaz.");

        // https ile başlayan geçerli bir adres mi
        if (!Uri.TryCreate(adres, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            return ValidationResult.Fail("Adres geçerli bir https bağlantısı olmalıdır.");

        // docs.google.com/forms/... ya da forms.gle/... olmalı
        var sunucu = uri.Host.ToLower();
        bool uzunAdres = sunucu == "docs.google.com" && uri.AbsolutePath.StartsWith("/forms/");
        bool kisaAdres = sunucu == "forms.gle";

        if (!uzunAdres && !kisaAdres)
            return ValidationResult.Fail("Adres bir Google Form bağlantısı olmalıdır (docs.google.com/forms/... ya da forms.gle/...).");

        return ValidationResult.Ok();
    }
}

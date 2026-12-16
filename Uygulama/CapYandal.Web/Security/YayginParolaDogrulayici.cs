using System.Globalization;
using System.Text;
using CapYandal.Web.Data.Entities;
using Microsoft.AspNetCore.Identity;

namespace CapYandal.Web.Security;

// Mevcut 8–20 uzunluk ve karmaşıklık kurallarını koruyarak yaygın veya kullanıcı bilgisi içeren parolaları reddeder.
public sealed class YayginSifreDogrulayici : IPasswordValidator<UygulamaKullanicisi>
{
    private static readonly string[] YayginKokler =
    [
        "password", "qwerty", "admin", "welcome", "letmein",
        "selcuk", "konya", "bilgisayar", "teknoloji", "muhendislik",
        "ogrenci", "koordinator", "baskan", "yandal", "ciftanadal",
        "deneme", "test", "parola", "sifre", "turkiye",
        "istanbul", "ankara", "abcdef"
    ];

    private static readonly string[] KlavyeDizileri =
    [
        "0123456789", "9876543210",
        "abcdefghijklmnopqrstuvwxyz", "zyxwvutsrqponmlkjihgfedcba",
        "qwertyuiop", "poiuytrewq", "asdfghjkl", "lkjhgfdsa", "zxcvbnm", "mnbvcxz"
    ];

    public Task<IdentityResult> ValidateAsync(UserManager<UygulamaKullanicisi> manager,
        UygulamaKullanicisi user, string? password)
    {
        if (string.IsNullOrEmpty(password)) return Task.FromResult(IdentityResult.Success);
        if (YayginVeyaTahminEdilebilirMi(user, password))
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError
            {
                Code = "CommonPassword",
                Description = "Bu şifre çok yaygın veya kolay tahmin edilebilir. Daha güçlü bir şifre seçin."
            }));
        }
        return Task.FromResult(IdentityResult.Success);
    }

    private static bool YayginVeyaTahminEdilebilirMi(UygulamaKullanicisi user, string password)
    {
        var lower = TurkceKucukAscii(password);
        var leet = LeetCoz(lower);
        var harfCekirdegi = SadeceHarf(leet);
        var alfabeRakam = SadeceHarfRakam(leet);

        foreach (var kok in YayginKokler)
        {
            if (harfCekirdegi.Contains(kok, StringComparison.Ordinal) ||
                alfabeRakam.Contains(kok, StringComparison.Ordinal) ||
                lower.Contains(kok, StringComparison.Ordinal))
                return true;
        }

        if (KullaniciBilgisiIceriyorMu(user, lower, alfabeRakam))
            return true;

        if (ArdardaTekrarVarMi(lower, 4) || DiziParcasiniIceriyorMu(lower, 5))
            return true;

        return false;
    }

    private static bool KullaniciBilgisiIceriyorMu(UygulamaKullanicisi user, string lower, string alfabeRakam)
    {
        var parcalar = new List<string?> { user.UserName, user.OgrenciNo, user.Ad, user.Soyad };
        if (!string.IsNullOrWhiteSpace(user.Email) && user.Email.IndexOf('@') is int at && at > 0)
            parcalar.Add(user.Email[..at]);
        foreach (var p in parcalar)
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            var norm = SadeceHarfRakam(TurkceKucukAscii(p.Trim()));
            if (norm.Length >= 3 && (lower.Contains(norm, StringComparison.Ordinal) ||
                alfabeRakam.Contains(norm, StringComparison.Ordinal)))
                return true;
        }
        return false;
    }

    private static bool ArdardaTekrarVarMi(string s, int esik)
    {
        var sayac = 1;
        for (var i = 1; i < s.Length; i++)
        {
            if (s[i] == s[i - 1])
            {
                if (++sayac >= esik) return true;
            }
            else sayac = 1;
        }
        return false;
    }

    private static bool DiziParcasiniIceriyorMu(string s, int uzunluk)
    {
        foreach (var dizi in KlavyeDizileri)
        {
            for (var i = 0; i <= dizi.Length - uzunluk; i++)
            {
                if (s.Contains(dizi.Substring(i, uzunluk), StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static string TurkceKucukAscii(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            sb.Append(ch switch
            {
                'İ' or 'ı' => 'i',
                'Ş' or 'ş' => 's',
                'Ğ' or 'ğ' => 'g',
                'Ü' or 'ü' => 'u',
                'Ö' or 'ö' => 'o',
                'Ç' or 'ç' => 'c',
                _ => char.ToLowerInvariant(ch)
            });
        }
        return sb.ToString();
    }

    private static string LeetCoz(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            sb.Append(ch switch
            {
                '@' => 'a',
                '0' => 'o',
                '1' or '!' => 'i',
                '3' => 'e',
                '$' => 's',
                _ => ch
            });
        }
        return sb.ToString();
    }

    private static string SadeceHarf(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
            if (ch is >= 'a' and <= 'z') sb.Append(ch);
        return sb.ToString();
    }

    private static string SadeceHarfRakam(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
            if (ch is (>= 'a' and <= 'z') or (>= '0' and <= '9')) sb.Append(ch);
        return sb.ToString();
    }
}

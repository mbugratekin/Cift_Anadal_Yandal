using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CapYandal.Deneme;

// Yalnız yerel başlangıç bilgilerini birleştirir; hesap/parola değiştirmez.
internal static class GirisBilgileri
{
    internal static async Task YazAsync(string root)
    {
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in new[] { "BASLANGIC.html", "KULLANICI_TESTI_GIRISLERI.html" })
        {
            var path = Path.Combine(root, file);
            if (!File.Exists(path)) continue;
            foreach (Match row in Regex.Matches(await File.ReadAllTextAsync(path), @"<tr>\s*<td>([^<]+)</td>\s*<td>([^<]+)</td>\s*</tr>"))
            {
                var user = WebUtility.HtmlDecode(row.Groups[1].Value);
                if (user is "koordinator" or "bolum.baskani" || Regex.IsMatch(user, @"\A[0-9]{9}\z"))
                    entries[user] = WebUtility.HtmlDecode(row.Groups[2].Value);
            }
        }
        var scenarioPath = Path.Combine(root, "KULLANICI_TESTI_SENARYOLARI.md");
        if (File.Exists(scenarioPath))
            foreach (Match row in Regex.Matches(await File.ReadAllTextAsync(scenarioPath), @"(?m)^\| ([0-9]{9}) \|"))
                entries.TryAdd(row.Groups[1].Value, "Kayıtlı başlangıç parolası bulunmuyor.");
        var html = new StringBuilder("<!doctype html><html lang=tr><meta charset=utf-8><title>ÇAP / Yan Dal Otomasyonu — Giriş Bilgileri</title><body style='font:16px system-ui;max-width:960px;margin:40px auto;color:#153165'><h1>ÇAP / Yan Dal Otomasyonu</h1><h2>Giriş Bilgileri</h2><p><a href='https://localhost:7298/Hesap/Giris'>Otomasyonu aç</a> · <a href='EPOSTALAR.html'>E-postalar</a></p><p>Başlangıç giriş bilgileridir; parolanızı değiştirdiyseniz yeni parolanızı kullanın. Bu dosyayı yalnız yetkili kişilerle paylaşın.</p><table border=1 cellpadding=10><tr><th>Rol</th><th>Kullanıcı adı / Öğrenci numarası</th><th>Parola</th></tr>");
        foreach (var (user, password) in entries.OrderBy(e => e.Key == "koordinator" ? 0 : e.Key == "bolum.baskani" ? 1 : 2).ThenBy(e => e.Key, StringComparer.Ordinal))
        {
            var role = user == "koordinator" ? "Koordinatör" : user == "bolum.baskani" ? "Bölüm Başkanı" : "Öğrenci";
            html.Append($"<tr><td>{role}</td><td>{WebUtility.HtmlEncode(user)}</td><td>{WebUtility.HtmlEncode(password)}</td></tr>");
        }
        html.Append("</table></body></html>");
        await File.WriteAllTextAsync(Path.Combine(root, "GIRIS_BILGILERI.html"), html.ToString());
    }
}

using System.Globalization;
using System.Text;
using CapYandal.Web.Services.Belgeler;

namespace CapYandal.Tests;

internal static class BelgeDenetimTestVerisi
{
    internal static BelgeIcerikDenetimi Denetim(Action? ekTarama = null) => new(new BellekTarayici(ekTarama));

    // SQL testinde içerik denetiminin transaction dışında kaldığını gözler; antivirüs kabulü değildir.
    private sealed class BellekTarayici(Action? ekTarama = null) : IBelgeZararliIcerikTaramasi
    {
        public Task TaraAsync(string yol, CancellationToken iptal) { iptal.ThrowIfCancellationRequested(); ekTarama?.Invoke(); return Task.CompletedTask; }
    }

    // Xref konumları gerçek bayt uzunluklarından hesaplanır; kullanıcı belgesi veya kişisel veri yoktur.
    internal static byte[] Pdf(string etiket)
    {
        var metin = "%PDF-1.7\n% " + Convert.ToHexString(Encoding.UTF8.GetBytes(etiket)) + "\n";
        string[] nesneler = ["<< /Type /Catalog /Pages 2 0 R >>", "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] /Resources << >> /Contents 4 0 R >>",
            "<< /Length 1 >>\nstream\n\nendstream"];
        var konumlar = new List<int>();
        for (var i = 0; i < nesneler.Length; i++)
        {
            konumlar.Add(Encoding.ASCII.GetByteCount(metin));
            metin += $"{i + 1} 0 obj\n{nesneler[i]}\nendobj\n";
        }
        var xref = Encoding.ASCII.GetByteCount(metin);
        metin += "xref\n0 5\n0000000000 65535 f \n";
        foreach (var konum in konumlar) metin += konum.ToString("D10", CultureInfo.InvariantCulture) + " 00000 n \n";
        metin += $"trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF";
        return Encoding.ASCII.GetBytes(metin);
    }
}



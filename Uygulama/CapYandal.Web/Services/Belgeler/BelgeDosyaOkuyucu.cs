using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;

namespace CapYandal.Web.Services.Belgeler;

public sealed record BelgeDosyaSonucu(byte[]? Icerik, string? GuvenliMime, string? Hata)
{
    public bool Basarili => Hata is null && Icerik is not null;
}

// Koordinatör yetkisi/CSRF/controller/DB yerine geçmez. Tek IFormFile iki tipi kabul eder.
public static partial class BelgeDosyaOkuyucu
{
    public static async Task<BelgeDosyaSonucu> OkuAsync(IFormFile? dosya,
        CancellationToken iptal = default)
    {
        if (dosya is null || !BelgeSurumKurali.DosyaGirdisiGecerli(dosya.FileName, dosya.Length))
            return new(null, null, "PDF veya Word (.docx) seçin; dosya boş olmamalı ve 10 MB’ı aşmamalı.");
        if (dosya.FileName.Length > 250 || dosya.FileName.Any(char.IsControl) ||
            dosya.FileName.IndexOfAny(['/', '\\', ':']) >= 0)
            return new(null, null, "Dosya adı geçersiz.");
        using var hedef = new MemoryStream();
        await using var kaynak = dosya.OpenReadStream();
        byte[] tampon = new byte[8192];
        int adet;
        while ((adet = await kaynak.ReadAsync(tampon.AsMemory(), iptal)) != 0)
        {
            if (hedef.Length + adet > BelgeSurumKurali.DosyaSiniri)
                return new(null, null, "Dosyanın gerçek boyutu 10 MB sınırını aşıyor.");
            await hedef.WriteAsync(tampon.AsMemory(0, adet), iptal);
        }
        if (hedef.Length != dosya.Length)
            return new(null, null, "Dosya boyutu doğrulanamadı.");
        hedef.Position = 0;
        if (Path.GetExtension(dosya.FileName).Equals(".docx", StringComparison.OrdinalIgnoreCase))
        {
            if (!DocxPaketKurali.Gecerli(hedef, iptal))
                return new(null, null, "Geçerli, makrosuz bir Word (.docx) belgesi seçin.");
            return new(hedef.ToArray(), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", null);
        }
        var baytlar = hedef.ToArray();
        if (!PdfOnDogrulama(baytlar)) return new(null, null, "PDF biçimi doğrulanamadı.");
        return new(baytlar, "application/pdf", null);
    }

    // Başlık, son işaret, çapraz başvuru tablosu/akışı, kök katalog ve nesne bütünlüğü denetimi.
    private const int PdfDesenZamanAsimiMs = 1000;
    private static bool PdfOnDogrulama(byte[] veri)
    {
        try { return PdfYapisiGecerli(veri); }
        catch (RegexMatchTimeoutException) { return false; }
    }

    private static bool PdfYapisiGecerli(byte[] veri)
    {
        var bas = Encoding.ASCII.GetString(veri, 0, Math.Min(veri.Length, 1024));
        int imza = bas.IndexOf("%PDF-", StringComparison.Ordinal);
        if (imza < 0 || imza + 8 > bas.Length) return false;
        var surum = bas.Substring(imza + 5, 3);
        if (surum is not ("1.0" or "1.1" or "1.2" or "1.3" or "1.4" or "1.5" or "1.6" or "1.7" or "2.0"))
            return false;
        if (imza + 8 >= bas.Length || bas[imza + 8] is not ('\r' or '\n')) return false;

        var sonBaslangic = Math.Max(0, veri.Length - 1024);
        var son = Encoding.ASCII.GetString(veri, sonBaslangic, Math.Min(veri.Length, 1024)).TrimEnd(' ', '\t', '\r', '\n');
        if (!son.EndsWith("%%EOF", StringComparison.Ordinal)) return false;

        var eofKonumu = son.LastIndexOf("%%EOF", StringComparison.Ordinal);
        var sonOncesi = son[..eofKonumu];
        var startxrefMatch = StartXrefDeseni().Match(sonOncesi);
        if (!startxrefMatch.Success || !int.TryParse(startxrefMatch.Groups[1].Value, out var xrefOffset))
            return false;
        if (xrefOffset <= 0 || xrefOffset >= veri.Length) return false;
        var startxrefKonumu = sonBaslangic + startxrefMatch.Index;
        if (xrefOffset >= startxrefKonumu) return false;

        var metin = Encoding.Latin1.GetString(veri);
        var konum = xrefOffset;
        while (konum < startxrefKonumu && char.IsWhiteSpace(metin[konum])) konum++;
        if (konum >= startxrefKonumu) return false;

        string sozluk;
        var kesit = metin[konum..startxrefKonumu];
        if (kesit.StartsWith("xref", StringComparison.Ordinal) &&
            kesit.Length > 4 && char.IsWhiteSpace(kesit[4]))
        {
            var trailerMatch = TrailerDeseni().Match(kesit);
            if (!trailerMatch.Success) return false;
            sozluk = kesit[(trailerMatch.Index + trailerMatch.Length)..];
        }
        else
        {
            var xrefObjMatch = XrefAkisBaslangicDeseni().Match(kesit);
            if (!xrefObjMatch.Success) return false;
            var akisSonu = kesit.IndexOf("stream", StringComparison.Ordinal);
            var nesneSonu = kesit.IndexOf("endobj", StringComparison.Ordinal);
            var sinir = akisSonu >= 0 && (nesneSonu < 0 || akisSonu < nesneSonu) ? akisSonu : nesneSonu;
            sozluk = sinir > 0 ? kesit[..sinir] : kesit;
            if (!XrefTurDeseni().IsMatch(sozluk)) return false;
        }

        if (EncryptDeseni().IsMatch(sozluk) || !SizeDeseni().IsMatch(sozluk)) return false;
        var rootMatch = RootDeseni().Match(sozluk);
        if (!rootMatch.Success) return false;
        if (!NesneBaslangicDeseni().IsMatch(metin) || !NesneBitisDeseni().IsMatch(metin)) return false;

        if (!ObjStmDeseni().IsMatch(metin))
        {
            var rootObj = rootMatch.Groups[1].Value;
            var rootGen = rootMatch.Groups[2].Value;
            var rootPattern = $@"(?:^|[\r\n\s]){Regex.Escape(rootObj)}\s+{Regex.Escape(rootGen)}\s+obj\b";
            if (!Regex.IsMatch(metin, rootPattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(PdfDesenZamanAsimiMs))) return false;
            if (!PagesDeseni().IsMatch(metin)) return false;
        }

        return true;
    }

    [GeneratedRegex(@"startxref\s+(\d+)\s*\z", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex StartXrefDeseni();

    [GeneratedRegex(@"\btrailer\b", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex TrailerDeseni();

    [GeneratedRegex(@"^\d+\s+\d+\s+obj\b", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex XrefAkisBaslangicDeseni();

    [GeneratedRegex(@"/Type\s*/XRef(?![A-Za-z0-9])", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex XrefTurDeseni();

    [GeneratedRegex(@"/Encrypt(?![A-Za-z0-9])", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex EncryptDeseni();

    [GeneratedRegex(@"/Size\s+\d+", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex SizeDeseni();

    [GeneratedRegex(@"/Root\s+(\d+)\s+(\d+)\s+R\b", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex RootDeseni();

    [GeneratedRegex(@"\b\d+\s+\d+\s+obj\b", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex NesneBaslangicDeseni();

    [GeneratedRegex(@"\bendobj\b", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex NesneBitisDeseni();

    [GeneratedRegex(@"/ObjStm(?![A-Za-z0-9])", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex ObjStmDeseni();

    [GeneratedRegex(@"/Pages(?![A-Za-z0-9])", RegexOptions.CultureInvariant, PdfDesenZamanAsimiMs)]
    private static partial Regex PagesDeseni();
}


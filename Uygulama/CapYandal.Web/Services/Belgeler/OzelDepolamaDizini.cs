namespace CapYandal.Web.Services.Belgeler;

internal static class OzelDepolamaDizini
{
    public static string Hazirla(string ozelDizin, string webKoku)
    {
        if (!Path.IsPathFullyQualified(ozelDizin) || !Path.IsPathFullyQualified(webKoku))
            throw new ArgumentException("Depolama dizinleri mutlak yol olmalıdır.");

        var kok = Path.TrimEndingDirectorySeparator(Path.GetFullPath(ozelDizin));
        var web = Path.TrimEndingDirectorySeparator(Path.GetFullPath(webKoku));
        var karsilastirma = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        bool Kapsar(string ana, string alt) => string.Equals(ana, alt, karsilastirma) ||
            alt.StartsWith(Path.EndsInDirectorySeparator(ana) ? ana : ana + Path.DirectorySeparatorChar, karsilastirma);

        if (Kapsar(kok, web) || Kapsar(web, kok))
            throw new ArgumentException("Özel depo web kökünden ayrı olmalıdır.");

        BaglantiOlmadiginiDogrula(kok);
        Directory.CreateDirectory(kok);
        BaglantiOlmadiginiDogrula(kok);
        return kok;
    }

    public static void BaglantiOlmadiginiDogrula(string yol)
    {
        for (var dizin = new DirectoryInfo(yol); dizin is not null; dizin = dizin.Parent)
            if (dizin.LinkTarget is not null || dizin.Exists && (dizin.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Bağlantılı özel depo dizini kabul edilmez.");
    }
}

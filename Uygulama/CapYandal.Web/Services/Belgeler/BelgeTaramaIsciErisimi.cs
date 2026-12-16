using System.Security.Cryptography;

namespace CapYandal.Web.Services.Belgeler;

public sealed class BelgeTaramaIsciErisimi
{
    private readonly byte[]? anahtarOzeti;
    public bool Etkin => anahtarOzeti is not null;

    public BelgeTaramaIsciErisimi(string? ozet)
    {
        if (ozet is null) return;
        if (ozet.Length != 64) throw new InvalidOperationException("Tarama işçisi anahtar özeti geçersiz.");
        anahtarOzeti = Convert.FromHexString(ozet);
    }

    public bool Izinli(HttpRequest istek)
    {
        if (anahtarOzeti is null || !istek.IsHttps || istek.Headers.ContainsKey("Cookie") ||
            !istek.Headers.TryGetValue("X-Tarama-Anahtari", out var deger) || deger.Count != 1 ||
            deger[0] is not { Length: 64 } metin)
            return false;

        Span<byte> girdi = stackalloc byte[32];
        if (Convert.FromHexString(metin, girdi, out _, out _) != System.Buffers.OperationStatus.Done)
            return false;
        return CryptographicOperations.FixedTimeEquals(SHA256.HashData(girdi), anahtarOzeti);
    }
}

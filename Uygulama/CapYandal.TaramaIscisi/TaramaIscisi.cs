using System.Net.Http.Json;
using System.Security.Cryptography;
using CapYandal.Web.Services.Belgeler;

namespace CapYandal.Tarama;

public sealed class TaramaIscisi(HttpClient http, IBelgeZararliIcerikTaramasi tarayici, TextWriter gunluk) : IDisposable
{
    private readonly string geciciDizin = Directory.CreateTempSubdirectory("CapYandalTarama-").FullName;

    private string? sonAnahtar;

    public async Task KuyruguIsleAsync(CancellationToken ct)
    {
        var adres = sonAnahtar is null
            ? "api/ic-tarama/bekleyen"
            : $"api/ic-tarama/bekleyen?sonrasi={Uri.EscapeDataString(sonAnahtar)}";
        var isler = await http.GetFromJsonAsync<TaramaIsi[]>(adres, ct) ?? [];
        // Kuyruğun sonuna ulaştıktan sonra önceki geçici hataları yeniden dene.
        sonAnahtar = isler.Length >= 10 ? isler[9].Anahtar : null;
        foreach (var islem in isler.Take(10))
        {
            try { await TaraAsync(islem, ct); }
            catch (Exception hata) when (!ct.IsCancellationRequested &&
                hata is HttpRequestException or IOException or InvalidDataException or TaskCanceledException)
            {
                await gunluk.WriteLineAsync("Bir belge için tarama sonucu kaydedilemedi. Belge kapalı kalır ve yeniden denenir.");
            }
        }
    }

    private async Task TaraAsync(TaramaIsi islem, CancellationToken ct)
    {
        if (islem.Anahtar is not { Length: >= 37 and <= 40 } || islem.Anahtar[0] != 'q' ||
            !islem.Anahtar.AsSpan(1, 32).ToString().All(Uri.IsHexDigit) ||
            islem.Anahtar[33..] is not (".pdf" or ".docx") ||
            islem.Sha256 is not { Length: 64 } || !islem.Sha256.All(Uri.IsHexDigit) ||
            islem.Boyut is < 1 or > BelgeSurumKurali.DosyaSiniri) return;

        var baytlar = await http.GetByteArrayAsync($"api/ic-tarama/dosya/{islem.Anahtar}", ct);
        if (baytlar.LongLength != islem.Boyut ||
            !CryptographicOperations.FixedTimeEquals(Convert.FromHexString(islem.Sha256), SHA256.HashData(baytlar)))
            throw new InvalidDataException("Karantina dosyası doğrulanamadı.");

        var dosya = Path.Combine(geciciDizin, Guid.NewGuid().ToString("N"));
        var temizMi = true;
        try
        {
            await File.WriteAllBytesAsync(dosya, baytlar, ct);
            try { await tarayici.TaraAsync(dosya, ct); }
            catch (InvalidDataException) { temizMi = false; }
        }
        finally { File.Delete(dosya); }

        using var yanit = await http.PostAsJsonAsync("api/ic-tarama/sonuc", new
        {
            islem.Anahtar, islem.Sha256, TemizMi = temizMi
        }, ct);
        yanit.EnsureSuccessStatusCode();
    }

    public void Dispose()
    {
        try
        {
            foreach (var dosya in Directory.EnumerateFiles(geciciDizin))
                File.Delete(dosya);
            Directory.Delete(geciciDizin, recursive: false);
        }
        catch (DirectoryNotFoundException) { }
        catch (Exception hata) when (hata is IOException or UnauthorizedAccessException)
        {
            gunluk.WriteLine("Tarama işçisinin geçici dizini temizlenemedi.");
        }
    }

    private sealed record TaramaIsi(string Anahtar, string Sha256, long Boyut);
}

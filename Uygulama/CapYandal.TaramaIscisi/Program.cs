using CapYandal.Tarama;
using CapYandal.Web.Services.Belgeler;
using Microsoft.Extensions.Logging.Abstractions;

namespace CapYandal.Tarama;

internal static class TaramaIscisiUygulamasi
{
    private static async Task<int> Main()
    {
        var site = Environment.GetEnvironmentVariable("CAPYANDAL_TARAMA_SITE");
        var anahtar = Environment.GetEnvironmentVariable("CAPYANDAL_TARAMA_ANAHTARI");
        var port = Environment.GetEnvironmentVariable("CAPYANDAL_TARAMA_PORTU");
        if (!Uri.TryCreate(site, UriKind.Absolute, out var adres) || adres.Scheme != Uri.UriSchemeHttps ||
            adres.AbsolutePath != "/" || adres.Query.Length != 0 || adres.Fragment.Length != 0 || adres.UserInfo.Length != 0 ||
            anahtar is not { Length: 64 } || !anahtar.All(Uri.IsHexDigit) ||
            !int.TryParse(port, out var portNo) || portNo is < 1 or > 65535)
        {
            Console.Error.WriteLine("Tarama işçisinin HTTPS adresi, makine anahtarı ve yerel ClamAV portu yapılandırılmalı.");
            return 2;
        }

        using var kapanis = new CancellationTokenSource();
        Console.CancelKeyPress += (_, olay) => { olay.Cancel = true; kapanis.Cancel(); };
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
        {
            BaseAddress = adres,
            Timeout = TimeSpan.FromSeconds(25),
            MaxResponseContentBufferSize = BelgeSurumKurali.DosyaSiniri
        };
        http.DefaultRequestHeaders.Add("X-Tarama-Anahtari", anahtar);
        var tarayici = new YerelClamAvTaramasi(portNo, NullLogger<YerelClamAvTaramasi>.Instance);
        using var aralik = new PeriodicTimer(TimeSpan.FromSeconds(5));
        using var isci = new TaramaIscisi(http, tarayici, Console.Error);
        try
        {
            do
            {
                var ct = kapanis.Token;
                try { await isci.KuyruguIsleAsync(ct); }
                catch (Exception hata) when (!ct.IsCancellationRequested && hata is HttpRequestException or TaskCanceledException)
                {
                    Console.Error.WriteLine("Tarama kuyruğu okunamadı. Bağlantı ve işçi yapılandırmasını kontrol edin.");
                }
            } while (await aralik.WaitForNextTickAsync(kapanis.Token));
        }
        catch (OperationCanceledException) when (kapanis.IsCancellationRequested) { }
        return 0;
    }
}

using Microsoft.Extensions.Options;

namespace CapYandal.Web.Services.Eposta;

public enum DemoEpostaTuru { IlkSifre, SifreSifirlama, KisiselAdresDogrulama, SifreYenilendi, PersonelDaveti }

public sealed record DemoEpostaBaglantisi(string? OgrenciNo, DemoEpostaTuru Tur, string? Adres);

// Yalnız sunum için. Parola bağlantıları veritabanına, diske ve işlem geçmişine yazılmaz.
public sealed class DemoEpostaKutusu(IOptions<EpostaGonderimOptions> ayarlar, TimeProvider saat) : IEpostaGonderici
{
    private const int KutuSiniri = 12;
    private static readonly TimeSpan SaklamaSuresi = TimeSpan.FromHours(24);
    private readonly object kilit = new();
    private readonly Dictionary<string, List<Ileti>> kutular = new(StringComparer.Ordinal);

    private readonly List<Ileti> personelKutusu = [];

    internal sealed record Ileti(Guid Id, DateTimeOffset Tarih, DemoEpostaTuru Tur, Uri? Baglanti, string Alici);

    public Task<EpostaGonderimSonucu> GonderAsync(EpostaIletisi ileti, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ileti.Demo is not { } demo)
            return Task.FromResult(EpostaGonderimSonucu.DevreDisi);
        var personel = demo.Tur == DemoEpostaTuru.PersonelDaveti;
        var numara = demo.OgrenciNo;
        if (personel ? !ayarlar.Value.DemoSunumEtkin || !ayarlar.Value.DemoPersonelDaveti || numara is not null
                     : !ayarlar.Value.DemoIzinli(numara))
            return Task.FromResult(EpostaGonderimSonucu.DevreDisi);

        Uri? adres = null;
        if (demo.Tur != DemoEpostaTuru.SifreYenilendi &&
            (!Uri.TryCreate(demo.Adres, UriKind.Absolute, out adres) || adres.Scheme != Uri.UriSchemeHttps))
            return Task.FromResult(EpostaGonderimSonucu.DevreDisi);

        lock (kilit)
        {
            var simdi = saat.GetUtcNow();
            foreach (var (kayitNo, kayitlar) in kutular.ToArray())
            {
                kayitlar.RemoveAll(i => simdi - i.Tarih >= SaklamaSuresi);
                if (kayitlar.Count == 0) kutular.Remove(kayitNo);
            }

            var kutu = personelKutusu;
            if (personel)
                kutu.RemoveAll(i => simdi - i.Tarih >= SaklamaSuresi);
            else if (!kutular.TryGetValue(numara!, out kutu!))
                kutular.Add(numara!, kutu = []);
            kutu.Insert(0, new(Guid.NewGuid(), simdi, demo.Tur, adres, ileti.Alici));
            if (kutu.Count > KutuSiniri) kutu.RemoveAt(KutuSiniri);
        }
        return Task.FromResult(EpostaGonderimSonucu.DemoKutusunaTeslimEdildi);
    }

    internal IReadOnlyList<Ileti> PersonelIletileri()
    {
        if (!ayarlar.Value.DemoSunumEtkin || !ayarlar.Value.DemoPersonelDaveti) return [];
        lock (kilit)
        {
            personelKutusu.RemoveAll(i => saat.GetUtcNow() - i.Tarih >= SaklamaSuresi);
            return personelKutusu.ToArray();
        }
    }

    internal IReadOnlyList<string> Numaralar()
    {
        lock (kilit)
        {
            return kutular.Keys.ToArray();
        }
    }

    internal IReadOnlyList<Ileti> Oku(string numara)
    {
        if (!ayarlar.Value.DemoIzinli(numara)) return [];
        lock (kilit)
        {
            if (!kutular.TryGetValue(numara, out var kutu)) return [];
            var simdi = saat.GetUtcNow();
            kutu.RemoveAll(i => simdi - i.Tarih >= SaklamaSuresi);
            return kutu.ToArray();
        }
    }
}

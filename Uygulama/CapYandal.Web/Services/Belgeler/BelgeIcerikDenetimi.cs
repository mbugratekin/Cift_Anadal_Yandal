namespace CapYandal.Web.Services.Belgeler;

public interface IBelgeZararliIcerikTaramasi
{
    Task TaraAsync(string yol, CancellationToken iptal);
}

public sealed class BelgeIcerikDenetimi(IBelgeZararliIcerikTaramasi? tarayici = null, bool taramaZorunlu = false)
{
    public Task DogrulaAsync(string yol, CancellationToken iptal)
    {
        iptal.ThrowIfCancellationRequested();
        if (!Path.IsPathFullyQualified(yol) || !File.Exists(yol))
            throw new InvalidDataException("Denetlenecek dosya bulunamadı.");
        if (tarayici is not null) return tarayici.TaraAsync(yol, iptal);
        if (taramaZorunlu) throw new IOException("Belge güvenlik denetimi şu anda yapılamıyor.");
        return Task.CompletedTask;
    }
}

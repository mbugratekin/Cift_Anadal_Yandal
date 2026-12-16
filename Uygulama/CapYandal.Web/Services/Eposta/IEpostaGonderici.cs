namespace CapYandal.Web.Services.Eposta;

public interface IEpostaGonderici
{
    Task<EpostaGonderimSonucu> GonderAsync(EpostaIletisi ileti, CancellationToken cancellationToken = default);
}

public sealed record EpostaIletisi(string Alici, string Konu, string Govde, DemoEpostaBaglantisi? Demo = null);

public enum EpostaGonderimSonucu
{
    DevreDisi,
    SmtpSunucusuKabulEtti,
    DemoKutusunaTeslimEdildi
}

internal static class EpostaGonderimSonucuUzantilari
{
    public static bool TeslimEdildi(this EpostaGonderimSonucu sonuc) =>
        sonuc is EpostaGonderimSonucu.SmtpSunucusuKabulEtti or EpostaGonderimSonucu.DemoKutusunaTeslimEdildi;
}

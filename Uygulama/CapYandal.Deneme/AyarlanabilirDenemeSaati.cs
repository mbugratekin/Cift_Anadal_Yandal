namespace CapYandal.Deneme;

// Yalnız yerel teslim verisinde işlemleri ait oldukları akademik tarihle oluşturur.
internal sealed class AyarlanabilirDenemeSaati : TimeProvider
{
    private DateTimeOffset? simdi;
    public override DateTimeOffset GetUtcNow() => (simdi ?? DateTimeOffset.UtcNow).ToUniversalTime();
    internal void Ayarla(DateTimeOffset deger) => simdi = deger;
    internal void Sifirla() => simdi = null;
}

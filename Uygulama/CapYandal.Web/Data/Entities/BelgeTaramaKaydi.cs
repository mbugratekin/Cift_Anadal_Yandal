namespace CapYandal.Web.Data.Entities;

public enum BelgeTaramaDurumu { Bekliyor = 0, Temiz = 1, Reddedildi = 2 }

public sealed class BelgeTaramaKaydi
{
    public string Anahtar { get; init; } = "";
    public string IcerikTuru { get; init; } = "";
    public long Boyut { get; init; }
    public string Sha256 { get; init; } = "";
    public DateTimeOffset KayitAni { get; init; }
    public DateTimeOffset? TaramaAni { get; set; }
    public BelgeTaramaDurumu Durum { get; set; }
}

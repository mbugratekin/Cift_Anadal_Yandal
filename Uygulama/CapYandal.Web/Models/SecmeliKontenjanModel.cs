using System.ComponentModel.DataAnnotations;

namespace CapYandal.Web.Models;

public sealed record SecmeliKontenjanSatiri(string Kod, string Ad, int? Ortak, int? Cap, int? YanDal,
    int CapKayit, int YanDalKayit, string? Surum);
public sealed record SecmeliKontenjanPaneli(Guid DonemId, string Donem, IReadOnlyList<SecmeliKontenjanSatiri> Dersler);
public sealed class KontenjanKomutu
{
    public Guid DonemId { get; set; }
    [Required, StringLength(50)] public string Kod { get; set; } = "";
    [Required] public string Bicim { get; set; } = "";
    [Range(0, int.MaxValue)] public int? Ortak { get; set; }
    [Range(0, int.MaxValue)] public int? Cap { get; set; }
    [Range(0, int.MaxValue)] public int? YanDal { get; set; }
    public string? Surum { get; set; }
}

namespace CapYandal.Web.Data.Entities;

public sealed class ProgramProtokolu
{
    public Guid ProgramId { get; set; }
    public string ProtokolSurumu { get; set; } = "";
    public string? TanimJson { get; set; }
    public string Dayanak { get; set; } = "";
    public Guid AtayanKullaniciId { get; set; }
    public DateTimeOffset AtamaAni { get; set; }
}

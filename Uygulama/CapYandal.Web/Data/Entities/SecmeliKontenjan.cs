namespace CapYandal.Web.Data.Entities;

public class SecmeliKontenjan
{
    public Guid DonemId { get; set; }
    public string DersKodu { get; set; } = "";
    public int? Ortak { get; set; }
    public int? Cap { get; set; }
    public int? YanDal { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public int? Sinir(OgrenciProgramTuru tur) => Ortak ?? (tur == OgrenciProgramTuru.Cap ? Cap : YanDal);
}

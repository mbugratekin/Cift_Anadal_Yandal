namespace CapYandal.Web.Models;

public sealed record OgrenciDersOzeti(
    Guid ProgramId, string OgrenciNo, string AdSoyad, string Program, DersIlerlemeModeli Ilerleme);

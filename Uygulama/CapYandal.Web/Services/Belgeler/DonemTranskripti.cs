using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Services.Belgeler;

public sealed record EksikTranskriptSatiri(Guid ProgramId, string? OgrenciNo, string AdSoyad,
    OgrenciProgramTuru ProgramTuru, int AkademikYil, AkademikYariyil Yariyil, string Donem)
{
    public int TakvimYili => AkademikYil + (Yariyil == AkademikYariyil.Bahar ? 1 : 0);
}

public static class DonemTranskripti
{
    public static IQueryable<Belge> GecerliBelgeler(AppDbContext db) =>
        db.Belgeler.Where(b => b.Kapsam == BelgeKapsami.Kisisel &&
            b.KisiselTur == KisiselBelgeTuru.CapYanDalTranskripti && b.KisiselBelgeSerisiId != null &&
            b.IcerikDurumu == BelgeIcerikDurumu.Mevcut && b.DepolamaAnahtari != null && b.Sha256 != null &&
            (!b.DepolamaAnahtari.StartsWith(BelgeDeposu.KarantinaOneki) ||
                db.BelgeTaramaKayitlari.Any(t => t.Anahtar == b.DepolamaAnahtari && t.Sha256 == b.Sha256 &&
                    t.Durum == BelgeTaramaDurumu.Temiz)) &&
            (b.OnayDurumu == BelgeOnayDurumu.OnayBekliyor || b.OnayDurumu == BelgeOnayDurumu.Onaylandi) &&
            !db.Belgeler.Any(newer => newer.KisiselBelgeSerisiId == b.KisiselBelgeSerisiId &&
                newer.KisiselSurumNo > b.KisiselSurumNo));

    // Not kaydı aranmaz. Yalnız onaylı ve iptal edilmemiş ders kaydı olan gerçek işlem dönemleri incelenir.
    public static async Task<IReadOnlyList<EksikTranskriptSatiri>?> EksikleriOkuAsync(AppDbContext db, DateOnly bugun, CancellationToken ct)
    {
        var current = await db.Donemler.AsNoTracking().SingleOrDefaultAsync(x => x.IslemDonemiMi, ct);
        if (current is null) return null;
        var transkriptler = GecerliBelgeler(db);
        return await (from liste in db.DersSecimleri.AsNoTracking()
            join program in db.OgrenciProgramlari on liste.ProgramId equals program.Id
            join ogrenci in db.Users on program.OgrenciId equals ogrenci.Id
            join donem in db.Donemler on liste.DonemId equals donem.Id
            where program.HedefBolum == "Bilgisayar Mühendisliği" &&
                liste.Durum == DersSecimiDurumu.Onaylandi && !liste.GecmisAktarimiMi &&
                db.DersSecimKalemleri.Any(k => k.ListeId == liste.Id && k.IptalAni == null) &&
                (donem.AkademikYilBaslangici < current.AkademikYilBaslangici ||
                    donem.AkademikYilBaslangici == current.AkademikYilBaslangici && donem.Yariyil < current.Yariyil ||
                    donem.Id == current.Id && donem.BitisTarihi < bugun) &&
                !transkriptler.Any(b => b.ProgramId == program.Id && b.ArsivDonemId == donem.Id)
            orderby donem.AkademikYilBaslangici descending, donem.Yariyil descending, ogrenci.OgrenciNo, program.Id
            select new EksikTranskriptSatiri(program.Id, ogrenci.OgrenciNo, (ogrenci.Ad ?? "") + " " + (ogrenci.Soyad ?? ""),
                program.Tur, donem.AkademikYilBaslangici, donem.Yariyil, donem.Ad)).ToListAsync(ct);
    }
}

using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.Belgeler;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Services.Paneller;

internal sealed class BekleyenIslerOkuma(AppDbContext db)
{
    private IQueryable<Guid> AktifProgramlar() => db.OgrenciProgramlari.AsNoTracking()
        .Where(p => p.AktifMi && p.HedefBolum == "Bilgisayar Mühendisliği").Select(p => p.Id);

    public IQueryable<Guid> DersListeleri()
    {
        var programs = AktifProgramlar();
        return db.DersSecimleri.AsNoTracking()
            .Where(l => l.Durum == DersSecimiDurumu.OnayBekliyor && programs.Contains(l.ProgramId)
                && db.Donemler.Any(d => d.Id == l.DonemId && d.IslemDonemiMi))
            .Select(l => l.Id);
    }

    // Program kimliği not kuyruğunda öğrenciye giden bağlantıyı süzmek için kullanılır.
    public IQueryable<DersDenemesi> Notlar()
    {
        var programs = AktifProgramlar();
        return from revision in db.DersDenemeSurumleri.AsNoTracking()
               join attempt in db.DersDenemeleri on revision.DenemeId equals attempt.Id
               join item in db.DersSecimKalemleri on attempt.DersSecimKalemiId equals item.Id
               join list in db.DersSecimleri on item.ListeId equals list.Id
               where revision.SurumNo > 0 && revision.OnayDurumu == KayitOnayDurumu.OnayBekliyor &&
                     item.IptalAni == null && list.Durum == DersSecimiDurumu.Onaylandi &&
                     programs.Contains(attempt.ProgramId) &&
                     !db.DersDenemeSurumleri.Any(next => next.DenemeId == revision.DenemeId && next.SurumNo > revision.SurumNo)
               select attempt;
    }

    public IQueryable<Guid> Evraklar()
    {
        var programs = AktifProgramlar();
        var periods = from period in db.Donemler.AsNoTracking()
                      from current in db.Donemler.Where(d => d.IslemDonemiMi)
                      where period.AkademikYilBaslangici < current.AkademikYilBaslangici ||
                            period.AkademikYilBaslangici == current.AkademikYilBaslangici && period.Yariyil <= current.Yariyil
                      select period.Id;
        return db.Belgeler.AsNoTracking().Where(b => b.Kapsam == BelgeKapsami.Kisisel &&
            b.ProgramId.HasValue && programs.Contains(b.ProgramId.Value) &&
            b.OnayDurumu == BelgeOnayDurumu.OnayBekliyor && b.IcerikDurumu == BelgeIcerikDurumu.Mevcut &&
            b.Sha256 != null && b.DepolamaAnahtari != null &&
            (!b.DepolamaAnahtari.StartsWith(BelgeDeposu.KarantinaOneki) ||
                db.BelgeTaramaKayitlari.Any(t => t.Anahtar == b.DepolamaAnahtari && t.Sha256 == b.Sha256 &&
                    t.Durum == BelgeTaramaDurumu.Temiz)) &&
            b.GenelBelgeId == null && b.SurumNo == null && b.ResmiBaglanti == null &&
            (b.KisiselBelgeSerisiId == null || !db.Belgeler.Any(n =>
                n.KisiselBelgeSerisiId == b.KisiselBelgeSerisiId && n.KisiselSurumNo > b.KisiselSurumNo)) &&
            ((b.EvrakGonderimiId == null && db.DersSecimleri.Any(l =>
                l.Id == b.DersSecimiId && l.ProgramId == b.ProgramId && periods.Contains(l.DonemId))) ||
             (b.DersSecimiId == null && db.EvrakGonderimleri.Any(e =>
                e.Id == b.EvrakGonderimiId && e.ProgramId == b.ProgramId && periods.Contains(e.DonemId)))))
            .Select(b => b.Id);
    }
}

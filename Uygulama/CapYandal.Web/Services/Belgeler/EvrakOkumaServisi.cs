using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Services.Belgeler;

public sealed class EvrakOkumaServisi(AppDbContext db, UserManager<UygulamaKullanicisi> users, HesapErisimi access)
{
    public async Task<EvrakSayfaModel?> OkuAsync(Guid actorId, Guid? programId, int? year, int? semester,
        Guid? listId = null, CancellationToken ct = default, bool gecmisiEkle = true, bool sadeceBekleyen = false)
    {
        var actor = await users.FindByIdAsync(actorId.ToString());
        if (actor is null) return null;
        await db.Entry(actor).ReloadAsync(ct);
        var permission = await access.OkuAsync(actor);
        var student = permission.Roller.Contains(UygulamaRolleri.Ogrenci);
        var coordinator = permission.Roller.Contains(UygulamaRolleri.Koordinator);
        if (!permission.Izinli || permission.ParolaDegisikligiGerekli ||
            !(student || coordinator || permission.Roller.Contains(UygulamaRolleri.BolumBaskani)) || (sadeceBekleyen && !coordinator)) return null;

        var current = await db.Donemler.AsNoTracking().SingleOrDefaultAsync(d => d.IslemDonemiMi, ct);
        var sem = semester ?? (int?)current?.Yariyil ?? 1;
        var y = year ?? (current is null ? DateTime.UtcNow.Year : TakvimYili(current));
        if (y is < 2 or > 9998 || sem is < 1 or > 2) return null;
        var academic = sem == (int)AkademikYariyil.Bahar ? y - 1 : y;
        var archive = gecmisiEkle && year is null && semester is null && listId is null && current is not null;

        var periods = await db.Donemler.AsNoTracking().Where(d =>
            (d.AkademikYilBaslangici == academic && (int)d.Yariyil == sem) ||
            (archive && current != null && (d.AkademikYilBaslangici < current.AkademikYilBaslangici ||
              d.AkademikYilBaslangici == current.AkademikYilBaslangici && d.Yariyil <= current.Yariyil)))
            .OrderByDescending(d => d.AkademikYilBaslangici).ThenByDescending(d => d.Yariyil).ToListAsync(ct);
        var period = periods.SingleOrDefault(d => d.AkademikYilBaslangici == academic && (int)d.Yariyil == sem);
        var programs = await (from p in db.OgrenciProgramlari.AsNoTracking()
            join u in db.Users.AsNoTracking() on p.OgrenciId equals u.Id
            where p.HedefBolum == "Bilgisayar Mühendisliği" && (!student || p.OgrenciId == actorId) &&
                (programId == null || p.Id == programId)
            orderby u.OgrenciNo
            select new { p.Id, p.AktifMi, u.OgrenciNo, Ad = ((u.Ad ?? "") + " " + (u.Soyad ?? "")).Trim() }).ToListAsync(ct);
        if (programId is not null && programs.Count == 0) return null;
        if (programs.Count == 0) return new(y, sem, current is not null, []);

        var programIds = programs.Select(p => p.Id).ToArray();
        var periodIds = periods.Select(p => p.Id).ToArray();
        var selectedLists = db.DersSecimleri.AsNoTracking().Where(l => programIds.Contains(l.ProgramId) &&
            periodIds.Contains(l.DonemId) && (listId == null || l.Id == listId));
        var lists = await selectedLists.Select(l => new { l.ProgramId, l.DonemId, l.Durum, l.GecmisAktarimiMi }).ToListAsync(ct);
        var approvedPeriods = lists.Where(l => l.Durum == DersSecimiDurumu.Onaylandi && !l.GecmisAktarimiMi)
            .Select(l => (l.ProgramId, l.DonemId)).ToHashSet();
        var lockedSeries = (await db.KisiselBelgeSerileri.AsNoTracking().Where(s => programIds.Contains(s.ProgramId) && s.OgrenciKilidi)
            .Select(s => s.Id).ToListAsync(ct)).ToHashSet();
        var documents = db.Belgeler.AsNoTracking().Where(b => b.Kapsam == BelgeKapsami.Kisisel &&
            b.GenelBelgeId == null && b.SurumNo == null && b.ResmiBaglanti == null);
        var listDocuments = await (from list in selectedLists
            join file in documents on (Guid?)list.Id equals file.DersSecimiId
            where file.EvrakGonderimiId == null && file.ProgramId == list.ProgramId
            select new { list.ProgramId, list.DonemId, Dosya = file }).ToListAsync(ct);
        if (listId is null)
        {
            var submissionDocuments = await (from submission in db.EvrakGonderimleri.AsNoTracking()
                join file in documents on (Guid?)submission.Id equals file.EvrakGonderimiId
                where programIds.Contains(submission.ProgramId) && periodIds.Contains(submission.DonemId) &&
                    file.DersSecimiId == null && file.ProgramId == submission.ProgramId
                select new { submission.ProgramId, submission.DonemId, Dosya = file }).ToListAsync(ct);
            listDocuments.AddRange(submissionDocuments);
        }
        var docsByPeriod = listDocuments.OrderBy(x => x.Dosya.YuklemeAni)
            .ToLookup(x => (x.ProgramId, x.DonemId), x => x.Dosya);
        var taramalar = await BelgeDeposu.TaramaDurumlariAsync(db, listDocuments.Select(x => x.Dosya.DepolamaAnahtari), ct);
        var requests = await db.EkBelgeIstekleri.AsNoTracking()
            .Where(r => programIds.Contains(r.ProgramId) && periodIds.Contains(r.DonemId))
            .OrderBy(r => r.IstekAni)
            .Select(r => new
            {
                Kayit = r,
                OgrenciKilidi = db.Belgeler.Any(b => b.EkBelgeIstegiId == r.Id &&
                    db.KisiselBelgeSerileri.Any(s => s.Id == b.KisiselBelgeSerisiId && s.OgrenciKilidi))
            }).ToListAsync(ct);
        var requestsByPeriod = requests.ToLookup(x => (x.Kayit.ProgramId, x.Kayit.DonemId), x =>
            new EkBelgeIstekSatiri(x.Kayit.Id, x.Kayit.BelgeTuru, x.Kayit.IstekMetni, BelgeArsivKurali.IstekDurumuAdi(x.Kayit.Durum),
                x.Kayit.IstekAni, x.Kayit.KararGerekcesi) { DurumKodu = x.Kayit.Durum, OgrenciKilidi = x.OgrenciKilidi });

        var result = new List<EvrakBaglamModel>();
        foreach (var program in programs)
        {
            if (listId is not null && !lists.Any(l => l.ProgramId == program.Id && l.DonemId == period?.Id)) continue;

            EvrakBaglamModel Baglam(Donem? d)
            {
                var key = (program.Id, d?.Id ?? Guid.Empty);
                var docs = docsByPeriod[key].ToArray();
                var valid = d is not null && current is not null &&
                    (d.AkademikYilBaslangici < current.AkademikYilBaslangici ||
                     d.AkademikYilBaslangici == current.AkademikYilBaslangici && d.Yariyil <= current.Yariyil);
                var label = d is null ? $"{y} {(sem == 1 ? "Güz" : "Bahar")}" :
                    $"{TakvimYili(d)} {(d.Yariyil == AkademikYariyil.Guz ? "Güz" : "Bahar")}";
                return new(program.Id, d?.Id, listId, program.Ad, label,
                    valid && (coordinator || student && program.AktifMi && listId is null),
                    DosyaSatirlari(docs, lockedSeries, taramalar))
                {
                    OgrenciNo = program.OgrenciNo, Inceleyebilir = coordinator, Istekler = requestsByPeriod[key].ToArray()
                };
            }

            var context = Baglam(period);
            if (archive)
            {
                context = context with
                {
                    GecmisDonemler = periods.Where(d =>
                    {
                        var key = (program.Id, d.Id);
                        return d.Id != period?.Id && (docsByPeriod.Contains(key) || requestsByPeriod.Contains(key) || approvedPeriods.Contains(key));
                    }).Select(d => Baglam(d) with { GecmisDonemMi = true }).ToArray()
                };
            }
            result.Add(context);
        }
        if (sadeceBekleyen)
        {
            var ids = (await new CapYandal.Web.Services.Paneller.BekleyenIslerOkuma(db)
                .Evraklar().ToListAsync(ct)).ToHashSet();
            for (var i = 0; i < result.Count; i++)
            {
                var context = result[i];
                result[i] = BekleyenleriBirak(context, ids) with
                {
                    GecmisDonemler = context.GecmisDonemler.Select(d => BekleyenleriBirak(d, ids))
                        .Where(d => d.Dosyalar.Count != 0).ToArray()
                };
            }
            result.RemoveAll(d => d.Dosyalar.Count == 0 && d.GecmisDonemler.Count == 0);
        }
        return new(y, sem, current is not null, result);
    }

    private static EvrakBaglamModel BekleyenleriBirak(EvrakBaglamModel context, IReadOnlySet<Guid> ids) =>
        context with { Dosyalar = context.Dosyalar.Where(d => ids.Contains(d.Id) && d.GuncelMi && d.Mevcut).ToArray(), Istekler = [], Yuklenebilir = false };

    private static int TakvimYili(Donem d) => d.AkademikYilBaslangici + (d.Yariyil == AkademikYariyil.Bahar ? 1 : 0);

    private static IReadOnlyList<EvrakDosyaModel> DosyaSatirlari(IReadOnlyList<Belge> docs, IReadOnlySet<Guid> lockedSeries,
        IReadOnlyDictionary<string, BelgeTaramaDurumu> taramalar) =>
        docs.Select(b =>
        {
            var tarama = BelgeDeposu.TaramaMesaji(b.DepolamaAnahtari, taramalar);
            return new EvrakDosyaModel(b.Id, b.DosyaAdi ?? "Dosya", b.BoyutBayt,
            (tarama == "Güvenlik taraması bekleniyor." ? "Tarama yapılıyor." : tarama) ?? (b.IcerikDurumu switch
            {
                BelgeIcerikDurumu.Mevcut => b.Sha256 == null ? "Dosya doğrulanamıyor" : "Mevcut",
                BelgeIcerikDurumu.Temizleniyor => "Kaldırma tamamlanmadı",
                _ => "İçerik kaldırıldı"
            }),
            Convert.ToBase64String(b.RowVersion), tarama is null && b.IcerikDurumu == BelgeIcerikDurumu.Mevcut && b.Sha256 != null, false)
        {
            SeriId = b.KisiselBelgeSerisiId, IstekId = b.EkBelgeIstegiId, SurumNo = b.KisiselSurumNo,
            Tur = b.KisiselTur, Onay = b.OnayDurumu, Gerekce = b.KararGerekcesi,
            OgrenciKilidi = b.KisiselBelgeSerisiId is { } seriesId && lockedSeries.Contains(seriesId),
            YuklemeAni = b.YuklemeAni,
            GuncelMi = b.KisiselBelgeSerisiId is null || !docs.Any(newer =>
                newer.KisiselBelgeSerisiId == b.KisiselBelgeSerisiId && newer.KisiselSurumNo > b.KisiselSurumNo)
        };
        }).ToArray();
}

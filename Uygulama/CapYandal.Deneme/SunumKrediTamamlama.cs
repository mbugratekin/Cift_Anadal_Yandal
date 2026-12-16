using System.Data;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız başlatıcının sahiplik ve doğrulanmış SQL yedeğinden sonra çağırdığı sunum hazırlığı.
internal static class SunumKrediTamamlama
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var students = await db.Users.AsNoTracking().Where(u => u.OgrenciNo != null).ToListAsync();
        if (students.Count != 30 || students.Any(u => u.OgrenciNo is not ("000000001" or "000000002") &&
            (!u.OgrenciNo!.StartsWith("900000", StringComparison.Ordinal) ||
             u.Email != $"deneme.{u.OgrenciNo}@selcuk.edu.tr" && u.Email != $"sunum.{u.OgrenciNo}@selcuk.edu.tr")))
            throw new InvalidOperationException("Sentetik hedef kümesi doğrulanamadı.");
        var actor = await db.Users.Where(u => u.UserName == "ilker.ozkan" || u.UserName == "koordinator").Select(u => u.Id).SingleAsync();
        var ids = await (from l in db.DersSecimleri.AsNoTracking() join p in db.OgrenciProgramlari.AsNoTracking() on l.ProgramId equals p.Id
            join d in db.Donemler on l.DonemId equals d.Id
            where d.IslemDonemiMi && p.AktifMi && p.Tur == OgrenciProgramTuru.Cap && l.Durum != DersSecimiDurumu.IptalEdildi
            select l.Id).ToArrayAsync();
        var approvals = sp.GetRequiredService<DersOnayServisi>(); var lists = sp.GetRequiredService<DersListeServisi>();
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var list = await db.DersSecimleri.AsNoTracking().SingleAsync(l => l.Id == id);
            var old = await db.DersSecimKalemleri.AsNoTracking().Where(k => k.ListeId == id && k.IptalAni == null).ToListAsync();
            const string reason = "Dönem ders yükünü tamamlama";
            // Örnek ders yükü mesleki eğitim/staj dersiyle tek kalemde doldurulmaz.
            var retained = old.Where(k => !(k.KrediKopyasi > 5 && k.DuzeltmeGerekcesi == reason)).ToArray();
            var total = retained.Sum(k => k.KrediKopyasi ?? 0); if (total >= 20 && retained.Length == old.Count) { await tx.CommitAsync(); continue; }
            var selected = retained.Select(k => k.DersId).ToList();
            var pool = await db.SablonDersleri.AsNoTracking().Where(c => c.SablonId == list.SablonId && c.EtkinMi && c.Kredi > 0 && c.Kredi <= 5).ToListAsync();
            while (total < 20)
            {
                var next = pool.Where(c => !selected.Contains(c.DersId)).OrderBy(c => Math.Abs((c.Kredi ?? 0) - (20 - total))).FirstOrDefault();
                if (next is null) throw new InvalidOperationException("Havuzda 20 kredi örneği için yeterli ders yok.");
                selected.Add(next.DersId); total += next.Kredi!.Value;
            }
            if (list.Durum == DersSecimiDurumu.Onaylandi)
            {
                var answer = await approvals.KararVerAsync(actor, new(id, Convert.ToBase64String(list.RowVersion), DersSecimiDurumu.Reddedildi, reason));
                if (answer != DersOnaySonucu.Basarili) throw new InvalidOperationException("Liste kilidi açılamadı: " + answer);
            }
            db.ChangeTracker.Clear();
            var version = await db.DersSecimleri.AsNoTracking().Where(l => l.Id == id).Select(l => l.RowVersion).SingleAsync();
            var template = await db.DersSablonlari.AsNoTracking().SingleAsync(s => s.Id == list.SablonId);
            var result = await lists.DuzeltAsync(actor, new(id, Convert.ToBase64String(version), Convert.ToBase64String(template.RowVersion), selected.ToArray(), reason));
            if (result.Sonuc != DersListeSonucu.Basarili) throw new InvalidOperationException("Ders yükü tamamlanamadı: " + result.Sonuc);
            db.ChangeTracker.Clear();
            var nextVersion = await db.DersSecimleri.AsNoTracking().Where(l => l.Id == id).Select(l => l.RowVersion).SingleAsync();
            if (await approvals.KararVerAsync(actor, new(id, Convert.ToBase64String(nextVersion))) != DersOnaySonucu.Basarili)
                throw new InvalidOperationException("Ders yükü onaylanamadı.");
            await tx.CommitAsync(); Console.WriteLine($"ÇAP örneği tamamlandı: {selected.Count} ders / {total} kredi");
        }
    }
}

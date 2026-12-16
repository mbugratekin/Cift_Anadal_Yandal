using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Başlatıcı sahiplik ve doğrulanmış SQL yedeği kontrolünden sonra çağırır.
// Mevcut iki sentetik bekleyen listeyi gerçek karar servisiyle reddeder; hesap/parola üretmez.
internal static class SunumRetOrnekleri
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var actor = await db.Users.Where(u => u.UserName == "ilker.ozkan" || u.UserName == "deneme.koordinator" || u.UserName == "koordinator").Select(u => u.Id).SingleAsync();
        foreach (var number in new[] { "900000102", "900000107" })
        {
            db.ChangeTracker.Clear();
            var list = await (from l in db.DersSecimleri.AsNoTracking()
                              join p in db.OgrenciProgramlari on l.ProgramId equals p.Id
                              join u in db.Users on p.OgrenciId equals u.Id
                              join d in db.Donemler on l.DonemId equals d.Id
                              where u.OgrenciNo == number && d.IslemDonemiMi
                              select l).SingleAsync();
            if (list.Durum == DersSecimiDurumu.Reddedildi) continue;
            // Kullanıcı daha önce karar verdiyse kabul edilmiş listeye dokunulmaz.
            if (list.Durum != DersSecimiDurumu.OnayBekliyor)
                throw new InvalidOperationException("Ret sunumu için bekleyen liste bulunamadı: " + number);
            var result = await sp.GetRequiredService<DersOnayServisi>().KararVerAsync(actor,
                new(list.Id, Convert.ToBase64String(list.RowVersion), DersSecimiDurumu.Reddedildi,
                    "Belirtilen dersleri koordinatör görüşmesine göre düzenleyerek yeniden onaya gönderin."));
            if (result != DersOnaySonucu.Basarili)
                throw new InvalidOperationException("Ret sunumu kaydedilemedi: " + number + " / " + result);
            Console.WriteLine(number + ": Reddedildi (gerekçe ve işlem geçmişi korundu).");
        }
    }
}

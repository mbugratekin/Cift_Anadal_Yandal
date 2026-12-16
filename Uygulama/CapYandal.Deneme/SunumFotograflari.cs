using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Sahipliği doğrulanmış yerel sunum ortamı içindir; HTTP yetkisi veya öğrenci onayı taklidi eklemez.
internal static class SunumFotograflari
{
    internal static async Task HazirlaAsync(IServiceProvider services, string repo)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var actor = await db.Users.AsNoTracking().Where(u => u.UserName == "ilker.ozkan" || u.UserName == "deneme.koordinator" || u.UserName == "koordinator").Select(u => u.Id).SingleAsync();
        // On teslim öğrencisinin yarısı fotoğraflı, yarısı siluetli bırakılır; iki görünüm de değerlendirilebilir.
        string[] numbers = ["900000101", "900000102", "900000103", "900000106", "900000107"];
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        for (var i = 0; i < numbers.Length; i++)
        {
            var number = numbers[i];
            var user = await db.Users.AsNoTracking().SingleAsync(u => u.OgrenciNo == number);
            if (await db.KullaniciFotograflari.AnyAsync(f => f.KullaniciId == user.Id)) continue;
            var file = Path.Combine(repo, "Gelistirme", "TestVarliklari", "2026-10-16-Portreler", $"portre-{i + 1}.png");
            var bytes = ProfilFotografi.Hazirla(await File.ReadAllBytesAsync(file), Path.GetFileName(file), "image/png");
            var now = DateTimeOffset.UtcNow;
            db.KullaniciFotograflari.Add(new() { KullaniciId = user.Id, JpegIcerik = bytes, OnayAni = now });
            db.DegisiklikGecmisi.Add(new()
            {
                Id = Guid.NewGuid(), VarlikTuru = nameof(KullaniciFotografi), VarlikAnahtari = user.Id.ToString(),
                Islem = "TeslimFotografiHazirla", YapanKullaniciId = actor, IslemAni = now,
                YeniDeger = JsonSerializer.Serialize(new { user.Id, BoyutBayt = bytes.Length, Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), Kaynak = "Teslim portresi" })
            });
        }
        // Önceki sırayla dağıtılmış bilinen sentetik portreleri düzelt; özel yüklemelere dokunma.
        var portraits = new Dictionary<int, byte[]>();
        for (var n = 1; n <= 6; n++)
        {
            var file = Path.Combine(repo, "Gelistirme", "TestVarliklari", "2026-10-16-Portreler", $"portre-{n}.png");
            portraits[n] = ProfilFotografi.Hazirla(await File.ReadAllBytesAsync(file), Path.GetFileName(file), "image/png");
        }
        var students = await db.Users.AsNoTracking().Where(u => u.OgrenciNo != null && SentetikPortreEslesmesi.Numaralar.Contains(u.OgrenciNo)).ToListAsync();
        foreach (var student in students)
        {
            if (SentetikPortreEslesmesi.Portre(student.OgrenciNo!, student.Ad, student.Soyad) is not { } portrait) continue;
            var photo = await db.KullaniciFotograflari.SingleOrDefaultAsync(f => f.KullaniciId == student.Id);
            if (photo is null || !portraits.Values.Any(b => b.AsSpan().SequenceEqual(photo.JpegIcerik))) continue;
            var bytes = portraits[portrait];
            if (bytes.AsSpan().SequenceEqual(photo.JpegIcerik)) continue;
            var before = Convert.ToHexString(SHA256.HashData(photo.JpegIcerik));
            photo.JpegIcerik = bytes; photo.OnayAni = DateTimeOffset.UtcNow;
            db.DegisiklikGecmisi.Add(new() { Id = Guid.NewGuid(), VarlikTuru = nameof(KullaniciFotografi), VarlikAnahtari = student.Id.ToString(),
                Islem = "TeslimPortreEslesmesiDuzelt", YapanKullaniciId = actor, IslemAni = photo.OnayAni,
                OncekiDeger = JsonSerializer.Serialize(new { Sha256 = before }), YeniDeger = JsonSerializer.Serialize(new { Sha256 = Convert.ToHexString(SHA256.HashData(bytes)), Kaynak = "Teslim karakter eşleştirmesi" }) });
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}

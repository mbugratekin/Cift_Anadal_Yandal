using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Dersler;
using CapYandal.Web.Services.Gano;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

var connection = Environment.GetEnvironmentVariable("ConnectionStrings__CapYandal")
    ?? throw new InvalidOperationException("Veritabanı bağlantısı gerekli.");
var username = Environment.GetEnvironmentVariable("CAP_KOORDINATOR_ADI")
    ?? throw new InvalidOperationException("Koordinatör kullanıcı adı gerekli.");
var password = Environment.GetEnvironmentVariable("CAP_KOORDINATOR_PAROLA")
    ?? throw new InvalidOperationException("Koordinatör parolası gerekli.");
var email = Environment.GetEnvironmentVariable("CAP_KOORDINATOR_EPOSTA")
    ?? throw new InvalidOperationException("Koordinatör e-posta adresi gerekli.");

if (!int.TryParse(Environment.GetEnvironmentVariable("CAP_AKADEMIK_YIL"), out var year) ||
    year is < 1900 or > 9998 ||
    !int.TryParse(Environment.GetEnvironmentVariable("CAP_YARIYIL"), out var semester) ||
    semester is < 1 or > 2)
    throw new InvalidOperationException("Akademik yıl başlangıcını ve yarıyılı (1 Güz, 2 Bahar) girin.");

var services = new ServiceCollection();
services.AddLogging();
services.AddSingleton<TimeProvider>(TimeProvider.System);
services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connection));
services.AddIdentityCore<UygulamaKullanicisi>(options =>
{
    options.User.RequireUniqueEmail = true;
    options.Password.RequiredLength = 8;
})
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddPasswordValidator<BoslukIcermezSifreDogrulayici>()
    .AddPasswordValidator<YayginSifreDogrulayici>();
services.AddScoped<HesapErisimi>();
services.AddScoped<SablonKayitServisi>();
services.AddScoped<AkademikKosulServisi>();
services.AddScoped<KayitKapisiServisi>();

await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var sp = scope.ServiceProvider;
var db = sp.GetRequiredService<AppDbContext>();
var users = sp.GetRequiredService<UserManager<UygulamaKullanicisi>>();
var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();

Guid actorId;
await using (var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable))
{
    if (await db.Users.AnyAsync())
        throw new InvalidOperationException("Veritabanında hesap bulundu; ilk kurulum çalıştırılmadı.");
    foreach (var name in new[] { UygulamaRolleri.Koordinator, UygulamaRolleri.BolumBaskani, UygulamaRolleri.Ogrenci })
    {
        if (!await roles.RoleExistsAsync(name))
        {
            var result = await roles.CreateAsync(new IdentityRole<Guid>(name));
            if (!result.Succeeded) throw new InvalidOperationException("Rol oluşturulamadı.");
        }
    }
    var user = new UygulamaKullanicisi
    {
        Id = Guid.NewGuid(), UserName = username, Email = email,
        Ad = "Koordinatör", Soyad = "Hesabı", AktifMi = true, EmailConfirmed = true,
    };
    var created = await users.CreateAsync(user, password);
    if (!created.Succeeded)
        throw new InvalidOperationException(string.Join(" ", created.Errors.Select(error => error.Description)));
    var assigned = await users.AddToRoleAsync(user, UygulamaRolleri.Koordinator);
    if (!assigned.Succeeded) throw new InvalidOperationException("Koordinatör rolü atanamadı.");
    actorId = user.Id;
    if (!await db.Donemler.AnyAsync(period => period.IslemDonemiMi))
    {
        var code = $"{year}-{semester}";
        var period = await db.Donemler.SingleOrDefaultAsync(item => item.Kod == code);
        if (period is null)
        {
            period = new Donem
            {
                Id = Guid.NewGuid(), Kod = code, AkademikYilBaslangici = year,
                Yariyil = (AkademikYariyil)semester,
                Ad = $"{year}–{year + 1} {(semester == 1 ? "Güz" : "Bahar")}"
            };
            db.Donemler.Add(period);
        }
        period.IslemDonemiMi = true;
        await db.SaveChangesAsync();
    }
    await tx.CommitAsync();
}

// İlk boş kurulumda resmî ders kataloğu, müfredat şablonları, temel akademik koşullar ve ders kaydı kapısı hazırlanır.
var katalogYolu = Path.Combine(AppContext.BaseDirectory, "Veri", "2026-2027-resmi-katalog.json");
if (File.Exists(katalogYolu) && !await db.Mufredatlar.AnyAsync())
{
    using var katalog = JsonDocument.Parse(await File.ReadAllTextAsync(katalogYolu));
    var dersler = katalog.RootElement.GetProperty("Dersler").EnumerateArray().ToArray();
    var sablonServisi = sp.GetRequiredService<SablonKayitServisi>();
    var sablonIdleri = new List<Guid>();

    async Task<Guid> SablonOlusturAsync(int tur, string? kaynakAnaDal, string ad, IEnumerable<JsonElement> liste)
    {
        if (await sablonServisi.EkleAsync(actorId, new() { Tur = tur, KaynakAnaDal = kaynakAnaDal, MufredatNo = 1, MufredatAdi = ad }) != SablonKayitSonucu.Basarili)
            throw new InvalidOperationException("Başlangıç müfredat şablonu eklenemedi: " + ad);
        var sablon = await db.DersSablonlari.SingleAsync(x => x.MufredatAdi == ad);
        var girdi = liste.Select(x => new SablonDersGirdisi
        {
            Kod = x.GetProperty("Kod").GetString(),
            Ad = x.GetProperty("Ad").GetString(),
            Kredi = x.GetProperty("Kredi").GetString(),
            Akts = x.GetProperty("Akts").GetString(),
            MufredatYariyili = x.GetProperty("MufredatYariyili").GetInt32(),
            Tur = x.GetProperty("Tur").GetInt32()
        }).ToList();
        if (await sablonServisi.KaydetAsync(actorId, new() { SablonId = sablon.Id, Surum = Convert.ToBase64String(sablon.RowVersion), Dersler = girdi }) != SablonKayitSonucu.Basarili)
            throw new InvalidOperationException("Başlangıç ders listesi kaydedilemedi: " + ad);
        return sablon.Id;
    }

    foreach (var protokol in katalog.RootElement.GetProperty("CapProtokolleri").EnumerateArray())
    {
        var kaynak = protokol.GetProperty("KaynakAnaDal").GetString()!;
        var zorunlu = protokol.GetProperty("ZorunluKodlar").EnumerateArray().Select(x => x.GetString()).ToHashSet();
        sablonIdleri.Add(await SablonOlusturAsync(1, kaynak, $"{year}–{year + 1} ÇAP — {kaynak}",
            dersler.Where(x => zorunlu.Contains(x.GetProperty("Kod").GetString()) || x.GetProperty("Tur").GetInt32() == 1)));
    }
    sablonIdleri.Add(await SablonOlusturAsync(2, null, $"{year}–{year + 1} Yan Dal",
        dersler.Where(x => new[] { "3301156", "3301351", "3301352", "3301354", "3301454", "3301455" }.Contains(x.GetProperty("Kod").GetString()))));

    var mufredat = new Mufredat
    {
        Id = Guid.NewGuid(), Ad = $"{year}–{year + 1}", BaslangicYili = year,
        EtkinMi = true, OlusturanKullaniciId = actorId, OlusturmaAni = DateTimeOffset.UtcNow
    };
    db.Mufredatlar.Add(mufredat);
    foreach (var id in sablonIdleri)
        (await db.DersSablonlari.SingleAsync(x => x.Id == id)).MufredatId = mufredat.Id;
    await db.SaveChangesAsync();

    var kuralServisi = sp.GetRequiredService<AkademikKosulServisi>();
    var sablonlar = await db.DersSablonlari.AsNoTracking().Where(x => x.MufredatId == mufredat.Id).ToListAsync();
    foreach (var tur in new[] { OgrenciProgramTuru.Cap, OgrenciProgramTuru.YanDal })
    {
        AkademikKuralGirdisi[] kurallar = tur == OgrenciProgramTuru.Cap
            ? [
                new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.DusmeHakki, 2.72m, 2.50m, 1, "İlk 2,50–2,72 arası düşüş uyarı; 2,50 altı veya ikinci düşük dönem ihlal."),
                new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Tamamlama, GanoKontrolTuru.TekEsik, 2.72m, null, null, "ÇAP tamamlama ana dal GANO koşulu: en az 2,72.")
              ]
            : [
                new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.TekEsik, 2.30m, null, null, "Yan dal devamında ana dal GANO en az 2,30."),
                new(null, GanoKapsami.YanDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.UstUsteDusukDonem, 2.00m, null, 2, "Yan dal GANO iki ardışık dönem 2,00 altında olduğunda devam koşulu ihlali."),
                new(null, GanoKapsami.YanDal, GanoKontrolAmaci.Tamamlama, GanoKontrolTuru.TekEsik, 2.00m, null, null, "Yan dal tamamlama GANO koşulu: en az 2,00.")
              ];
        var sayisal = tur == OgrenciProgramTuru.Cap
            ? sablonlar.Where(x => x.Tur == tur && x.KaynakAnaDal is "Elektrik-Elektronik Mühendisliği" or "Makine Mühendisliği")
                .Select(x => new SayisalKuralGirdisi(SayisalOlcut.TamamlananAkts, x.Id, x.KaynakAnaDal == "Makine Mühendisliği" ? 171 : 135, null, "Çift Anadal Kabul ve Ders Protokol Formu: toplam AKTS")).ToArray()
            : [];
        if ((await kuralServisi.KaydetAsync(actorId, new(tur, null, kurallar) { SayisalKurallar = sayisal })).Durum != AkademikKosulDurumu.Basarili)
            throw new InvalidOperationException("Başlangıç akademik koşulları kaydedilemedi.");
    }

    var takvimYili = semester == 2 ? year + 1 : year;
    var kapiServisi = sp.GetRequiredService<KayitKapisiServisi>();
    if (await kapiServisi.KaydetAsync(actorId, new() { Yil = takvimYili, Yariyil = semester, Niyet = 1, Baslangic = "", Bitis = "" }) != KayitKapiSonucu.Basarili)
        throw new InvalidOperationException("Ders kayıt dönemi açılamadı.");
}

Console.WriteLine("İlk koordinatör hesabı, başlangıç dönemi ve ders kataloğu oluşturuldu.");

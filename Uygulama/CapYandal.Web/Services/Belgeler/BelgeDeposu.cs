using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace CapYandal.Web.Services.Belgeler;

public sealed record DepolananBelge(string Anahtar,string Mime,long Boyut,string Sha256)
{
    public void TaramaKaydiEkle(AppDbContext db, DateTimeOffset kayitAni)
    {
        if (Anahtar.StartsWith(BelgeDeposu.KarantinaOneki, StringComparison.Ordinal))
            db.BelgeTaramaKayitlari.Add(new()
            {
                Anahtar = Anahtar, IcerikTuru = Mime, Boyut = Boyut, Sha256 = Sha256, KayitAni = kayitAni
            });
    }
}

// Yetki ve DB sürüm işlemi çağıran servistedir. Dizin yalnız uygulama hesabınca yazılabilir olmalıdır.
public sealed class BelgeDeposu
{
    private readonly string kok;
    internal const string KarantinaOneki = "q";
    internal static string? TaramaMesaji(string? anahtar, IReadOnlyDictionary<string, BelgeTaramaDurumu> durumlar)
    {
        if (anahtar?.StartsWith(KarantinaOneki, StringComparison.Ordinal) != true) return null;
        return durumlar.GetValueOrDefault(anahtar) switch
        {
            BelgeTaramaDurumu.Temiz => null,
            BelgeTaramaDurumu.Reddedildi => "Güvenlik taramasında reddedildi.",
            _ => "Güvenlik taraması bekleniyor."
        };
    }

    internal static async Task<Dictionary<string, BelgeTaramaDurumu>> TaramaDurumlariAsync(
        AppDbContext db, IEnumerable<string?> depolari, CancellationToken ct)
    {
        var anahtarlar = depolari.OfType<string>()
            .Where(x => x.StartsWith(KarantinaOneki, StringComparison.Ordinal)).Distinct().ToArray();
        return anahtarlar.Length == 0 ? [] : await db.BelgeTaramaKayitlari.AsNoTracking()
            .Where(x => anahtarlar.Contains(x.Anahtar)).ToDictionaryAsync(x => x.Anahtar, x => x.Durum, ct);
    }
    private static readonly Regex AnahtarBicimi=new(@"\Aq?[0-9a-f]{32}\.(pdf|docx)\z",RegexOptions.CultureInvariant);
    private readonly BelgeIcerikDenetimi denetim;
    private readonly ILogger<BelgeDeposu> logger;
    private readonly string? karantina;
    private readonly IServiceScopeFactory? kapsamaErisim;
    public BelgeDeposu(string ozelDizin,string webRoot, BelgeIcerikDenetimi? icerikDenetimi = null, ILogger<BelgeDeposu>? gunluk = null,
        IServiceScopeFactory? scopeFactory = null, bool beklet = false)
    {
        denetim = icerikDenetimi ?? new();
        logger = gunluk ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<BelgeDeposu>.Instance;
        kok = OzelDepolamaDizini.Hazirla(ozelDizin, webRoot);
        kapsamaErisim = scopeFactory;
        if (beklet)
            karantina = OzelDepolamaDizini.Hazirla(Path.Combine(kok, "Karantina"), webRoot);
    }
    private void DizinDogrula()
    {
        OzelDepolamaDizini.BaglantiOlmadiginiDogrula(kok);
    }
    private string Yol(string key)
    {
        if(!AnahtarBicimi.IsMatch(key))throw new ArgumentException("Depo anahtarı geçersiz.");
        DizinDogrula();
        if (!key.StartsWith(KarantinaOneki, StringComparison.Ordinal)) return Path.Combine(kok, key);
        var dizin = karantina ?? Path.Combine(kok, "Karantina");
        OzelDepolamaDizini.BaglantiOlmadiginiDogrula(dizin);
        return Path.Combine(dizin, key);
    }
    public async Task<DepolananBelge> KaydetAsync(IFormFile? dosya,CancellationToken iptal=default)
    {
        iptal.ThrowIfCancellationRequested();
        var result=await BelgeDosyaOkuyucu.OkuAsync(dosya,iptal);
        if(!result.Basarili)throw new InvalidDataException(result.Hata);
        string suffix=result.GuvenliMime=="application/pdf"?".pdf":".docx";
        var key=(karantina is null ? "" : KarantinaOneki)+Guid.NewGuid().ToString("N")+suffix;
        var metadata=new DepolananBelge(key,result.GuvenliMime!,result.Icerik!.LongLength,Convert.ToHexString(SHA256.HashData(result.Icerik)));
        var target=Yol(key);var staging=target+"."+Guid.NewGuid().ToString("N")+".tmp";
        bool created=false;
        try
        {
            await using(var file=new FileStream(staging,FileMode.CreateNew,FileAccess.Write,FileShare.None,8192,FileOptions.Asynchronous))
            {
                created=true;await file.WriteAsync(result.Icerik!,iptal);await file.FlushAsync(iptal);file.Flush(flushToDisk:true);
            }
            if (karantina is null) await denetim.DogrulaAsync(staging, iptal);
            iptal.ThrowIfCancellationRequested();DizinDogrula();
            File.Move(staging,target,overwrite:false);created=false;
            // Move başarılı olduktan sonra iptal hatası üretme: çağıran dosyanın yazıldığını bilmelidir.
            return metadata;
        }
        finally
        {
            if (created)
            {
                try { File.Delete(staging); }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    logger.LogCritical("Yayımlanmamış belge geçici dosyası temizlenemedi. İşlem: {Kimlik}, Hata: {Tur}", key, error.GetType().Name);
                    throw new IOException("Geçici belge temizliği tamamlanamadı; yönetici kontrolü gerekir.");
                }
            }
        }
    }
    public async Task<FileStream> AcAsync(DepolananBelge metadata,CancellationToken iptal=default)
    {
        if (metadata.Anahtar.StartsWith(KarantinaOneki, StringComparison.Ordinal))
        {
            if (kapsamaErisim is null) throw new IOException("Dosya taraması doğrulanamadı.");
            using var scope = kapsamaErisim.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            if (!await db.BelgeTaramaKayitlari.AsNoTracking().AnyAsync(x =>
                x.Anahtar == metadata.Anahtar && x.Sha256 == metadata.Sha256 &&
                x.Durum == BelgeTaramaDurumu.Temiz, iptal))
                throw new IOException("Dosya güvenlik taramasından geçmedi.");
        }
        return await DosyaAcAsync(metadata, iptal);
    }

    internal Task<FileStream> KarantinadanOkuAsync(BelgeTaramaKaydi kayit, CancellationToken iptal) =>
        DosyaAcAsync(new(kayit.Anahtar, kayit.IcerikTuru, kayit.Boyut, kayit.Sha256), iptal);

    private async Task<FileStream> DosyaAcAsync(DepolananBelge metadata, CancellationToken iptal)
    {
        iptal.ThrowIfCancellationRequested();
        var expectedMime=metadata.Anahtar.EndsWith(".pdf",StringComparison.Ordinal)?"application/pdf":"application/vnd.openxmlformats-officedocument.wordprocessingml.document";
        if(metadata.Mime!=expectedMime)throw new InvalidDataException("Dosya içerik türü eşleşmiyor.");
        var path=Yol(metadata.Anahtar);
        if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Bağlantılı dosya kabul edilmez.");
        var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,8192,FileOptions.Asynchronous);
        try
        {
            if(metadata.Boyut is <=0 or >BelgeSurumKurali.DosyaSiniri ||file.Length!=metadata.Boyut)
                throw new InvalidDataException("Dosya boyutu eşleşmiyor.");
            var expected=Convert.FromHexString(metadata.Sha256);
            var actual=await SHA256.HashDataAsync(file,iptal);
            if(expected.Length!=32||!CryptographicOperations.FixedTimeEquals(expected,actual))throw new InvalidDataException("Dosya özeti eşleşmiyor.");
            file.Position=0;return file;
        }
        catch{await file.DisposeAsync();throw;}
    }
    // Yalnız yetkili servisçe DB'den okunmuş exact anahtar veya bu çağrının ürettiği anahtar.
    // Genel belge geçmişine otomatik temizlik uygulanmaz; erişim iptali önce DB'de tamamlanır.
    public void Kaldir(string anahtar)
    {
        var path=Yol(anahtar);
        try {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) throw new IOException("Bağlantılı dosya kabul edilmez.");
            File.Delete(path);
        }
        catch(FileNotFoundException) { } // Kesinti sonrası aynı kimlik için güvenli tekrar.
    }
}



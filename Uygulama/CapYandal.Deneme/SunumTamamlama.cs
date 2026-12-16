using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Normal web akışında çalışmaz. Başlatıcının sahiplik ve doğrulanmış SQL yedeği şartına tabidir.
internal static class SunumTamamlama
{
    internal static async Task HazirlaAsync(IServiceProvider services,string repo,string root)
    {
        await MakineMufredatlari.HazirlaAsync(services);
        using var scope=services.CreateScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<AppDbContext>();
        var actor=await db.Users.Where(u=>u.UserName=="ilker.ozkan" || u.UserName=="deneme.koordinator" || u.UserName=="koordinator").Select(u=>u.Id).SingleAsync();
        var desktop=Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var source=Environment.GetEnvironmentVariable("CAPYANDAL_BELGE_KAYNAK_DIZINI") ?? Path.Combine(repo,"Gelistirme","KaynakBelgeler");
        (string Path,string Kind)[] files=[
            (Path.Combine(desktop,"Protokol -  Makineden Bilgisayara_04062026120421.pdf"),"Protokoller"),
            (Path.Combine(source,"Protokol - Elektrik-Elektronikten Bilgisayara_04062026120421.pdf"),"Protokoller"),
            (Path.Combine(source,"Cift Ana Dal Yonergesi_09062026155724.pdf"),"Kurallar ve yönergeler"),
            (Path.Combine(source,"Yandal","Yandal_yönergesi_14.11.2023_638355676883393438.pdf"),"Kurallar ve yönergeler"),
            (Path.Combine(source,"FORM01 - Ders Kayıt Formu_04062026120421.docx"),"Ders kayıt formları"),
            (Path.Combine(source,"Yandal","Yan Dal (YDP)_formları.pdf"),"Ders kayıt formları"),
            (Path.Combine(source,"03 - Rehber_04062026120421.pdf"),"Ders kayıt rehberi")];
        foreach(var file in files){
            if(!File.Exists(file.Path))throw new FileNotFoundException("Seçilen kaynak belge yok.",file.Path);
            var name=Path.GetFileName(file.Path);
            if(await db.Belgeler.AnyAsync(b=>b.Kapsam==BelgeKapsami.Genel && b.DosyaAdi==name))continue;
            db.ChangeTracker.Clear();await using var stream=File.OpenRead(file.Path);
            var input=new FormFile(stream,0,stream.Length,"file",name){Headers=new HeaderDictionary(),ContentType=name.EndsWith(".pdf",StringComparison.OrdinalIgnoreCase)?"application/pdf":"application/vnd.openxmlformats-officedocument.wordprocessingml.document"};
            var saved=await sp.GetRequiredService<GenelBelgeKayitServisi>().KaydetAsync(actor,null,file.Kind,null,input);
            if(saved.Kod!=GenelBelgeKayitKodu.Basarili)throw new InvalidOperationException("Kaynak belge güvenli yüklenemedi: "+name+" / "+saved.Kod);
            Console.WriteLine("Kaynak belge yüklendi: "+name);
        }
        db.ChangeTracker.Clear();
        // Önceki dönemde not girişi açık üç ayrı program örneği. Mevcut liste/not değiştirilmez.
        var samplePeriod=await db.Donemler.SingleAsync(d=>d.AkademikYilBaslangici==2025 && d.Yariyil==AkademikYariyil.Bahar);
        foreach(var number in new[]{"900000201","900000211","900000221"}){
            var sample=await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users.AsNoTracking() on p.OgrenciId equals u.Id where u.OgrenciNo==number select p).SingleAsync();
            if(await db.DersSecimleri.AnyAsync(l=>l.ProgramId==sample.Id && l.DonemId==samplePeriod.Id))continue;
            db.ChangeTracker.Clear();await using var sampleTx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var sampleCourses=await db.SablonDersleri.AsNoTracking().Where(c=>c.SablonId==sample.MufredatSablonId && c.EtkinMi && c.MufredatYariyili%2==0).OrderBy(c=>c.Kod).Take(2).ToListAsync();
            if(sampleCourses.Count!=2 || sampleCourses.Any(c=>c.Kod is null || c.Ad is null || c.Akts is null))throw new InvalidOperationException("Not girişi için iki tam havuz dersi gerekli.");
            var now=DateTimeOffset.UtcNow;var sampleList=Guid.NewGuid();
            db.DersSecimleri.Add(new(){Id=sampleList,ProgramId=sample.Id,DonemId=samplePeriod.Id,SablonId=sample.MufredatSablonId!.Value,GonderenKullaniciId=actor,GonderimAni=now,Durum=DersSecimiDurumu.Onaylandi,OnaylayanKullaniciId=actor,OnayAni=now,OgrenciKilidi=true,KararGerekcesi="Sentetik sunum: önceki dönem öğrenci not girişi örneği"});
            foreach(var c in sampleCourses)db.DersSecimKalemleri.Add(new(){Id=Guid.NewGuid(),ListeId=sampleList,ProgramId=sample.Id,DonemId=samplePeriod.Id,SablonId=sample.MufredatSablonId.Value,DersId=c.DersId,DersKoduKopyasi=c.Kod!,DersAdiKopyasi=c.Ad!,AktsKopyasi=c.Akts!.Value,KrediKopyasi=c.Kredi,TurKopyasi=c.Tur,MufredatYariyiliKopyasi=c.MufredatYariyili,EkleyenKullaniciId=actor,EklenmeAni=now});
            db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),VarlikTuru="DersSecimi",VarlikAnahtari=sampleList.ToString(),YapanKullaniciId=actor,IslemAni=now,Islem="SentetikNotGirisOrnegi",OncekiDeger="null",YeniDeger=JsonSerializer.Serialize(new{Sentetik=true,ProgramId=sample.Id,DonemId=samplePeriod.Id,DersSayisi=2})});
            await db.SaveChangesAsync();await sampleTx.CommitAsync();
        }
        db.ChangeTracker.Clear();
        var target=Path.Combine(root,"SUNUM_GIRISLERI.md");
        if(File.Exists(target)){Console.WriteLine("Sunum giriş dosyası mevcut; hesap parolaları tekrar değiştirilmedi.");return;}
        var users=sp.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var accounts=await db.Users.OrderBy(u=>u.OgrenciNo).ToListAsync();
        if(accounts.Count!=32 || accounts.Count(u=>u.OgrenciNo!=null)!=30 || accounts.Any(u=>u.OgrenciNo is { } n && n is not ("000000001" or "000000002") && !n.StartsWith("900000",StringComparison.Ordinal)))
            throw new InvalidOperationException("32 sentetik hesap doğrulanamadı; parola değişmedi.");
        var result=new StringBuilder("# Yalnız yerel sentetik sunum hesapları\n\nBu dosyayı paylaşmayın, hocaya gönderilecek pakete eklemeyin. Gerçek kullanım parolaları değildir. Hazırlama önceki parolaları ve açık oturumları geçersiz kıldı. Yeni parola/davet akışının test edildiği anlamına gelmez.\n\nGiriş: https://localhost:7298/Hesap/Giris\n\n| Kullanıcı adı | Parola | Ad soyad | Rol / program | Program durumu |\n|---|---|---|---|---|\n");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        foreach(var user in accounts){
            var roles=await users.GetRolesAsync(user);
            if(roles.Count!=1 || !UygulamaRolleri.GecerliTekRol(roles.ToArray()))throw new InvalidOperationException("Sentetik hesap rolü beklenenden farklı.");
            var student=roles[0]==UygulamaRolleri.Ogrenci;
            var login=student?user.OgrenciNo!:roles[0]==UygulamaRolleri.Koordinator?"koordinator":"baskan";
            var password=(student?"Ogrenci":roles[0]==UygulamaRolleri.Koordinator?"Koord":"Baskan")+RandomNumberGenerator.GetInt32(1000,10000)+"!";
            var before=new{user.UserName,user.EmailConfirmed,user.ParolaDegisikligiZorunlu};
            user.UserName=login;user.EmailConfirmed=true;user.ParolaDegisikligiZorunlu=false;user.GeciciParolaBitisAni=null;
            if(!(await users.ResetPasswordAsync(user,await users.GeneratePasswordResetTokenAsync(user),password)).Succeeded || !(await users.UpdateSecurityStampAsync(user)).Succeeded)
                throw new InvalidOperationException("Sentetik parola hazırlanamadı; işlem geri alınır.");
            user.AccessFailedCount=0;user.LockoutEnd=null;
            if(!(await users.UpdateAsync(user)).Succeeded)throw new InvalidOperationException("Sentetik hesap kaydı tamamlanamadı.");
            var program=student?await db.OgrenciProgramlari.AsNoTracking().SingleAsync(p=>p.OgrenciId==user.Id):null;
            var label=program is null?roles[0]:(program.Tur==OgrenciProgramTuru.Cap?"ÇAP — ":"Yan Dal — ")+program.KaynakAnaDal;
            result.AppendLine($"| {login} | {password} | {user.Ad} {user.Soyad} | {label} | {(program is null?"Personel":program.AktifMi?"Aktif":"Pasif — karar kaydına bakın")} |");
            db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),VarlikTuru="SentetikSunumHesabi",VarlikAnahtari=user.Id.ToString(),YapanKullaniciId=actor,IslemAni=DateTimeOffset.UtcNow,Islem="SunumGirisHazirla",OncekiDeger=JsonSerializer.Serialize(before),YeniDeger=JsonSerializer.Serialize(new{user.UserName,user.EmailConfirmed,ParolaYenilendi=true,Sentetik=true})});
            await db.SaveChangesAsync();
        }
        if(File.Exists(Path.Combine(root,"SUNUM_30_OGRENCI.md")))result.AppendLine("\n## Sunum senaryoları\n\n"+await File.ReadAllTextAsync(Path.Combine(root,"SUNUM_30_OGRENCI.md")));
        result.AppendLine("\n## Not girişini göstermek için\n\n900000201 (ÇAP Elektrik-Elektronik), 900000211 (ÇAP Makine), 900000221 (Yan Dal): Ders ve Notlar ekranında 2025–2026 Bahar satırlarında iki not alanı açıktır. Transkript yokken gönderim reddedilmeli. Öğrenci Evraklarında 2026/Bahar seçip ÇAP/Yan Dal transkripti yükleyin; sonra not onaya gönderilir. Yanlış not otomatik kesinleşmez: koordinatör transkriptle karşılaştırıp gerekçeyle reddeder. Güncel dönemde not alanının kapalı olması beklenen davranıştır.\n");
        await tx.CommitAsync();
        await using(var output=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None))await output.WriteAsync(Encoding.UTF8.GetBytes(result.ToString()));
        Console.WriteLine("32 sentetik hesabın güncel giriş bilgileri özel SUNUM_GIRISLERI.md dosyasında; parolalar günlüğe yazılmadı.");
    }
}

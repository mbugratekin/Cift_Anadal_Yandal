using System.Data;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız sahipliği ve SQL yedeği doğrulanmış, SMTP kapalı izole kopya.
// Geçmiş notları silmez; gerçek servislerle yeni sürüm ve denetim izi oluşturur.
internal static class SunumTutarliligi
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var allowed = new[] { "000000001", "000000002" }
            .Concat(Enumerable.Range(101,10).Select(x=>"900000"+x))
            .Concat(Enumerable.Range(201,5).Select(x=>"900000"+x))
            .Concat(Enumerable.Range(211,8).Select(x=>"900000"+x))
            .Concat(Enumerable.Range(221,5).Select(x=>"900000"+x)).ToHashSet();
        var students = await db.Users.Where(x=>x.OgrenciNo != null).ToListAsync();
        if (students.Count != 28 || students.Any(x=>!allowed.Contains(x.OgrenciNo!)))
            throw new InvalidOperationException("Beklenen 28 sentetik öğrenci doğrulanamadı; işlem yapılmadı.");
        var actor = await db.Users.Where(x=>x.UserName=="koordinator" || x.UserName=="deneme.koordinator" || x.UserName=="ilker.ozkan").Select(x=>x.Id).SingleAsync();
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var users = sp.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var emailCount = 0;
        foreach (var student in students)
        {
            var expected = student.OgrenciNo + "@ogr.selcuk.edu.tr";
            if (student.Email == expected) continue;
            var user = await users.FindByIdAsync(student.Id.ToString()) ?? throw new InvalidOperationException("Hesap bulunamadı.");
            var old = user.Email;
            if (!(await users.SetEmailAsync(user,expected)).Succeeded || !(await users.UpdateSecurityStampAsync(user)).Succeeded)
                throw new InvalidOperationException("Sentetik e-posta güncellenemedi.");
            db.DegisiklikGecmisi.Add(new() {Id=Guid.NewGuid(),VarlikTuru="UygulamaKullanicisi",VarlikAnahtari=user.Id.ToString(),YapanKullaniciId=actor,IslemAni=DateTimeOffset.UtcNow,
                Islem="SentetikEpostaTutarliligi",OncekiDeger=JsonSerializer.Serialize(new {Eposta=old}),YeniDeger=JsonSerializer.Serialize(new {Eposta=expected,Sentetik=true})});
            await db.SaveChangesAsync(); emailCount++;
        }
        db.ChangeTracker.Clear();
        (string Number,DersDenemeDurumu Status,KayitOnayDurumu Approval,string Reason)[] cases = [
            ("900000104",DersDenemeDurumu.Muaf,KayitOnayDurumu.Onaylandi,"SENTETİK SUNUM: eşdeğer ders muafiyeti örneği; gerçek intibak kararı değildir."),
            ("900000102",DersDenemeDurumu.Alindi,KayitOnayDurumu.OnayBekliyor,"SENTETİK SUNUM: koordinatörün tekrar incelemeye aldığı not örneği; önceki onaylı sürüm korunmuştur."),
            ("900000103",DersDenemeDurumu.Alindi,KayitOnayDurumu.Reddedildi,"SENTETİK SUNUM: transkript ile bildirilen notun uyuşmaması nedeniyle koordinatör inceleme reddi örneği.")];
        foreach (var item in cases)
        {
            var program = await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users on p.OgrenciId equals u.Id where u.OgrenciNo==item.Number && p.AktifMi && p.SonKarar==null select p).SingleAsync();
            if (await (from d in db.DersDenemeleri join v in db.DersDenemeSurumleri on d.Id equals v.DenemeId where d.ProgramId==program.Id && v.Gerekce==item.Reason select v.Id).AnyAsync()) continue;
            var attempt = await (from d in db.DersDenemeleri.AsNoTracking() join k in db.DersSecimKalemleri on d.DersSecimKalemiId equals k.Id
                join l in db.DersSecimleri on k.ListeId equals l.Id join period in db.Donemler on d.DonemId equals period.Id
                where d.ProgramId==program.Id && k.IptalAni==null && l.Durum==DersSecimiDurumu.Onaylandi && !period.IslemDonemiMi
                orderby period.AkademikYilBaslangici descending, period.Yariyil descending, k.DersKoduKopyasi select d).FirstAsync();
            var previous = await db.DersDenemeSurumleri.AsNoTracking().Where(x=>x.DenemeId==attempt.Id).OrderByDescending(x=>x.SurumNo).FirstAsync();
            db.ChangeTracker.Clear();
            var result = await sp.GetRequiredService<DersDenemeServisi>().KaydetAsync(actor,new() {
                ProgramId=program.Id,DonemId=attempt.DonemId,DersSecimKalemiId=attempt.DersSecimKalemiId,DenemeId=attempt.Id,BeklenenSurum=previous.SurumNo,
                Durum=item.Status,OnayDurumu=item.Approval,Not=item.Status==DersDenemeDurumu.Muaf?null:"BB",SayisalNot=item.Status==DersDenemeDurumu.Muaf?null:77,Gerekce=item.Reason });
            if(result.Sonuc!=DersDenemeSonucu.Basarili) throw new InvalidOperationException("Not senaryosu: "+item.Number+" / "+result.Sonuc);
            Console.WriteLine(item.Number+": "+item.Status+" / "+item.Approval);
        }
        db.ChangeTracker.Clear();
        var current = await db.Donemler.AsNoTracking().SingleAsync(x=>x.IslemDonemiMi);
        var lateProgram = await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users on p.OgrenciId equals u.Id where u.OgrenciNo=="900000105" && p.AktifMi select p).SingleAsync();
        var existing = await db.DersSecimleri.AsNoTracking().SingleOrDefaultAsync(x=>x.ProgramId==lateProgram.Id && x.DonemId==current.Id);
        if(existing is null)
        {
            var template=await db.DersSablonlari.AsNoTracking().SingleAsync(x=>x.Id==lateProgram.MufredatSablonId);
            var courses=await db.SablonDersleri.AsNoTracking().Where(x=>x.SablonId==template.Id && x.EtkinMi && x.MufredatYariyili % 2 == (int)current.Yariyil % 2).OrderBy(x=>x.MufredatYariyili).ThenBy(x=>x.Kod).Select(x=>x.DersId).Take(6).ToArrayAsync();
            db.ChangeTracker.Clear();
            var result=await MazeretliDersKaydi.KaydetAsync(db,sp.GetRequiredService<DersListeServisi>(),sp.GetRequiredService<DersOnayServisi>(),actor,
                new(){ProgramId=lateProgram.Id,DonemId=current.Id,SablonSurum=Convert.ToBase64String(template.RowVersion),Dersler=courses,Gerekce="SENTETİK SUNUM: kapalı dönemde koordinatör mazeretli kayıt örneği; gerçek FYK kararı değildir."},default);
            if(result.Sonuc!=DersListeSonucu.Basarili)throw new InvalidOperationException("Mazeretli örnek: "+result.Sonuc);
            Console.WriteLine("900000105: Mazeretli kayıt, öğrenci kilidi korundu.");
        }
        else if(!existing.MazeretliMi) throw new InvalidOperationException("Mazeret örneği için beklenen boş dönem bulunamadı; mevcut liste korunuyor.");
        db.ChangeTracker.Clear();
        var frozenProgram = await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users on p.OgrenciId equals u.Id where u.OgrenciNo=="900000110" && p.AktifMi select p).SingleAsync();
        if (!await db.ProgramDonemIzinleri.AnyAsync(x=>x.ProgramId==frozenProgram.Id && x.IptalAni==null))
        {
            if(await db.DersSecimleri.AnyAsync(x=>x.ProgramId==frozenProgram.Id && x.DonemId==current.Id)) throw new InvalidOperationException("Dondurma örneğinde mevcut ders listesi var.");
            db.ChangeTracker.Clear();
            var result=await sp.GetRequiredService<DonemIzniServisi>().KaydetAsync(actor,new(){ProgramId=frozenProgram.Id,
                BaslangicYili=current.AkademikYilBaslangici,BitisYili=current.AkademikYilBaslangici,BaslangicYariyili=(int)current.Yariyil,BitisYariyili=(int)current.Yariyil,
                Gerekce="SENTETİK SUNUM: henüz ders kaydı bulunmayan dönemde kayıt dondurma örneği; gerçek idari karar değildir."},false);
            if(result!=200)throw new InvalidOperationException("Dondurma örneği: "+result);
            Console.WriteLine("900000110: kayıt dondurma; aynı dönemde ders kaydı yok.");
        }
        await tx.CommitAsync();
        Console.WriteLine("Sentetik e-posta düzeltmesi: "+emailCount+". Tüm değişiklikler tek işlemde tamamlandı; eski sürümler korundu.");
    }
}

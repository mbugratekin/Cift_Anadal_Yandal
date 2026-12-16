using System.Data;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız DenemeBaslatici'nın sahipliğini/yedeğini doğruladığı sentetik DB'de açık güncelleme komutu.
internal static class KapanisSunumVerisi
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope=services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var expected=new[]{"000000001","000000002"}.Concat(Enumerable.Range(900000101,10).Concat(Enumerable.Range(900000201,5)).Concat(Enumerable.Range(900000211,8)).Concat(Enumerable.Range(900000221,5)).Select(x=>x.ToString(System.Globalization.CultureInfo.InvariantCulture))).ToArray();
        var students=await db.Users.AsNoTracking().Where(u=>u.OgrenciNo!=null).ToListAsync();
        if(students.Count!=30 || students.Any(u=>!expected.Contains(u.OgrenciNo!) || u.Email!=$"deneme.{u.OgrenciNo}@selcuk.edu.tr" && u.Email!=$"sunum.{u.OgrenciNo}@selcuk.edu.tr" && !(u.OgrenciNo is "000000001" or "000000002" && u.Email==$"{u.OgrenciNo}@ogr.selcuk.edu.tr"))) throw new InvalidOperationException("Sentetik öğrenci kümesi doğrulanamadı; örnek not dağılımı yapılmadı.");
        var actor=await db.Users.AsNoTracking().Where(u=>(u.UserName=="ilker.ozkan" || u.UserName=="koordinator") && u.AktifMi).Select(u=>u.Id).SingleAsync();
        const string reason="Sentetik sunum: harf ve sayısal not örneklerini tutarlı dağıtma; resmî transkript değildir.";
        var attempts=await db.DersDenemeleri.AsNoTracking().OrderBy(x=>x.ProgramId).ThenBy(x=>x.DonemId).ThenBy(x=>x.Id).ToListAsync();
        var ids=attempts.Select(x=>x.Id).ToArray();
        var revisions=await db.DersDenemeSurumleri.AsNoTracking().Where(x=>ids.Contains(x.DenemeId) && !db.DersDenemeSurumleri.Any(n=>n.DenemeId==x.DenemeId && n.SurumNo>x.SurumNo)).ToDictionaryAsync(x=>x.DenemeId);
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var service=scope.ServiceProvider.GetRequiredService<DersDenemeServisi>();var count=0;
        foreach(var attempt in attempts)
        {
            if(!revisions.TryGetValue(attempt.Id,out var old) || string.IsNullOrWhiteSpace(old.Not) || old.Gerekce==reason || old.OnayDurumu is KayitOnayDurumu.Reddedildi or KayitOnayDurumu.IptalEdildi) continue;
            var letters=new[]{"AA","BA","BB","CB","CC"};var scores=new decimal[]{95,84,77,69,63};
            var index=count%letters.Length;var state=old.Durum;var letter=letters[index];decimal? score=scores[index];
            if(state==DersDenemeDurumu.Kaldi) {letter="FF";score=35;}
            else if(state==DersDenemeDurumu.Muaf) {letter="M";score=null;}
            else if(old.OnayDurumu==KayitOnayDurumu.Onaylandi && state is DersDenemeDurumu.Alindi or DersDenemeDurumu.Planlandi) state=DersDenemeDurumu.Gecti;
            var result=await service.KaydetAsync(actor,new(){ProgramId=attempt.ProgramId,DonemId=attempt.DonemId,DersSecimKalemiId=attempt.DersSecimKalemiId,
                DenemeId=attempt.Id,BeklenenSurum=old.SurumNo,Not=letter,SayisalNot=score,Durum=state,OnayDurumu=old.OnayDurumu,
                GecilenDonemId=state==DersDenemeDurumu.Gecti ? old.GecilenDonemId??attempt.DonemId : null,Gerekce=reason});
            if(result.Sonuc!=DersDenemeSonucu.Basarili) throw new InvalidOperationException("Sentetik not dağılımı geri alındı: "+result.Sonuc);
            count++;
        }
        var curriculum=await db.Mufredatlar.SingleOrDefaultAsync(x=>x.Ad=="Eski Müfredat" && x.BaslangicYili==null);
        if(curriculum is not null) {
            curriculum.BaslangicYili=2018;
            db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),VarlikTuru=nameof(Mufredat),VarlikAnahtari=curriculum.Id.ToString(),Islem="SentetikMufredatBaslangici",YapanKullaniciId=actor,IslemAni=DateTimeOffset.UtcNow,
                OncekiDeger=JsonSerializer.Serialize(new{BaslangicYili=(int?)null}),YeniDeger=JsonSerializer.Serialize(new{BaslangicYili=2018,Kaynak="Kullanıcının sentetik test yılı tercihi; resmî tarih değildir"})});
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();Console.WriteLine($"Sentetik not dağılımı {count} yeni sürümle hazırlandı; eski sürümler, GANO ayarları ve geçmiş değerlendirmeler korundu.");
    }
}

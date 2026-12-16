using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Belgeler;
using CapYandal.Web.Services.DersKaydi;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace CapYandal.Deneme;

// Kullanıcının istediği sentetik arşiv örnekleri. Normal dosya/Defender/Poppler denetimleri atlanmaz.
internal static class SunumBelgeleri
{
    internal static async Task HazirlaAsync(IServiceProvider services,string repo)
    {
        using var scope=services.CreateScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<AppDbContext>();
        var users=sp.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var actor=await db.Users.Where(u=>u.UserName=="ilker.ozkan" || u.UserName=="deneme.koordinator" || u.UserName=="koordinator").Select(u=>u.Id).SingleAsync();
        var current=await db.Donemler.AsNoTracking().SingleAsync(d=>d.IslemDonemiMi);
        var students=await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users.AsNoTracking() on p.OgrenciId equals u.Id
            where u.OgrenciNo != null && string.Compare(u.OgrenciNo,"900000101")>=0 && string.Compare(u.OgrenciNo,"900000110")<=0
            orderby u.OgrenciNo select new{P=p,N=u.OgrenciNo!,Name=u.Ad+" "+u.Soyad,StudentId=u.Id}).ToListAsync();
        if(students.Count!=10)throw new InvalidOperationException("Önce 5 ÇAP ve 5 Yan Dal teslim öğrencisini doğrulayın.");
        var studentPasswords=new Dictionary<string,string>{{"900000102","CapOgrenci!102_2026"},{"900000107","YdpOgrenci!107_2026"}};
        foreach(var item in students.Where(x=>studentPasswords.ContainsKey(x.N)))
        {
            var account=await users.FindByIdAsync(item.StudentId.ToString()) ?? throw new InvalidOperationException("Öğrenci hesabı bulunamadı.");
            if(!await users.HasPasswordAsync(account))
            {
                var added=await users.AddPasswordAsync(account,studentPasswords[item.N]);
                if(!added.Succeeded)throw new InvalidOperationException("Öğrenci test parolası oluşturulamadı.");
            }
            if(!account.EmailConfirmed)
            {
                account.EmailConfirmed=true;
                var updated=await users.UpdateAsync(account);
                if(!updated.Succeeded)throw new InvalidOperationException("Öğrenci test hesabı etkinleştirilemedi.");
            }
        }
        var folder=Path.Combine(repo,"output","pdf","sunum-belgeleri");Directory.CreateDirectory(folder);
        var font=Path.Combine(repo,"Uygulama","CapYandal.Web","wwwroot","fonts","open-sans","OpenSans.ttf");
        var uploads=sp.GetRequiredService<EvrakKayitServisi>();var decisions=sp.GetRequiredService<BelgeIncelemeServisi>();
        var clock=sp.GetRequiredService<AyarlanabilirDenemeSaati>();
        var reader=sp.GetRequiredService<DersListeOkumaServisi>();
        var i=0;
        foreach(var student in students)
        {
            // Her program türündeki yeni kabul öğrencisi ilk yükleme akışını göstermek için boş kalır.
            if(student.N is "900000105" or "900000110") { i++; continue; }
            var periods=new List<(Donem Period,KisiselBelgeTuru Kind)>{(current,KisiselBelgeTuru.ImzaliForm)};
            if(student.P.KabulAkademikYilBaslangici<2026)
            {
                var old=await (from l in db.DersSecimleri.AsNoTracking() join d in db.Donemler.AsNoTracking() on l.DonemId equals d.Id
                    where l.ProgramId==student.P.Id&&l.GecmisAktarimiMi orderby d.AkademikYilBaslangici,d.Yariyil select d).Distinct().ToListAsync();
                periods.AddRange(old.Select(x=>(x,KisiselBelgeTuru.CapYanDalTranskripti)));
            }
            foreach(var (period,kind) in periods)
            {
                var name=$"{(kind==KisiselBelgeTuru.ImzaliForm?"ders-kayit-formu":"transkript")}-{student.N}-{period.AkademikYilBaslangici}-{(int)period.Yariyil}.pdf";
                if(await db.Belgeler.AnyAsync(b=>b.ProgramId==student.P.Id&&b.DosyaAdi==name))continue;
                var lines=new List<string>{"SENTETİK SUNUM BELGESİ - RESMİ BELGE DEĞİLDİR",kind==KisiselBelgeTuru.ImzaliForm?"Ders kayıt formu örneği":"ÇAP / Yan Dal transkript örneği",$"Öğrenci: {student.N} - {student.Name}",$"Program: {(student.P.Tur==OgrenciProgramTuru.Cap?"ÇAP":"Yan Dal")}",$"Ana dal: {student.P.KaynakAnaDal}",$"Dönem: {period.AkademikYilBaslangici}-{period.AkademikYilBaslangici+1} {(period.Yariyil==AkademikYariyil.Guz?"Güz":"Bahar")}","", "Ders kodu / adı                                      Not"};
                db.ChangeTracker.Clear();
                var view=await reader.OkuAsync(actor,false,period.AkademikYilBaslangici+(period.Yariyil==AkademikYariyil.Bahar?1:0),(int)period.Yariyil,default);
                var entry=view?.Listeler.FirstOrDefault(x=>x.ProgramId==student.P.Id);
                if(entry is not null)
                    foreach(var course in entry.Kalemler)
                    {
                        var grade=entry.Denemeler?.FirstOrDefault(g=>g.Kod==course.Kod)?.Not??"Not girilmedi";
                        var label=$"{course.Kod} {course.Ad}";if(label.Length>68)label=label[..65]+"...";
                        lines.Add(label+" | "+grade);
                    }
                if(entry?.Kalemler.Count is null or 0)lines.Add("Bu dönem için henüz gönderilmiş ders listesi bulunmuyor.");
                lines.AddRange(["","Bu dosya yalnız uygulama sunumu için sentetik kayıtlardan üretildi.","Resmî transkript, öğrenci belgesi, onay veya imza yerine kullanılamaz."]);
                var file=Path.Combine(folder,name);CreatePdf(file,font,lines);
                db.ChangeTracker.Clear();
                clock.Ayarla(EvrakTarihi(period,(i%6)+1));
                await using var stream=File.OpenRead(file);
                var form=new FormFile(stream,0,stream.Length,"file",name){Headers=new HeaderDictionary(),ContentType="application/pdf"};
                var result=await uploads.GonderAsync(actor,student.P.Id,period.Id,null,form,kind,null,null);
                if(result.Kod!=EvrakKayitKodu.Basarili)throw new InvalidOperationException($"Belge güvenli yüklemesi tamamlanmadı: {student.N} / {result.Kod}; denetimler değiştirilmedi.");
                if(kind==KisiselBelgeTuru.CapYanDalTranskripti||i%3!=0)
                {
                    db.ChangeTracker.Clear();var document=await db.Belgeler.AsNoTracking().SingleAsync(b=>b.Id==result.BelgeId);
                    var decision=kind==KisiselBelgeTuru.CapYanDalTranskripti||i%3==1?BelgeOnayDurumu.Onaylandi:BelgeOnayDurumu.Reddedildi;
                    clock.Ayarla(EvrakTarihi(period,(i%6)+3));
                    var saved=await decisions.KararVerAsync(actor,new(){ProgramId=student.P.Id,BelgeId=document.Id,Surum=document.RowVersion,Karar=decision,Gerekce=decision==BelgeOnayDurumu.Reddedildi?"Belgenin imzalı ve eksiksiz sürümünü yükleyin.":null});
                    if(saved!=BelgeIncelemeSonucu.Basarili)throw new InvalidOperationException("Belge karar kaydı tamamlanmadı.");
                }
                Console.WriteLine($"Arşiv örneği yüklendi: {student.N} / {period.Ad}");
            }
            i++;
        }
        // Belge isteği ile bağımsız belge yüklemenin farkını tek, okunabilir bir örnekle gösterir.
        var responseStudent=students.Single(x=>x.N=="900000102");
        var requestId=await db.EkBelgeIstekleri.Where(x=>x.ProgramId==responseStudent.P.Id&&x.DonemId==current.Id&&
            x.BelgeTuru==KisiselBelgeTuru.YonetimKuruluYazisi).Select(x=>(Guid?)x.Id).SingleOrDefaultAsync();
        if(requestId is null)
        {
            clock.Ayarla(EvrakTarihi(current,8));
            requestId=Guid.NewGuid();
            var requested=await decisions.IsteAsync(actor,new(){IstekId=requestId.Value,ProgramId=responseStudent.P.Id,DonemId=current.Id,
                Tur=KisiselBelgeTuru.YonetimKuruluYazisi,Metin="Güncel yönetim kurulu kararını yükleyin."});
            if(requested!=BelgeIncelemeSonucu.Basarili)throw new InvalidOperationException("Sentetik belge isteği oluşturulamadı.");
        }
        if(!await db.Belgeler.AnyAsync(x=>x.EkBelgeIstegiId==requestId))
        {
            var responseName=$"belge-istegi-yaniti-{responseStudent.N}-{current.AkademikYilBaslangici}-{(int)current.Yariyil}.pdf";
            var responsePath=Path.Combine(folder,responseName);
            CreatePdf(responsePath,font,["SENTETİK TEST BELGESİ - RESMÎ BELGE DEĞİLDİR","Belge isteği yanıtı",
                $"Öğrenci: {responseStudent.N} - {responseStudent.Name}","Yönetim kurulu kararı örneği","","Bu dosya yalnız uygulama testi için üretilmiştir."]);
            db.ChangeTracker.Clear();
            clock.Ayarla(EvrakTarihi(current,10));
            await using var responseStream=File.OpenRead(responsePath);
            var responseForm=new FormFile(responseStream,0,responseStream.Length,"file",responseName){Headers=new HeaderDictionary(),ContentType="application/pdf"};
            var response=await uploads.GonderAsync(responseStudent.StudentId,responseStudent.P.Id,current.Id,null,responseForm,
                KisiselBelgeTuru.YonetimKuruluYazisi,null,requestId);
            if(response.Kod!=EvrakKayitKodu.Basarili)throw new InvalidOperationException("Sentetik belge isteği yanıtı yüklenemedi: "+response.Kod);
        }
        // Reddedilen belgenin yeni sürümü: aynı test PDF'siyle arşiv zinciri gösterilir.
        var activeIds=students.Where(x=>x.P.AktifMi).Select(x=>(Guid)x.P.Id).ToArray();
        var rejected=await db.Belgeler.AsNoTracking().Where(x=>x.Kapsam==BelgeKapsami.Kisisel&&x.OnayDurumu==BelgeOnayDurumu.Reddedildi&&
            x.ProgramId!=null&&activeIds.Contains(x.ProgramId.Value)).OrderBy(x=>x.YuklemeAni).FirstOrDefaultAsync();
        if(rejected is not null && !await db.Belgeler.AnyAsync(x=>x.KisiselBelgeSerisiId==rejected.KisiselBelgeSerisiId&&x.KisiselSurumNo>1))
        {
            var owner=students.Single(x=>x.P.Id==rejected.ProgramId);
            var rejectedPeriod=await db.Donemler.AsNoTracking().SingleAsync(x=>x.Id==rejected.ArsivDonemId);
            var testName="ornek-duzeltilmis-belge.pdf";var testPath=Path.Combine(folder,testName);
            CreatePdf(testPath,font,["TEST BELGESİ - RESMÎ BELGE DEĞİLDİR","Reddedilen evrak için düzeltilmiş yeni sürüm",$"Öğrenci: {owner.N} - {owner.Name}"]);
            db.ChangeTracker.Clear();clock.Ayarla(EvrakTarihi(rejectedPeriod,12));await using var testStream=File.OpenRead(testPath);
            var testForm=new FormFile(testStream,0,testStream.Length,"file",testName){Headers=new HeaderDictionary(),ContentType="application/pdf"};
            var newer=await uploads.GonderAsync(actor,owner.P.Id,rejected.ArsivDonemId!.Value,null,testForm,
                rejected.KisiselTur!.Value,rejected.KisiselBelgeSerisiId,rejected.EkBelgeIstegiId);
            if(newer.Kod!=EvrakKayitKodu.Basarili)throw new InvalidOperationException("Evrak yeni sürümü oluşturulamadı: "+newer.Kod);
        }
        // Bir istek yanıtlanmış, başka bir istek bekliyor olarak görünür.
        var waitingStudent=students.Single(x=>x.N=="900000103");
        if(!await db.EkBelgeIstekleri.AnyAsync(x=>x.ProgramId==waitingStudent.P.Id&&x.Durum==EkBelgeIstegiDurumu.Bekliyor))
        {
            clock.Ayarla(EvrakTarihi(current,14));
            var waiting=await decisions.IsteAsync(actor,new(){IstekId=Guid.NewGuid(),ProgramId=waitingStudent.P.Id,DonemId=current.Id,
                Tur=KisiselBelgeTuru.YonetimKuruluYazisi,Metin="Güncel imzalı kurul kararını yükleyin."});
            if(waiting!=BelgeIncelemeSonucu.Basarili)throw new InvalidOperationException("Bekleyen evrak isteği oluşturulamadı.");
        }
        clock.Sifirla();
        var startPage=Path.Combine(Environment.GetEnvironmentVariable("CAPYANDAL_CALISMA_KLASORU")!,"BASLANGIC.html");
        var startHtml=await File.ReadAllTextAsync(startPage);
        if(!startHtml.Contains("Hazır öğrenci test hesapları",StringComparison.Ordinal))
        {
            var rows=string.Join("",studentPasswords.Select(x=>$"<tr><td>{x.Key}</td><td>{x.Value}</td></tr>"));
            startHtml=startHtml.Replace("</body>",$"<h2>Hazır öğrenci test hesapları</h2><table border=1 cellpadding=10><tr><th>Öğrenci numarası</th><th>Parola</th></tr>{rows}</table></body>",StringComparison.Ordinal);
            await File.WriteAllTextAsync(startPage,startHtml);
        }
        var calendar=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"2026_2027_Akademik_Takvim_29072026140909.pdf");
        if(!File.Exists(calendar))throw new FileNotFoundException("Kullanıcının paylaştığı takvim bulunamadı.",calendar);
        if(!await db.Belgeler.AnyAsync(b=>b.Kapsam==BelgeKapsami.Genel&&b.DosyaAdi==Path.GetFileName(calendar)))
        {
            db.ChangeTracker.Clear();
            await using var stream=File.OpenRead(calendar);
            var form=new FormFile(stream,0,stream.Length,"file",Path.GetFileName(calendar)){Headers=new HeaderDictionary(),ContentType="application/pdf"};
            var result=await sp.GetRequiredService<GenelBelgeKayitServisi>().KaydetAsync(actor,null,"Akademik takvim",null,form);
            if(result.Kod!=GenelBelgeKayitKodu.Basarili)throw new InvalidOperationException("Akademik takvim yüklenemedi: "+result.Kod);
        }
        Console.WriteLine("Sentetik kişisel arşiv örnekleri ve kullanıcının akademik takvimi hazır. Belge denetimleri devrede.");
    }
    private static DateTimeOffset EvrakTarihi(Donem donem,int gun) => new(
        donem.AkademikYilBaslangici+(donem.Yariyil==AkademikYariyil.Bahar?1:0),
        donem.Yariyil==AkademikYariyil.Guz?10:3,gun,10,0,0,TimeSpan.FromHours(3));
    internal static void CreatePdf(string path,string fontPath,IReadOnlyList<string> lines)
    {
        using var typeface=SKTypeface.FromFile(fontPath);using var font=new SKFont(typeface,10);
        using var paint=new SKPaint {Color=SKColors.Black,IsAntialias=true};
        using var stream=File.Create(path);using var document=SKDocument.CreatePdf(stream);
        for(var start=0;start<lines.Count;start+=34)
        {
            var canvas=document.BeginPage(595,842);canvas.Clear(SKColors.White);
            using var heading=new SKPaint {Color=new SKColor(21,49,101),IsAntialias=true};
            using var title=new SKFont(typeface,14);canvas.DrawText("ÇAP / Yan Dal - Öğrenci Evrakları",40,45,title,heading);
            var y=80f;
            foreach(var line in lines.Skip(start).Take(34)){canvas.DrawText(line,40,y,font,paint);y+=19;}
            canvas.DrawText($"Sayfa {start/34+1}",40,800,font,paint);document.EndPage();
        }
        document.Close();
    }
}

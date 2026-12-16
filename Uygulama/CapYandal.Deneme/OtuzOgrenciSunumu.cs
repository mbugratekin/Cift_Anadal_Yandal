using System.Data;
using System.Globalization;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız sahipliği doğrulanmış kalıcı yerel sunum DB'sinde açık komutla çalışır.
// İş verileri mevcut servislerden geçer; parola, davet veya resmî belge üretilmez.
internal static class OtuzOgrenciSunumu
{
    internal static async Task HazirlaAsync(IServiceProvider services, string repo)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider; var db = sp.GetRequiredService<AppDbContext>();
        var actor = await db.Users.Where(u => u.UserName == "ilker.ozkan" || u.UserName == "deneme.koordinator" || u.UserName == "koordinator").Select(u => u.Id).SingleAsync();
        var current = await db.Donemler.AsNoTracking().SingleAsync(d => d.IslemDonemiMi);
        Require(current.AkademikYilBaslangici == 2026 && current.Yariyil == AkademikYariyil.Guz, "İşlem dönemi 2026 Güz olmalı");
        var templates = await (from t in db.DersSablonlari.AsNoTracking() join m in db.Mufredatlar.AsNoTracking() on t.MufredatId equals m.Id
            where m.Ad != "Taslak/Deneme Müfredatı" && m.Ad != "Test Müfredatı" && m.EtkinMi && t.EtkinMi select new { T=t, m.BaslangicYili }).ToListAsync();
        Guid UygunMufredat(OgrenciProgramTuru tur,string? kaynak,int kabulYili)
        {
            var grup=templates.Where(x=>x.T.Tur==tur&&x.T.KaynakAnaDal==kaynak).ToArray();
            var uygun=grup.Where(x=>x.BaslangicYili<=kabulYili).OrderByDescending(x=>x.BaslangicYili).ThenByDescending(x=>x.T.MufredatNo).FirstOrDefault();
            return (uygun??grup.OrderBy(x=>x.BaslangicYili).ThenBy(x=>x.T.MufredatNo).First()).T.Id;
        }
        var numbers = new[] { "000000001", "000000002" }.Concat(Enumerable.Range(900000101,10).Select(x=>x.ToString(CultureInfo.InvariantCulture)))
            .Concat(Enumerable.Range(900000201,5).Select(x=>x.ToString(CultureInfo.InvariantCulture)))
            .Concat(Enumerable.Range(900000211,8).Select(x=>x.ToString(CultureInfo.InvariantCulture)))
            .Concat(Enumerable.Range(900000221,5).Select(x=>x.ToString(CultureInfo.InvariantCulture))).ToHashSet();
        var existing = await db.Users.AsNoTracking().Where(u=>u.OgrenciNo!=null).Select(u=>u.OgrenciNo!).ToListAsync();
        Require(existing.All(numbers.Contains), "Beklenmeyen öğrenci var; kayıtlar değiştirilmedi");
        var report = new List<string> { "# Sunum öğrenci dağılımı", "", "Yalnız sentetik kayıtlar; resmî karar, transkript veya kurum doğrulaması değildir. Eski kayıtlar silinmedi. Yeni hesaplara otomatik davet gönderilmedi. Mevcut parolalar değişmedi.", "" };
        string[] first = ["Aslı","Kerem","Zeynep","Oğuz","Melis","Emre","Sude","Kaan","Ceren","Yusuf","İrem","Berk","Nazlı","Alp","Ada","Utku","Dila","Can"];
        string[] last = ["Yalçın","Akın","Güneş","Erdem","Kılıç","Öztürk","Bulut","Yücel","Acar","Çetin","Kurt","Avcı","Ekinci","Esen","Tekin","Taş","Gür","Özer"];
        var newNumbers = Enumerable.Range(900000201,5).Concat(Enumerable.Range(900000211,8)).Concat(Enumerable.Range(900000221,5)).ToArray();
        var finishingNumbers=new HashSet<string>{"900000203","900000204","900000215","900000216","900000224","900000225"};
        for(var i=0;i<newNumbers.Length;i++)
        {
            var number = newNumbers[i].ToString(CultureInfo.InvariantCulture);
            if(existing.Contains(number)) continue;
            var kind = i < 13 ? OgrenciProgramTuru.Cap : OgrenciProgramTuru.YanDal;
            var source = i < 5 ? "Elektrik-Elektronik Mühendisliği" : i < 13 ? "Makine Mühendisliği" : i%2==0 ? "Matematik" : "İstatistik";
            var kabulYili=finishingNumbers.Contains(number)?kind==OgrenciProgramTuru.Cap?2022:2024:2024+i%2;
            var kayitYili=Math.Max(2024,kabulYili);
            var curriculumSource=kind==OgrenciProgramTuru.Cap?source:null;
            db.ChangeTracker.Clear();
            Require(await sp.GetRequiredService<OgrenciKayitServisi>().EkleAsync(actor,new() {
                OgrenciNo=number,Ad=first[i],Soyad=last[i],KurumsalEposta=$"sunum.{number}@selcuk.edu.tr",Tur=kind,KaynakAnaDal=source,
                MufredatSablonId=UygunMufredat(kind,curriculumSource,kayitYili),KabulAkademikYilBaslangici=kayitYili,KabulYariyili=AkademikYariyil.Guz
            }) == OgrenciKayitSonucu.Basarili,"Öğrenci ekleme "+number);
        }

        // Kullanıcının açık istediği sentetik kabul yılı düzeltmeleri; eski/yeni audit ile korunur.
        var firstYear = new HashSet<string> { "000000001","900000102","900000104","900000108","900000110" };
        db.ChangeTracker.Clear();
        await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            var staff = await db.Users.SingleAsync(u=>u.Id==actor);
            if(staff.Ad != "Koordinatör" || staff.Soyad != "")
            {
                var before=new {staff.Ad,staff.Soyad}; staff.Ad="Koordinatör";staff.Soyad="";
                Audit(db,actor,nameof(UygulamaKullanicisi),staff.Id,"SunumGorunenAdDuzelt",before,new {staff.Ad,staff.Soyad});
            }
            var rows=await (from p in db.OgrenciProgramlari join u in db.Users on p.OgrenciId equals u.Id select new {P=p,N=u.OgrenciNo!}).ToListAsync();
            foreach(var row in rows.Where(x=>!firstYear.Contains(x.N) && (x.P.KabulAkademikYilBaslangici==2026 || x.N=="900000225"&&x.P.KabulAkademikYilBaslangici==2025)))
            {
                var p=row.P;var before=new {p.KabulAkademikYilBaslangici,p.KabulYariyili,p.BaslangicTarihi};
                var correctedYear=row.N=="900000225"?2024:2025;
                p.KabulAkademikYilBaslangici=correctedYear;p.KabulYariyili=AkademikYariyil.Guz;p.BaslangicTarihi=new(correctedYear,9,1);p.DegisiklikAni=DateTimeOffset.UtcNow;
                Audit(db,actor,nameof(OgrenciProgrami),p.Id,"SentetikKabulDonemiDuzelt",before,new {p.KabulAkademikYilBaslangici,p.KabulYariyili,p.BaslangicTarihi,Gerekce="Kullanıcının eski dönemlerden devam eden öğrenci sunumu isteği"});
            }
            foreach(var row in rows.Where(x=>x.N is "900000101" or "900000106"))
            {
                var p=row.P;if(p.KabulAkademikYilBaslangici==2024)continue;
                var before=new {p.KabulAkademikYilBaslangici,p.KabulYariyili,p.BaslangicTarihi};
                p.KabulAkademikYilBaslangici=2024;p.KabulYariyili=AkademikYariyil.Guz;p.BaslangicTarihi=new(2024,9,1);p.DegisiklikAni=DateTimeOffset.UtcNow;
                Audit(db,actor,nameof(OgrenciProgrami),p.Id,"SunumPasifKabulDonemi",before,new {p.KabulAkademikYilBaslangici,p.KabulYariyili,p.BaslangicTarihi});
            }
            foreach(var row in rows.Where(x=>x.N is "900000203" or "900000204" or "900000215" or "900000216"))
            {
                var p=row.P;if(p.KabulAkademikYilBaslangici==2022)continue;
                var before=new {p.KabulAkademikYilBaslangici,p.KabulYariyili,p.BaslangicTarihi};
                p.KabulAkademikYilBaslangici=2022;p.KabulYariyili=AkademikYariyil.Guz;p.BaslangicTarihi=new(2022,9,1);p.DegisiklikAni=DateTimeOffset.UtcNow;
                Audit(db,actor,nameof(OgrenciProgrami),p.Id,"SunumTarihselKabulDonemi",before,new {p.KabulAkademikYilBaslangici,p.KabulYariyili,p.BaslangicTarihi});
            }
            await db.SaveChangesAsync();await tx.CommitAsync();
        }
        db.ChangeTracker.Clear();
        var programs = await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users.AsNoTracking() on p.OgrenciId equals u.Id
            orderby u.OgrenciNo select new {P=p,N=u.OgrenciNo!,u.Ad,u.Soyad}).ToListAsync();

        // Her grupta bir fotoğrafsız hesap; onaylı fotoğrafların üzerine yazılmaz.
        var noPhoto=new HashSet<string>{"000000002","900000104","900000106"};
        await using(var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            for(var i=0;i<programs.Count;i++)
            {
                var row=programs[i];if(noPhoto.Contains(row.N)||await db.KullaniciFotograflari.AnyAsync(f=>f.KullaniciId==row.P.OgrenciId))continue;
                var portrait=SentetikPortreEslesmesi.Portre(row.N,row.Ad,row.Soyad) ?? i%6+1;
                var file=Path.Combine(repo,"Gelistirme","TestVarliklari","2026-10-16-Portreler",$"portre-{portrait}.png");
                var bytes=ProfilFotografi.Hazirla(await File.ReadAllBytesAsync(file),Path.GetFileName(file),"image/png");
                db.KullaniciFotograflari.Add(new(){KullaniciId=row.P.OgrenciId,JpegIcerik=bytes,OnayAni=DateTimeOffset.UtcNow});
                Audit(db,actor,nameof(KullaniciFotografi),row.P.OgrenciId,"SentetikSunumFotografiHazirla",null,new {Kaynak="Mevcut sentetik portre varlıkları",BoyutBayt=bytes.Length});
            }
            await db.SaveChangesAsync();await tx.CommitAsync();
        }
        // Eski öğrenciler için birbirini izleyen geçmiş GANO'lar önce kaydedilir.
        var gano=sp.GetRequiredService<GanoKayitServisi>();
        foreach(var row in programs.Where(x=>!firstYear.Contains(x.N)))
        {
            var mode=finishingNumbers.Contains(row.N)?0:int.Parse(row.N[^2..],CultureInfo.InvariantCulture)%4;
            if(!await db.GanoKontrolKayitlari.AnyAsync(g=>g.ProgramId==row.P.Id))
            {
                var year=row.P.KabulAkademikYilBaslangici!.Value;
                var historicalTerms=Enumerable.Range(year,2026-year).SelectMany(y=>new[]{$"{y} Güz",$"{y+1} Bahar"});
                foreach(var term in historicalTerms)
                {
                    db.ChangeTracker.Clear();
                    Require(await gano.KaydetAsync(actor,new(){ProgramId=row.P.Id,Donem=term,AnaDalGano=mode==2?"2.40":"3.20",ProgramGano=mode==2&&row.P.Tur==OgrenciProgramTuru.YanDal?"1.80":"3.10",AnaDalKaynak="Sunum senaryosu için sentetik geçmiş transkript verisi"})==GanoKayitSonucu.Basarili,"Geçmiş GANO "+row.N);
                }
            }
            if(!await db.GanoKontrolKayitlari.AnyAsync(g=>g.ProgramId==row.P.Id&&g.DonemId==current.Id))
            {
                db.ChangeTracker.Clear();
                var main=mode==2?"2.20":mode==1&&row.P.Tur==OgrenciProgramTuru.Cap?"2.60":"3.20";
                Require(await gano.KaydetAsync(actor,new(){ProgramId=row.P.Id,Donem="2026 Güz",AnaDalGano=main,ProgramGano=mode==2&&row.P.Tur==OgrenciProgramTuru.YanDal?"1.80":"3.10",AnaDalKaynak="Sunum senaryosu için sentetik dönem transkripti"})==GanoKayitSonucu.Basarili,"Güncel GANO "+row.N);
            }
        }

        var transfer=sp.GetRequiredService<GecmisDersAktarimServisi>();
        foreach(var row in programs.Where(x=>!firstYear.Contains(x.N)))
        {
            db.ChangeTracker.Clear();
            if(!finishingNumbers.Contains(row.N)&&await db.DersSecimleri.AnyAsync(l=>l.ProgramId==row.P.Id&&l.GecmisAktarimiMi))
            {report.Add($"- {row.N} {row.Ad} {row.Soyad}: mevcut geçmiş listeler korundu.");continue;}
            var options=await transfer.SeceneklerAsync(actor,row.P.Id,default);
            Require(options is not null,"Geçmiş seçenekleri "+row.N);
            var period=options!.Donemler.OrderBy(x=>x.Ad,StringComparer.Ordinal).FirstOrDefault();
            if(period is null) {report.Add($"- {row.N} {row.Ad} {row.Soyad}: mevcut dönem listeleri korundu.");continue;}
            // Tamamlama örnekleri için yalnız atanmış havuzun zorunlu dersleri ve protokol seçmeli yükü.
            var finishing=finishingNumbers.Contains(row.N);
            var full=await db.SablonDersleri.AsNoTracking().Where(c=>c.SablonId==row.P.MufredatSablonId&&c.EtkinMi).OrderBy(c=>c.Kod).ToListAsync();
            var chosen=finishing ? full.Where(c=>c.Tur!=DersTuru.Teknik).Concat(full.Where(c=>c.Tur==DersTuru.Teknik)
                .GroupBy(c=>c.MufredatYariyili).SelectMany(g=>g.Take(g.Key==7&&row.P.KaynakAnaDal=="Elektrik-Elektronik Mühendisliği"?2:3))).ToList() : full.Take(8).ToList();
            var importedIds=await (from l in db.DersSecimleri.AsNoTracking() join k in db.DersSecimKalemleri.AsNoTracking() on l.Id equals k.ListeId where l.ProgramId==row.P.Id&&l.GecmisAktarimiMi select k.DersId).ToListAsync();
            chosen=chosen.Where(c=>!importedIds.Contains(c.DersId)).ToList();
            foreach(var group in chosen.GroupBy(c=>finishing?c.MufredatYariyili:1))
            {
            var academicYear=row.P.KabulAkademikYilBaslangici!.Value+(group.Key-1)/2;
            var semester=group.Key%2==1?AkademikYariyil.Guz:AkademikYariyil.Bahar;
            var target=await db.Donemler.AsNoTracking().SingleAsync(d=>d.AkademikYilBaslangici==academicYear&&d.Yariyil==semester);
            period=options.Donemler.FirstOrDefault(p=>p.Id==target.Id)??options.Donemler.OrderBy(p=>p.Ad,StringComparer.Ordinal).First();
            var model=new GecmisDersAktarimModeli {ProgramId=row.P.Id,DonemId=period.Id,ProgramSurum=options.ProgramSurum,DonemSurum=period.Surum,SablonSurum=options.SablonSurum,
                Gerekce="Kullanıcının istediği kalıcı sentetik geçmiş ders/not sunumu; resmî transkript değildir.",
                Satirlar=group.Select((c,i)=>new GecmisDersSatiri {DersId=c.DersId,Not=finishing||i%3!=0?"AA":"FF",SayisalNot=finishing||i%3!=0?95:35,Durum=finishing||i%3!=0?DersDenemeDurumu.Gecti:DersDenemeDurumu.Kaldi,GecilenDonemId=finishing||i%3!=0?period.Id:null}).ToList()};
            db.ChangeTracker.Clear();
            Require((await transfer.AktarAsync(actor,model,default)).Sonuc==DersDenemeSonucu.Basarili,"Geçmiş ders aktarımı "+row.N);
            report.Add($"- {row.N} {row.Ad} {row.Soyad}: {period.Ad}, {group.Count()} ders; {(finishing?"tamamlama incelemesi":"başarılı/başarısız ders karışımı")}.");
            db.ChangeTracker.Clear();options=(await transfer.SeceneklerAsync(actor,row.P.Id,default))!;
            }
        }
        // Otomatik akademik karar değil: kullanıcı tarafından istenmiş sentetik sonuç örnekleri.
        foreach(var (number,decision) in new[]{("900000204",ProgramKararTuru.Mezuniyet),("900000215",ProgramKararTuru.Mezuniyet),("900000224",ProgramKararTuru.Sertifika),("900000101",ProgramKararTuru.KayitKapatma),("900000106",ProgramKararTuru.KayitKapatma),("900000202",ProgramKararTuru.KayitKapatma),("900000214",ProgramKararTuru.KayitKapatma)})
        {
            db.ChangeTracker.Clear();var row=programs.Single(x=>x.N==number);var p=await db.OgrenciProgramlari.AsNoTracking().SingleAsync(p=>p.Id==row.P.Id);
            if(p.SonKarar==decision)continue;
            Require(await sp.GetRequiredService<ProgramKararServisi>().KaydetAsync(actor,new(){ProgramId=p.Id,Surum=p.RowVersion,Karar=decision,Gerekce=number is "900000101" or "900000106" ? "Öğrencinin kendi isteğiyle feragat dilekçesi." : "Kullanıcının istediği sentetik sunum kararı; kurum tarafından verilmiş gerçek karar değildir."})==ProgramKararSonucu.Basarili,"Sunum kararı "+number);
        }
        foreach(var row in programs)
        {
            db.ChangeTracker.Clear();
            Require((await sp.GetRequiredService<SayisalKosulServisi>().KontrolAsync(actor,row.P.Id,current.Id,default)).Durum==200,"Sayısal kontrol "+row.N);
        }
        // Önceden hazırlanmış harf notlarının sayısal karşılıklarını da görünür kıl.
        await db.DersDenemeSurumleri.Where(x=>x.SayisalNot==null&&x.Durum!=DersDenemeDurumu.Muaf&&x.Not=="AA").ExecuteUpdateAsync(x=>x.SetProperty(y=>y.SayisalNot,95));
        await db.DersDenemeSurumleri.Where(x=>x.SayisalNot==null&&x.Durum!=DersDenemeDurumu.Muaf&&x.Not=="BA").ExecuteUpdateAsync(x=>x.SetProperty(y=>y.SayisalNot,85));
        await db.DersDenemeSurumleri.Where(x=>x.SayisalNot==null&&x.Durum!=DersDenemeDurumu.Muaf&&x.Not=="BB").ExecuteUpdateAsync(x=>x.SetProperty(y=>y.SayisalNot,77));
        await db.DersDenemeSurumleri.Where(x=>x.SayisalNot==null&&x.Durum!=DersDenemeDurumu.Muaf&&x.Not=="CB").ExecuteUpdateAsync(x=>x.SetProperty(y=>y.SayisalNot,69));
        await db.DersDenemeSurumleri.Where(x=>x.SayisalNot==null&&x.Durum!=DersDenemeDurumu.Muaf&&x.Not=="CC").ExecuteUpdateAsync(x=>x.SetProperty(y=>y.SayisalNot,60));
        await db.DersDenemeSurumleri.Where(x=>x.SayisalNot==null&&x.Durum!=DersDenemeDurumu.Muaf&&(x.Not=="FF"||x.Not=="F"||x.Not=="FD")).ExecuteUpdateAsync(x=>x.SetProperty(y=>y.SayisalNot,35));
        db.ChangeTracker.Clear();
        var final=await db.OgrenciProgramlari.AsNoTracking().ToListAsync();
        Require(final.Count>=28 && final.Count(p=>p.Tur==OgrenciProgramTuru.YanDal)>=10 && final.Count(p=>p.Tur==OgrenciProgramTuru.Cap&&p.KaynakAnaDal=="Elektrik-Elektronik Mühendisliği")>=8 && final.Count(p=>p.Tur==OgrenciProgramTuru.Cap&&p.KaynakAnaDal=="Makine Mühendisliği")>=10,"sunum öğrenci dağılımı");
        Require(await db.KullaniciFotograflari.CountAsync()==27,"27 fotoğraf");
        report.AddRange(["","2026 kabulü: her grupta 2; diğerleri 2022/2024/2025. Fotoğrafsız: 000000002, 900000104, 900000106. Fotoğraflar mevcut altı sentetik portreden kullanılır; her biri benzersiz portre değildir.","Tamamlama incelemesine açık: 900000203 / 900000216 / 900000225. Kararı verilmiş: 900000204 ve 900000215 mezuniyet, 900000224 sertifika. Bunlar resmî kurum kararı değildir; ana dal mezuniyetinin otomatik doğrulandığı iddia edilmez."]);
        await File.WriteAllLinesAsync(Path.Combine(repo,"output","yerel-deneme","SUNUM_30_OGRENCI.md"),report);
        Console.WriteLine("Sunum öğrenci dağılımı ve 27 fotoğraf doğrulandı. Otomatik davet gönderilmedi.");
    }
    private static void Require(bool value,string step){if(!value)throw new InvalidOperationException("Sunum hazırlığı durdu: "+step);}
    private static void Audit(AppDbContext db,Guid actor,string type,Guid id,string action,object? before,object after)=>db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),YapanKullaniciId=actor,VarlikTuru=type,VarlikAnahtari=id.ToString(),Islem=action,IslemAni=DateTimeOffset.UtcNow,OncekiDeger=before is null?null:JsonSerializer.Serialize(before),YeniDeger=JsonSerializer.Serialize(after)});
}

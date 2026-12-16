using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Belgeler;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Başlatıcının sahiplik/kilit/SQL yedeği ve izole/SMTP kapalı denetiminden sonra çalışır.
// Kayıtlar üretim servislerinden geçer; eski belge/not/karar silinmez, yeniden çalıştırma çoğaltmaz.
internal static class KullaniciTestiSunumu
{
    internal static async Task HazirlaAsync(IServiceProvider services,string repo,string root)
    {
        using var scope=services.CreateScope(); var sp=scope.ServiceProvider;
        var db=sp.GetRequiredService<AppDbContext>();
        var users=sp.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var uploads=sp.GetRequiredService<EvrakKayitServisi>(); var decisions=sp.GetRequiredService<BelgeIncelemeServisi>();
        var actor=await db.Users.Where(u=>u.UserName=="koordinator"||u.UserName=="deneme.koordinator"||u.UserName=="ilker.ozkan").Select(u=>u.Id).SingleAsync();
        var students=await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users.AsNoTracking() on p.OgrenciId equals u.Id
            where u.OgrenciNo!=null orderby u.OgrenciNo select new{P=p,U=u}).ToListAsync();
        static bool Allowed(string? number)=>int.TryParse(number,out var n) &&
            (n is >=900000101 and <=900000110 or >=900000201 and <=900000205 or >=900000211 and <=900000218 or >=900000221 and <=900000225);
        if(students.Count!=28 || students.Any(x=>!Allowed(x.U.OgrenciNo))) throw new InvalidOperationException("28 izinli sentetik öğrenci doğrulanamadı.");
        var current=await db.Donemler.AsNoTracking().SingleAsync(x=>x.IslemDonemiMi);
        var folder=Path.Combine(root,"kullanici-testi-pdf");Directory.CreateDirectory(folder);
        var font=Path.Combine(repo,"Uygulama","CapYandal.Web","wwwroot","fonts","open-sans","OpenSans.ttf");
        var guide=new StringBuilder("# Sentetik kullanıcı testi senaryoları\n\nGerçek belge/idari karar değildir. Ana DB değişmedi. Dosyalar gerçek Poppler ve Defender denetiminden, işlemler üretim servislerinden geçirilir. Her öğrenci için uygun senaryo dağıtılır; tek öğrencide çelişkili bütün durumlar oluşturulmaz. Bu çalışma 28 ayrı tarayıcı giriş testi değildir.\n\n| Öğrenci | Program durumu | Belge senaryosu | Ders/not/GANO örneği |\n|---|---|---|---|\n");
        var completed=0;
        foreach(var item in students)
        {
            var p=item.P;var u=item.U;var number=u.OgrenciNo!;
            db.ChangeTracker.Clear();
            // Yalnız henüz parolası bulunmayan sentetik aktif hesap için ilk parola hazırlanır.
            // Mevcut parolalar sıfırlanmaz. Değerler yalnız yerel giriş dosyasında tutulur.
            if(p.AktifMi && u.PasswordHash is null)
            {
                var account=await users.FindByIdAsync(u.Id.ToString()) ?? throw new InvalidOperationException("Hesap yok.");
                var password="Aa1!"+Convert.ToHexString(RandomNumberGenerator.GetBytes(18));
                var entryPath=Path.Combine(root,"KULLANICI_TESTI_GIRISLERI.html");
                if(!File.Exists(entryPath))await File.WriteAllTextAsync(entryPath,"<!doctype html><html lang=\"tr\"><meta charset=\"utf-8\"><title>Yerel sentetik test hesapları</title><h1>Yerel sentetik test hesapları</h1><p>Yalnız izole kopya. Mevcut parolalar korunmuştur; bu liste sadece ilk parolası şimdi hazırlanan hesapları içerir.</p><table border=\"1\" cellpadding=\"8\"><tr><th>Öğrenci numarası</th><th>İlk test parolası</th></tr>");
                var entry=$"<tr><td>{number}</td><td>{System.Net.WebUtility.HtmlEncode(password)}</td></tr>\n";
                await File.AppendAllTextAsync(entryPath,entry);
                if(!(await users.AddPasswordAsync(account,password)).Succeeded)throw new InvalidOperationException("Sentetik ilk parola hazırlanamadı.");
                db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),VarlikTuru="UygulamaKullanicisi",VarlikAnahtari=u.Id.ToString(),YapanKullaniciId=actor,IslemAni=DateTimeOffset.UtcNow,
                    Islem="SentetikTestIlkParola",OncekiDeger="{\"ParolaVardi\":false}",YeniDeger="{\"ParolaVardi\":true,\"Sentetik\":true}"});
                await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            }
            // İzole, sentetik hesaptaki e-posta onayı; parola/rol değiştirilmez, gerçek posta gitmez.
            if(p.AktifMi && !u.EmailConfirmed)
            {
                var account=await users.FindByIdAsync(u.Id.ToString()) ?? throw new InvalidOperationException("Hesap yok.");
                account.EmailConfirmed=true;
                if(!(await users.UpdateAsync(account)).Succeeded)throw new InvalidOperationException("Sentetik hesap doğrulanamadı.");
                db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),VarlikTuru="UygulamaKullanicisi",VarlikAnahtari=u.Id.ToString(),YapanKullaniciId=actor,IslemAni=DateTimeOffset.UtcNow,
                    Islem="SentetikTestEpostaOnayi",OncekiDeger="{\"EpostaOnayli\":false}",YeniDeger="{\"EpostaOnayli\":true,\"Sentetik\":true}"});
                await db.SaveChangesAsync(); db.ChangeTracker.Clear();
            }
            var frozen=await db.ProgramDonemIzinleri.AnyAsync(x=>x.ProgramId==p.Id && x.IptalAni==null && x.Baslangic<=current.AkademikYilBaslangici*2+(int)current.Yariyil-1 && x.Bitis>=current.AkademikYilBaslangici*2+(int)current.Yariyil-1);
            var past=await (from d in db.DersDenemeleri join period in db.Donemler on d.DonemId equals period.Id where d.ProgramId==p.Id && !period.IslemDonemiMi
                orderby period.AkademikYilBaslangici descending,period.Yariyil descending select period).FirstOrDefaultAsync();
            async Task<Guid> Upload(Donem period,KisiselBelgeTuru type,string suffix,Guid who,Guid? series=null,Guid? request=null)
            {
                var name=$"kullanici-testi-{number}-{suffix}.pdf";
                var exists=await db.Belgeler.AsNoTracking().SingleOrDefaultAsync(x=>x.ProgramId==p.Id && x.DosyaAdi==name);
                if(exists is not null) return exists.Id;
                var lines=new List<string>{"SENTETIK KULLANICI TESTI - RESMI BELGE DEGILDIR",$"Ogrenci: {u.Ad} {u.Soyad} / {number}",$"Program: {p.Tur} / {p.KaynakAnaDal}",$"Donem: {period.AkademikYilBaslangici}-{period.AkademikYilBaslangici+1} {period.Yariyil}",$"Belge: {BelgeArsivKurali.TurAdi(type)}",$"Senaryo: {suffix}"};
                if(type==KisiselBelgeTuru.CapYanDalTranskripti)
                {
                    var grades=await (from d in db.DersDenemeleri join k in db.DersSecimKalemleri on d.DersSecimKalemiId equals k.Id join v in db.DersDenemeSurumleri on d.Id equals v.DenemeId
                        where d.ProgramId==p.Id && d.DonemId==period.Id && !db.DersDenemeSurumleri.Any(n=>n.DenemeId==d.Id && n.SurumNo>v.SurumNo)
                        orderby k.DersKoduKopyasi select new{k.DersKoduKopyasi,k.DersAdiKopyasi,v.Not,v.SayisalNot,v.Durum,v.OnayDurumu}).ToListAsync();
                    lines.AddRange(grades.Select(g=>$"{g.DersKoduKopyasi} {g.DersAdiKopyasi} | {g.Not??"-"} {g.SayisalNot} | {g.Durum} | {g.OnayDurumu}"));
                }
                lines.Add("Yalniz yerel sentetik test icindir; gercek belge veya imza yerine kullanilamaz.");
                var file=Path.Combine(folder,name);SunumBelgeleri.CreatePdf(file,font,lines);
                db.ChangeTracker.Clear();await using var stream=File.OpenRead(file);
                var form=new FormFile(stream,0,stream.Length,"file",name){Headers=new HeaderDictionary(),ContentType="application/pdf"};
                var result=await uploads.GonderAsync(who,p.Id,period.Id,null,form,type,series,request,yenilemeGerekcesi:series is null?null:"Sentetik test: reddedilen eksik belgenin tam sürümü.");
                if(result.Kod!=EvrakKayitKodu.Basarili)throw new InvalidOperationException(number+" / "+suffix+" / "+result.Kod);
                return result.BelgeId!.Value;
            }
            async Task Decide(Guid documentId,BelgeOnayDurumu state)
            {
                db.ChangeTracker.Clear();var document=await db.Belgeler.AsNoTracking().SingleAsync(x=>x.Id==documentId);
                if(document.OnayDurumu==state)return;
                var result=await decisions.KararVerAsync(actor,new(){ProgramId=p.Id,BelgeId=documentId,Surum=document.RowVersion,Karar=state,
                    Gerekce=state==BelgeOnayDurumu.Reddedildi?"Sentetik test: imza/ek sayfa eksik, tam sürümü yükleyin.":"Sentetik kullanıcı testi belge incelemesi; gerçek idari onay değildir."});
                if(result!=BelgeIncelemeSonucu.Basarili)throw new InvalidOperationException(number+" / karar / "+result);
            }
            // Notu bulunan eski döneme ait en az bir transkript: içerik mevcut son notlardan üretilir.
            if(past is not null && !await db.Belgeler.AnyAsync(x=>x.ProgramId==p.Id && x.ArsivDonemId==past.Id && x.KisiselTur==KisiselBelgeTuru.CapYanDalTranskripti))
            {
                var id=await Upload(past,KisiselBelgeTuru.CapYanDalTranskripti,"gecmis-transkript",actor);await Decide(id,BelgeOnayDurumu.Onaylandi);
            }
            string scenario;
            if(!p.AktifMi || frozen)
            {
                var period=frozen?current:past??current;
                var id=await Upload(period,KisiselBelgeTuru.YonetimKuruluYazisi,frozen?"dondurma-dayanagi":"program-karari-arsivi",actor);
                await Decide(id,BelgeOnayDurumu.Onaylandi);
                scenario=frozen?"Dondurma dayanağı onaylı; öğrenci ders kaydı yok":"Tamamlanmış/pasif program arşivi; yeni öğrenci işlemi yok";
            }
            else
            {
                var kind=completed%6;
                if(kind>=4)
                {
                    var key=SHA256.HashData(Encoding.UTF8.GetBytes($"kullanici-testi:{number}:{current.Id}:istek"));var requestId=new Guid(key[..16]);
                    if(!await db.EkBelgeIstekleri.AnyAsync(x=>x.Id==requestId))
                    {
                        db.ChangeTracker.Clear();
                        var result=await decisions.IsteAsync(actor,new(){IstekId=requestId,ProgramId=p.Id,DonemId=current.Id,Tur=KisiselBelgeTuru.Diger,
                            Metin="Sentetik kullanıcı testi: programınızla ilgili açıklayıcı belgeyi yükleyin."});
                        if(result!=BelgeIncelemeSonucu.Basarili)throw new InvalidOperationException(number+" / istek / "+result);
                    }
                    if(kind==5)await Upload(current,KisiselBelgeTuru.Diger,"istek-yaniti",u.Id,request:requestId);
                    scenario=kind==4?"Belge isteği bekliyor; öğrenci yanıtı henüz yok":"Öğrenci istek yanıtını yükledi; koordinatör incelemesi bekliyor";
                }
                else
                {
                    var id=await Upload(current,KisiselBelgeTuru.Diger,"ogrenci-belgesi-v1",u.Id);
                    if(kind==1)await Decide(id,BelgeOnayDurumu.Onaylandi);
                    if(kind is 2 or 3)await Decide(id,BelgeOnayDurumu.Reddedildi);
                    if(kind==3)
                    {
                        var series=await db.Belgeler.Where(x=>x.Id==id).Select(x=>x.KisiselBelgeSerisiId).SingleAsync();
                        var replacement=await Upload(current,KisiselBelgeTuru.Diger,"ogrenci-belgesi-v2",u.Id,series);
                        await Decide(replacement,BelgeOnayDurumu.Onaylandi);
                    }
                    scenario=kind switch{0=>"Öğrenci yükledi; onay bekliyor",1=>"Koordinatör onayladı; öğrenci kilidi var",2=>"Gerekçeli ret; öğrenci yeni sürüm yükleyebilir",_=>"Ret → öğrenci yeni sürüm → onay; eski sürüm görünür"};
                }
            }
            var note=number switch{"900000102"=>"Tekrar incelenen not", "900000103"=>"Reddedilmiş not", "900000104"=>"Muaf ders", "900000105"=>"Mazeretli ders kaydı", "900000110"=>"Kayıt dondurma",_=>p.SonKarar?.ToString()??"Mevcut dönem/not/GANO geçmişi"};
            guide.AppendLine($"| {number} | {(p.AktifMi?frozen?"Dondurulmuş":"Aktif":"Pasif")} | {scenario} | {note} |");
            completed++;Console.WriteLine($"{completed}/28 {number}: {scenario}");
        }
        var browserPdf=Path.Combine(folder,"kullanici-testi-900000108-tarayici-tam-surum.pdf");
        if(!File.Exists(browserPdf))SunumBelgeleri.CreatePdf(browserPdf,font,["SENTETIK UCTAN UCA TEST - RESMI BELGE DEGILDIR","Selin Arslan / 900000108","2026-2027 Guz - Diger belge","Bu surum, onceki dosyanin eksik eklerini tamamlama senaryosudur.","Ek 1: aciklayici ogrenci beyaninin sentetik ornegi.","Ek 2: koordinatore sunulan ek sayfanin sentetik ornegi.","Gercek imza/onay taklidi yapilmaz; yalniz surum ve karar akisi test edilir."]);
        guide.AppendLine("\nTüm dosya senaryoları gerçek güvenlik denetiminden geçmiştir. Gerçek SMTP kapalıdır. Mevcut öğrenci parolaları ve rolleri değiştirilmedi. Parolası olmayan aktif test hesapları için rastgele ilk parola yalnız KULLANICI_TESTI_GIRISLERI.html yerel dosyasındadır; konsola/geçmişe yazılmaz.\n");
        await File.WriteAllTextAsync(Path.Combine(root,"KULLANICI_TESTI_SENARYOLARI.md"),guide.ToString());
        Console.WriteLine("28 öğrenci için senaryo matrisi hazır; mevcut ders/not/GANO/karar geçmişleri korundu.");
    }
}

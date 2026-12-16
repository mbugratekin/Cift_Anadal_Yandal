using System.Globalization;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.DersKaydi;
using CapYandal.Web.Services.Dersler;
using CapYandal.Web.Services.Gano;
using CapYandal.Web.Services.Ogrenci;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız sahipliği doğrulanmış yerel ortamda, açık komutla çalışır. Web endpoint'i değildir.
internal static class IncelemeSenaryolari
{
    public static async Task HazirlaAsync(IServiceProvider services, string root)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider; var db = sp.GetRequiredService<AppDbContext>();
        var actor = await db.Users.AsNoTracking().Where(x => x.UserName == "ilker.ozkan" || x.UserName == "deneme.koordinator" || x.UserName == "koordinator").Select(x => x.Id).SingleAsync();
        var period = await db.Donemler.AsNoTracking().SingleAsync(x => x.IslemDonemiMi);
        var templates = await db.DersSablonlari.AsNoTracking().Where(x => x.HedefBolum == "Bilgisayar Mühendisliği").ToListAsync();
        var curricula = sp.GetRequiredService<SablonKayitServisi>();
        foreach (var template in templates.Where(x => x.Tur == OgrenciProgramTuru.YanDal && x.MufredatAdi?.StartsWith("DENEME") == true))
            Require(await curricula.AdDegistirAsync(actor, new() { SablonId=template.Id, Surum=Convert.ToBase64String(template.RowVersion), MufredatAdi="Bilgisayar Mühendisliği Yan Dal Müfredatı" }) == SablonKayitSonucu.Basarili, "Yan dal adı");

        var rules = sp.GetRequiredService<AkademikKosulServisi>();
        foreach (var kind in new[] { OgrenciProgramTuru.Cap, OgrenciProgramTuru.YanDal })
        {
            var current = await rules.OkuAsync(actor, kind);
            Require(current.Durum == AkademikKosulDurumu.Basarili, "Kural okuma");
            // Kullanıcının kaydettiği kuralların üzerine yazılmaz; yalnız henüz sürümü olmayan yerel ortam.
            if (current.SurumId is not null) continue;
            AkademikKuralGirdisi[] defaults = kind == OgrenciProgramTuru.Cap ? [
                new(null,GanoKapsami.AnaDal,GanoKontrolAmaci.Devam,GanoKontrolTuru.DusmeHakki,2.72m,2.50m,1,"Hocanın teyidi: ilk 2,50–2,72 arası düşüş sarı; 2,50 altı veya ikinci düşük dönem kırmızı."),
                new(null,GanoKapsami.AnaDal,GanoKontrolAmaci.Tamamlama,GanoKontrolTuru.TekEsik,2.72m,null,null,"ÇAP tamamlama ana dal GANO koşulu: en az 2,72.")
            ] : [
                new(null,GanoKapsami.AnaDal,GanoKontrolAmaci.Devam,GanoKontrolTuru.TekEsik,2.30m,null,null,"Yan dal devamında ana dal GANO en az 2,30."),
                new(null,GanoKapsami.YanDal,GanoKontrolAmaci.Devam,GanoKontrolTuru.UstUsteDusukDonem,2m,null,2,"Yan dal GANO iki ardışık dönem 2,00 altında olduğunda devam koşulu ihlali."),
                new(null,GanoKapsami.YanDal,GanoKontrolAmaci.Tamamlama,GanoKontrolTuru.TekEsik,2m,null,null,"Yan dal tamamlama GANO koşulu: en az 2,00.")
            ];
            var numeric = kind == OgrenciProgramTuru.Cap ? templates.Where(x => x.Tur == kind && x.KaynakAnaDal is "Elektrik-Elektronik Mühendisliği" or "Makine Mühendisliği")
                .Select(x => new SayisalKuralGirdisi(SayisalOlcut.TamamlananAkts,x.Id,x.KaynakAnaDal=="Makine Mühendisliği"?171:135,null,"Çift Anadal Kabul ve Ders Protokol Formu: toplam AKTS" )).ToArray() : [];
            Require((await rules.KaydetAsync(actor,new(kind,null,defaults) { SayisalKurallar=numeric })).Durum == AkademikKosulDurumu.Basarili,"İlk koşul kaydı");
        }

        var calendarYear=period.Yariyil==AkademikYariyil.Bahar?period.AkademikYilBaslangici+1:period.AkademikYilBaslangici;
        var gate=await db.DersKayitKapilari.AsNoTracking().SingleOrDefaultAsync(x=>x.DonemId==period.Id);
        if(gate is null || !KayitKapisiKurali.EsikleriUygula(KayitKapisiServisi.Durum(gate),DateTimeOffset.UtcNow).AcikMi)
        Require(await sp.GetRequiredService<KayitKapisiServisi>().KaydetAsync(actor,new() {
            Yil=calendarYear,Yariyil=(int)period.Yariyil,Niyet=1,Surum=gate is null?null:Convert.ToBase64String(gate.RowVersion),Baslangic="",Bitis=""
        }) == KayitKapiSonucu.Basarili,"Kayıt dönemini açma");

        var report = new List<string> { "# Yerel inceleme senaryoları", "", "Yalnız sentetik hesaplar. Mevcut GANO ve ders listeleri değiştirilmedi. Yan dal alt kümesi geçicidir; resmî protokol geldiğinde ayrı sürümle güncellenecek.", "", "## GANO", "" };
        var programs=await (from p in db.OgrenciProgramlari.AsNoTracking() join u in db.Users.AsNoTracking() on p.OgrenciId equals u.Id
            where u.OgrenciNo != null && string.Compare(u.OgrenciNo,"900000101")>=0 && string.Compare(u.OgrenciNo,"900000110")<=0
            select new { Program=p, Number=u.OgrenciNo, Ready=u.PasswordHash!=null && u.EmailConfirmed }).ToListAsync();
        var gano=sp.GetRequiredService<GanoKayitServisi>();
        foreach(var item in programs)
        {
            var index=int.Parse(item.Number!,CultureInfo.InvariantCulture)-900000101;
            if(index==7) { report.Add($"- {item.Number}: GANO eklenmedi; değerlendirme yok görünümü.");continue; }
            if(!await db.GanoKontrolKayitlari.AnyAsync(x=>x.ProgramId==item.Program.Id&&x.DonemId==period.Id))
            {
                var main=(index%3) switch {0=>"3.20",1=>"2.60",_=>"2.30"};
                if(item.Program.Tur==OgrenciProgramTuru.YanDal) main=index%2==0?"3.10":"2.20";
                var result=await gano.KaydetAsync(actor,new() { ProgramId=item.Program.Id,Donem=$"{calendarYear} {(period.Yariyil==AkademikYariyil.Guz?"Güz":"Bahar")}",
                    AnaDalGano=main,ProgramGano=item.Program.Tur==OgrenciProgramTuru.YanDal?(index%2==0?"2.40":"1.80"):"3.10",AnaDalKaynak="Yerel inceleme için oluşturulan transkript kaydı" });
                Require(result==GanoKayitSonucu.Basarili,"GANO kaydı "+item.Number);
            }
            report.Add($"- {item.Number}: dönemlik GANO mevcut; ana sayfadan renk ve dayanak kontrol edilebilir.");
        }
        report.AddRange(["","## Ders havuzu ve sahiplik","", "İlk parolası henüz oluşturulmamış öğrenciler için giriş/öğrenci gönderimi taklit edilmez. Hesap kurulumu sonrası kendi müfredatı açılır."]);
        var reader=sp.GetRequiredService<DersListeOkumaServisi>();var writer=sp.GetRequiredService<DersListeServisi>();
        var poolSets=new Dictionary<Guid,HashSet<Guid>>();
        foreach(var template in templates) poolSets[template.Id]=(await db.SablonDersleri.AsNoTracking().Where(x=>x.SablonId==template.Id&&x.EtkinMi).Select(x=>x.DersId).ToListAsync()).ToHashSet();
        foreach(var item in programs.Where(x=>x.Ready))
        {
            var view=await reader.OkuAsync(item.Program.OgrenciId,true,calendarYear,(int)period.Yariyil,default);
            Require(view is { Listeler.Count:1 },"Öğrenciye yalnız kendi programı");var entry=view!.Listeler.Single();
            var expected=poolSets[item.Program.MufredatSablonId!.Value];
            Require(entry.ProgramId==item.Program.Id && expected.SetEquals(entry.Secenekler.Select(x=>x.DersId)),"Atanmış müfredat havuzu");
            var other=programs.First(x=>x.Program.Id!=item.Program.Id);
            var denied=await writer.GonderAsync(item.Program.OgrenciId,new(other.Program.Id,period.Id,entry.SablonSurum,entry.Secenekler.Take(1).Select(x=>x.DersId).ToArray()));
            Require(denied.Sonuc==DersListeSonucu.IzinYok,"Başkasının programına gönderim reddi");
            var foreign=poolSets.Values.SelectMany(x=>x).FirstOrDefault(x=>!expected.Contains(x));
            if(foreign!=Guid.Empty && entry.ListeId is null)
                Require((await writer.GonderAsync(item.Program.OgrenciId,new(item.Program.Id,period.Id,entry.SablonSurum,[foreign]))).Sonuc==DersListeSonucu.Gecersiz,"Yabancı müfredat dersi reddi");
            if(entry.ListeId is null)
                Require((await writer.GonderAsync(item.Program.OgrenciId,new(item.Program.Id,period.Id,entry.SablonSurum,entry.Secenekler.Take(2).Select(x=>x.DersId).ToArray()))).Sonuc==DersListeSonucu.Basarili,"Kendi listesini gönderme");
            Require((await sp.GetRequiredService<SayisalKosulServisi>().KontrolAsync(actor,item.Program.Id,period.Id,default)).Durum==200,"Sayısal kontrol");
            report.Add($"- {item.Number}: doğru havuz, başka öğrenci programına red ve kendi ders listesi doğrulandı ({expected.Count} ders seçeneği).");
        }
        await File.WriteAllLinesAsync(Path.Combine(root,"INCELEME_SENARYOLARI.md"),report);
        Console.WriteLine("İnceleme senaryoları tamamlandı; GANO kayıtları ve ders havuzu raporu hazır.");
    }
    private static void Require(bool valid,string step) { if(!valid)throw new InvalidOperationException("İnceleme senaryosu tamamlanamadı: "+step); }
}

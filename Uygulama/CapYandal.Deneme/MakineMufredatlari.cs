using System.Data;
using System.Globalization;
using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Dersler;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CapYandal.Deneme;

// Yalnız sahipliği doğrulanmış sentetik sunum ortamında açık komutla çalışır.
internal static class MakineMufredatlari
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope=services.CreateScope();var sp=scope.ServiceProvider;var db=sp.GetRequiredService<AppDbContext>();
        var actor=await db.Users.Where(u=>u.UserName=="ilker.ozkan" || u.UserName=="deneme.koordinator" || u.UserName=="koordinator").Select(u=>u.Id).SingleAsync();
        var pools=await db.DersSablonlari.AsNoTracking().Where(t=>t.Tur==OgrenciProgramTuru.Cap && t.KaynakAnaDal=="Makine Mühendisliği" && t.HedefBolum=="Bilgisayar Mühendisliği").ToListAsync();
        if(pools.Count==2 && pools.Any(t=>t.MufredatAdi?.StartsWith("Eski Müfredat", StringComparison.Ordinal) == true) && pools.Any(t=>t.MufredatAdi?.StartsWith("Yeni Müfredat", StringComparison.Ordinal) == true))return;
        if(pools.Count!=1)throw new InvalidOperationException("Makine havuzu beklenen durumda değil.");
        var current=pools.Single();
        var courses=await db.SablonDersleri.AsNoTracking().Where(c=>c.SablonId==current.Id && c.EtkinMi).OrderBy(c=>c.Kod).ToListAsync();
        if(courses.Count!=79)throw new InvalidOperationException("79 dersli kaynak havuz doğrulanamadı.");
        var listCount=await db.DersSecimleri.CountAsync();var attemptCount=await db.DersDenemeSurumleri.CountAsync();
        var service=sp.GetRequiredService<SablonKayitServisi>();
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        void Check(SablonKayitSonucu result){if(result!=SablonKayitSonucu.Basarili)throw new InvalidOperationException("Makine müfredatı hazırlanamadı: "+result);}
        Check(await service.AdDegistirAsync(actor,new(){SablonId=current.Id,Surum=Convert.ToBase64String(current.RowVersion),MufredatAdi="Yeni Müfredat"}));
        Check(await service.EkleAsync(actor,new(){Tur=1,KaynakAnaDal="Makine Mühendisliği",MufredatNo=2,MufredatAdi="Eski Müfredat"}));
        var old=await db.DersSablonlari.AsNoTracking().SingleAsync(t=>t.Tur==OgrenciProgramTuru.Cap && t.KaynakAnaDal=="Makine Mühendisliği" && t.MufredatAdi=="Eski Müfredat");
        // Resmî eski protokol değildir: farklı kodlar ve sekiz farklı dersle sentetik test havuzu.
        string[] names=["SAYISAL SİSTEM TASARIMI","BİLGİSAYAR ORGANİZASYONU","PROGRAMLAMA TEMELLERİ","ALGORİTMA ÇÖZÜMLEME","DOSYA ORGANİZASYONU","VERİ İLETİŞİMİ","MİKROİŞLEMCİ SİSTEMLERİ","YAZILIM TASARIM YÖNTEMLERİ"];
        Check(await service.KaydetAsync(actor,new(){SablonId=old.Id,Surum=Convert.ToBase64String(old.RowVersion),Dersler=courses.Select((c,i)=>new SablonDersGirdisi{
            Kod=(8800000+i).ToString(CultureInfo.InvariantCulture),Ad=i<names.Length?names[i]:c.Ad,
            Kredi=c.Kredi?.ToString(CultureInfo.InvariantCulture),Akts=c.Akts?.ToString(CultureInfo.InvariantCulture),Tur=(int)c.Tur,MufredatYariyili=c.MufredatYariyili}).ToList()}));
        if(await db.SablonDersleri.CountAsync(c=>c.SablonId==old.Id && c.EtkinMi)!=79 || await db.DersSecimleri.CountAsync()!=listCount || await db.DersDenemeSurumleri.CountAsync()!=attemptCount)
            throw new InvalidOperationException("Havuz/geçmiş koruma doğrulanamadı.");
        db.DegisiklikGecmisi.Add(new(){Id=Guid.NewGuid(),VarlikTuru="SentetikMufredat",VarlikAnahtari=old.Id.ToString(),YapanKullaniciId=actor,IslemAni=DateTimeOffset.UtcNow,Islem="SentetikMakineEskiMufredat",OncekiDeger="null",YeniDeger="{\"Sentetik\":true,\"ResmiEskiProtokolDegildir\":true,\"DersSayisi\":79,\"FarkliDersSayisi\":8}"});
        await db.SaveChangesAsync();await tx.CommitAsync();
        Console.WriteLine("Makine: Yeni Müfredat 79, sentetik Eski Müfredat 79 ders. Öğrenci atamaları ve not geçmişi değişmedi.");
    }
}

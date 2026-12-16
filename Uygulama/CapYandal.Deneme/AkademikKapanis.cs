using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.Gano;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Dersler;

namespace CapYandal.Deneme;

// Yalnız sahipliği ve SQL yedeği başlatıcıda doğrulanan yerel sentetik ortam.
internal static class AkademikKapanis
{
    internal static async Task HazirlaAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope(); var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>(); var service = sp.GetRequiredService<AkademikKosulServisi>();
        var actor = await db.Users.Where(x => x.UserName == "ilker.ozkan" || x.UserName == "koordinator" || x.UserName == "deneme.koordinator").Select(x => x.Id).SingleAsync();
        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
        foreach (var program in new[] { OgrenciProgramTuru.Cap, OgrenciProgramTuru.YanDal })
        {
            var current = await service.OkuAsync(actor, program);
            if (current.Durum != AkademikKosulDurumu.Basarili || current.Kurallar is null) throw new InvalidOperationException("Güncel kurallar okunamadı.");
            var changed = false;
            var rules = current.Kurallar.Select(x =>
            {
                if (program == OgrenciProgramTuru.Cap && x.Kapsam == GanoKapsami.AnaDal && x.Amac == GanoKontrolAmaci.Devam &&
                    x.KontrolTuru == GanoKontrolTuru.DusmeHakki && x.NormalEsik == 2.72m && x.AltEsik is null && x.DonemSayisi == 1)
                {
                    changed = true;
                    return x with { AltEsik = 2.50m, Aciklama = "Hocanın teyidi: ilk 2,50–2,72 arası düşüş sarı; 2,50 altı veya ikinci düşük dönem kırmızı. Karar koordinatördedir." };
                }
                return x;
            }).ToArray();
            if (rules.Length == 0)
            {
                // Teslim verisi: önce koşul, sonra GANO oluşturulabilsin diye başlangıç sürümünü tamamla.
                rules = program == OgrenciProgramTuru.Cap ?
                [
                    new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.DusmeHakki, 2.72m, 2.50m, 1,
                        "ÇAP devamı: ana dal GANO en az 2,72; bir defa 2,50–2,72 arası hak, 2,50 altı veya ikinci düşüş ihlaldir."),
                    new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Tamamlama, GanoKontrolTuru.TekEsik, 2.72m, null, null,
                        "ÇAP tamamlama kararında ana dal GANO en az 2,72 olarak kontrol edilir.")
                ] :
                [
                    new(null, GanoKapsami.AnaDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.TekEsik, 2.30m, null, null,
                        "Yan Dal devamında ana dal GANO en az 2,30 olarak kontrol edilir."),
                    new(null, GanoKapsami.YanDal, GanoKontrolAmaci.Devam, GanoKontrolTuru.UstUsteDusukDonem, 2.00m, null, 2,
                        "Yan Dal GANO iki ardışık dönem 2,00 altında kaldığında devam koşulu ihlalidir."),
                    new(null, GanoKapsami.YanDal, GanoKontrolAmaci.Tamamlama, GanoKontrolTuru.TekEsik, 2.00m, null, null,
                        "Yan Dal tamamlama kararında Yan Dal GANO en az 2,00 olarak kontrol edilir.")
                ];
                changed = true;
            }
            var numeric = current.SayisalKurallar.ToList();
            void Ekle(SayisalOlcut type, decimal? min, decimal? max, string source)
            {
                // Koordinatörün ileride değiştirdiği bir değeri başlangıç değerine döndürmez.
                if (numeric.Any(x => x.Olcut == type)) return;
                numeric.Add(new(type, null, min, max, source)); changed = true;
            }
            if (program == OgrenciProgramTuru.YanDal)
            {
                Ekle(SayisalOlcut.TamamlananAkts, 30, null, "Yan Dal Yönergesi 5/1-g: seçilen kişisel ders listesi en az30 AKTS; tamamlamada onaylı başarılar izlenir. Değer yeni sürümle değiştirilebilir.");
                Ekle(SayisalOlcut.TamamlananDers, 6, null, "Yan Dal Yönergesi 5/1-g: kişisel listede en az6 ders; ilan edilen havuzun60 AKTS şartından ayrıdır. Değer yeni sürümle değiştirilebilir.");
                Ekle(SayisalOlcut.HavuzAkts, 60, null, "Yan Dal Yönergesi5/1-g: ilan edilen ders havuzu; kişisel seçim veya tamamlanmış başarı toplamı değildir.");
                Ekle(SayisalOlcut.SecilenDers, 6, null, "Yan Dal Yönergesi5/1-g: kişisel seçimin onaylı ders sayısı; dönemlik asgari ders yükü diye uygulanmaz.");
                Ekle(SayisalOlcut.SecilenAkts, 30, null, "Yan Dal Yönergesi5/1-g: kişisel seçimin onaylı AKTS toplamı; başarı toplamından ayrıdır.");
            }
            else
            {
                Ekle(SayisalOlcut.TamamlananAkts, 60, null, "ÇAP tamamlama incelemesinde onaylı başarıların en az 60 AKTS olması beklenir; değer yeni kural sürümüyle değiştirilebilir.");
                Ekle(SayisalOlcut.TamamlananDers, 12, null, "ÇAP tamamlama incelemesinde onaylı tamamlanan dersler izlenir; başlangıç değeri koordinatörce yeni sürümle değiştirilebilir.");
                Ekle(SayisalOlcut.KabuldenSonraGecenDonem, null, 8, "ÇAP kabulünden sonra geçen takvim dönemleri izlenir; izin ve resmî ek süre nihai kararda ayrıca doğrulanır.");
            }
            Ekle(SayisalOlcut.ArdisikKayitsizDonem, null, 1, program == OgrenciProgramTuru.Cap
                ? "ÇAP Yönergesi9/d: izinsiz iki ardışık dönem ders almama koordinatörce doğrulanır. Kayıt eksikliği tek başına kesin ihlal değildir."
                : "Yan Dal Yönergesi7/4: izinsiz iki ardışık dönem ders almama koordinatörce doğrulanır. Kayıt eksikliği tek başına kesin ihlal değildir.");
            if (!changed) continue;
            var saved = await service.KaydetAsync(actor, new(program, current.SurumId, rules) { SayisalKurallar = numeric });
            if (saved.Durum != AkademikKosulDurumu.Basarili) throw new InvalidOperationException("Yeni kural sürümü hazırlanamadı: " + saved.Durum);
        }
        await tx.CommitAsync();
        Console.WriteLine("Akademik şartlar yeni sürüm olarak kaydedildi; eski değerlendirmeler korundu.");
    }
}

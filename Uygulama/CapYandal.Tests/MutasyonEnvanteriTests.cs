using System.Reflection;
using CapYandal.Web.Controllers;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace CapYandal.Tests;

// Yazma ucu envanteri — yeni action sınıflandırılmadan geçmez; satır varlığı audit davranış testi sayılmaz.
public sealed class MutasyonEnvanteriTests
{
    public static readonly IReadOnlyDictionary<string, string> Kapsam = new Dictionary<string, string>
    {
        ["BelgeTaramaController.Sonuc"] = "İşçi: belge tarama sonucunu kaydeder",
        ["DemoGelenKutusuController.Ac"] = "Demo: ileti açma akışı",
        ["DemoGelenKutusuController.Erisim"] = "Demo: erişim kodu doğrulama",
        ["DersController.MazeretliKaydet"] = "İş kaydı: gerekçeli mazeretli ders kaydı",
        ["KaynakAnaDalController.Kaydet"] = "İş kaydı: kabul edilen bölüm ayarı",
        ["ProgramProtokoluController.Ata"] = "İş kaydı: program protokolü ataması",
        ["SecmeliKontenjanController.Kaydet"] = "İş kaydı: seçmeli kontenjan ayarı",
        ["AkademikKosulController.Kaydet"] = "İş kaydı: kural sürümü ve eski/yeni kopya",
        ["DonemYonetimiController.Izin"] = "İş kaydı: dönem aralıklı izin/dondurma veya gerekçeli iptal; geçmiş korunur",
        ["DonemYonetimiController.Ilerlet"] = "İş kaydı: açık koordinatör işlemiyle önceki/yeni işlem dönemi",
        ["SayisalKosulController.Kontrol"] = "İş kaydı: kullanılan sürümle değişmez sayısal uyarı kopyası",
        ["BelgeIncelemeController.Iste"] = "İş kaydı: belge isteği",
        ["BelgeIncelemeController.Karar"] = "İş kaydı: belge kararı",
        ["DersController.Gonder"] = "İş kaydı: liste/sürüm",
        ["DersController.Duzelt"] = "İş kaydı: gerekçeli liste/sürüm",
        ["DersController.DuzeltVeOnayla"] = "İş kaydı: tek transaction'da gerekçeli düzeltme ve onay; biri başarısızsa ikisi geri alınır",
        ["DersController.Onayla"] = "İş kaydı: aynı karar servisinin eski adresi",
        ["DersController.Karar"] = "İş kaydı: onay/ret/iptal",
        ["DersDenemeController.Kaydet"] = "İş kaydı: not/karar revizyonu",
        ["DersTalebiController.Gonder"] = "İş kaydı: kalıcı sohbet isteği",
        ["EvrakController.Yukle"] = "İş kaydı: sürümlü kişisel dosya",
        ["GanoController.Kaydet"] = "İş kaydı: gerekçeli GANO/kaynak ve sonuç revizyonları",
        ["GecmisDersAktarimController.Kaydet"] = "İş kaydı: tek işlemde liste/not/sürüm",
        ["GecmisDersAktarimController.Hazirla"] = "İş kaydı: kabul–işlem dönemi arasındaki eksik dönem seçenekleri; ders/not/işlem dönemi değişmez",
        ["GenelBelgeYuklemeController.Yukle"] = "İş kaydı: bağımsız genel belge serisi",
        ["GenelBelgeArsivController.Kaydet"] = "İş kaydı: fiziksel silmeden arşiv/geri alma ve sürüm denetimi",
        ["GorusmeController.Kaydet"] = "İş kaydı: eski/yeni görüşme bilgisi",
        ["HesapController.ParolaOlustur"] = "İş kaydı: doğrulanmış bağlantıyla sırsız ilk parola bayrağı",
        ["HesapController.Giris"] = "İş kaydı: sırsız anonim talep ve doğrulanmış gerçek aktörle oturum başarısı",
        ["HesapController.Cikis"] = "İş kaydı: gerçek aktör çıkışı; audit hatasında da cookie kapanır,503 ile açık bildirilir",
        ["HesapController.KisiselEpostaKaydet"] = "İş kaydı: eski/yeni adres ve doğrulama bayrağı",
        ["HesapController.Kurulum"] = "İş kaydı: aynı kişisel adres servisi",
        ["HesapController.KisiselEpostaDogrula"] = "İş kaydı: token içermeyen doğrulama bayrağı",
        ["HesapController.SifremiUnuttum"] = "İş kaydı: sırsız teknik talep; formdaki hesap adı aktör/alıcı olarak yazılmaz",
        ["HesapController.SifreSifirla"] = "İş kaydı: doğrulanmış bağlantıyla sırsız parola sıfırlama bayrağı",
        ["HesapController.ParolaDegistir"] = "İş kaydı: parola/hash içermeyen durum bayrakları",
        ["KayitKapisiController.Kaydet"] = "İş kaydı: kayıt kapısı planı",
        ["OgrenciKayitController.DavetGonder"] = "İş kaydı: koordinatörün sırsız ilk davet hazırlığı; teslim kanıtı değildir",
        ["OgrenciKayitController.Ekle"] = "İş kaydı: hesap ve kabul/program alanları",
        ["PersonelErisimController.Onayla"] = "İş kaydı: bağlantıdan parola belirleme; parola/token tutulmaz, görev ayrı atanır",
        ["PersonelHesapController.Hazirla"] = "İş kaydı: güvenli hesap hazırlık alanları",
        ["PersonelHesapController.Davet"] = "İş kaydı: koordinatörün sırsız personel davet talebi; teslim kanıtı değildir",
        ["PersonelHesapController.GorevAta"] = "İş kaydı: ilk görev ve etkinlik",
        ["ProfilController.FotografOnayla"] = "İş kaydı: fotoğraf baytı değil boyut/hash",
        ["ProgramKararController.Kaydet"] = "İş kaydı: gerekçeli manuel program kararı",
        ["ProgramTakipNotlariController.Ekle"] = "İş kaydı: özel not",
        ["ProgramTakipNotlariController.Duzenle"] = "İş kaydı: gerekçeli eski/yeni özel not",
        ["ProgramTakipNotlariController.Sil"] = "İş kaydı: gerekçeli iptal, metin kalıcı",
        ["SablonController.Ekle"] = "İş kaydı: müfredat oluşturma",
        ["MufredatController.Ekle"] = "İş kaydı: ortak müfredat sürümü ve üç ayrı program listesi tek transaction",
        ["MufredatController.Durum"] = "İş kaydı: yeni atamayı kapatan ortak durum; eski program/listeler korunur",
        ["SablonController.AdDegistir"] = "İş kaydı: kimliği değiştirmeyen müfredat adı",
        ["SablonController.Durum"] = "İş kaydı: pasif/etkin müfredat",
        ["SablonController.Kaydet"] = "İş kaydı: eski/yeni katalog satırları",
        ["SohbetController.Gonder"] = "İş kaydı: mesaj/ek metadata, metin kopyası değil",
        ["SohbetController.Okundu"] = "İş kaydı: mesaj kimliği/okunma zamanı",
    };

    [Fact]
    public void HerPostActionAcikcaSiniflandirilmisOlmali()
    {
        var actions = typeof(DersController).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(Controller).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.IsDefined(typeof(HttpPostAttribute), true)).Select(m => t.Name + "." + m.Name))
            .OrderBy(x => x, StringComparer.Ordinal).ToArray();
        Assert.True(actions.SequenceEqual(Kapsam.Keys.OrderBy(x => x, StringComparer.Ordinal)),
            $"Eksik: {string.Join(", ", actions.Except(Kapsam.Keys))}; Fazla: {string.Join(", ", Kapsam.Keys.Except(actions))}");
        Assert.All(Kapsam.Values, text => Assert.False(string.IsNullOrWhiteSpace(text)));
    }
}

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Services.Gano;

namespace CapYandal.Web.Services.Denetim;

// Denetim verisini değiştirmez; teknik adları öğretim elemanının okuyabileceği Türkçe özete dönüştürür.
public static partial class DenetimGorunumu
{
    private static readonly IReadOnlyDictionary<string, string> IslemAdlari = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["OgrenciKaydi"] = "Öğrenci programa kaydedildi",
        ["DersListesiGonder"] = "Ders listesi gönderildi",
        ["DersListesiYenidenGonder"] = "Ders listesi yeniden gönderildi",
        ["DersListesiDuzelt"] = "Ders listesi düzeltildi",
        ["DersListesiOnayla"] = "Ders listesi onaylandı",
        ["DersListesiOnayiniGeriAl"] = "Ders listesi onayı geri alındı",
        ["MazeretliDersKaydiOnayla"] = "Mazeretli ders kaydı onaylandı",
        ["KaynakAnaDalKaydet"] = "Ana dal seçenekleri güncellendi",
        ["DersListesiReddet"] = "Ders listesi düzeltme için öğrenciye gönderildi",
        ["DersListesiIptal"] = "Ders listesi iptal edildi",
        ["DersBazindaDuzeltmeIste"] = "Seçili dersler için düzeltme istendi",
        ["GecmisDersIlkAktarim"] = "Geçmiş ders ve notlar aktarıldı",
        ["GecmisDonemSecenekleriniHazirla"] = "Geçmiş dönem seçenekleri hazırlandı",
        ["DersDenemesiKaydet"] = "Ders notu kaydedildi",
        ["DersDenemesiSurumle"] = "Ders notu düzeltildi",
        ["GanoEkle"] = "GANO kaydı eklendi",
        ["GanoDuzenle"] = "GANO kaydı güncellendi",
        ["GanoIlkGuncelDegerlendirme"] = "GANO akademik şartlara göre değerlendirildi",
        ["GanoSonucRevizyon"] = "GANO değerlendirmesi yeniden hesaplandı",
        ["SayisalKosulKontrolu"] = "Akademik şart sonucu kaydedildi",
        ["AkademikKosulSurumuEkle"] = "Akademik şartların yeni sürümü kaydedildi",
        ["SablonEkle"] = "Müfredat eklendi",
        ["SablonDuzenle"] = "Müfredat dersleri güncellendi",
        ["SablonDurumu"] = "Müfredat durumu değiştirildi",
        ["SablonAdDegistir"] = "Müfredat adı değiştirildi",
        ["OrtakMufredatEkle"] = "Ortak müfredat eklendi",
        ["OrtakMufredatDurumu"] = "Ortak müfredat durumu değiştirildi",
        ["KisiselEvrakGonder"] = "Öğrenci evrakı yüklendi",
        ["BelgeIstegineYanit"] = "Belge isteğine yanıt yüklendi",
        ["BelgeIstegiEkle"] = "Öğrenciden belge istendi",
        ["BelgeIste"] = "Öğrenciden belge istendi",
        ["BelgeIstegiKarari"] = "Belge isteği kararı kaydedildi",
        ["BelgeOnayla"] = "Öğrenci evrakı onaylandı",
        ["BelgeReddet"] = "Öğrenci evrakı reddedildi",
        ["BelgeIptal"] = "Öğrenci evrakı iptal edildi",
        ["BelgeKarari"] = "Belge inceleme kararı kaydedildi",
        ["OgrenciYenilemeKilidi"] = "Öğrenci belge düzenleme kilidi güncellendi",
        ["GenelBelgeSurumYuklendi"] = "Dokümanın yeni sürümü yüklendi",
        ["BelgeTaramasiTamamlandi"] = "Belge güvenlik taraması tamamlandı",
        ["GenelBelgeArsivlendi"] = "Doküman arşivlendi",
        ["GenelBelgeArsivdenAlindi"] = "Doküman arşivden çıkarıldı",
        ["MesajGonder"] = "Mesaj gönderildi",
        ["MesajlarOkundu"] = "Mesajlar okundu",
        ["ProgramTakipNotuEkle"] = "Koordinatör notu eklendi",
        ["ProgramTakipNotuDuzenle"] = "Koordinatör notu güncellendi",
        ["ProgramTakipNotuIptal"] = "Koordinatör notu iptal edildi",
        ["DonemIzniEkle"] = "Kayıt dondurma kaydı eklendi",
        ["DonemIzniIptal"] = "Kayıt dondurma kaydı iptal edildi",
        ["ManuelProgramKarari"] = "Program kararı kaydedildi",
        ["IslemDonemiIlerlet"] = "İşlem dönemi değiştirildi",
        ["DersKaydiniAc"] = "Ders kaydı açıldı",
        ["DersKaydiniKapat"] = "Ders kaydı kapatıldı",
        ["ProfilFotografiOnayla"] = "Profil fotoğrafı onaylandı",
        ["Kaydet"] = "Görüşme bilgileri güncellendi",
        ["HesapHazirla"] = "Personel hesabı hazırlandı",
        ["IlkGorevAta"] = "Personel görevi atandı",
        ["PersonelGorevDevri"] = "Personel görevi devredildi",
        ["IlkDavetTalebi"] = "Öğrenci daveti istendi",
        ["PersonelDavetTalebi"] = "Personel daveti istendi",
        ["IlkParolaOlustur"] = "İlk parola oluşturuldu",
        ["PersonelParolaBelirle"] = "Personel parolası oluşturuldu",
        ["ParolaDegistir"] = "Parola değiştirildi",
        ["ParolaSifirla"] = "Parola sıfırlandı",
        ["KisiselEpostaTalep"] = "Kişisel e-posta doğrulaması istendi",
        ["KisiselEpostaDogrula"] = "Kişisel e-posta doğrulandı",
        ["OturumGiris"] = "Oturum açıldı",
        ["OturumCikis"] = "Oturum kapatıldı",
        ["GirisTalebi"] = "Giriş denemesi kaydedildi",
        ["ProtokolAta"] = "Program protokolü atandı",
        ["ParolaSifirlamaTalebi"] = "Parola sıfırlama istendi",
        ["DonemEkle"] = "Akademik dönem eklendi",
        ["Seçmeli ders kontenjanı güncellendi"] = "Seçmeli ders kontenjanı güncellendi"
    };

    private static readonly IReadOnlyDictionary<string, string> AlanAdlari = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Kapsam"] = "Kapsam", ["Aciklama"] = "Açıklama", ["MazeretliMi"] = "Mazeretli kayıt",
        ["Gano"] = "GANO", ["Kaynak"] = "Kaynak", ["Gerekce"] = "Gerekçe", ["Durum"] = "Durum",
        ["KararGerekcesi"] = "Karar gerekçesi", ["AktifMi"] = "Program durumu", ["OgrenciKilidi"] = "Öğrenci düzenleme kilidi",
        ["Baslangic"] = "Başlangıç", ["Bitis"] = "Bitiş", ["Tur"] = "Tür", ["Metin"] = "Metin",
        ["Not"] = "Not", ["HarfNotu"] = "Harf notu", ["SayisalNot"] = "Sayısal not", ["MuafMi"] = "Muafiyet",
        ["Program"] = "Program", ["ProgramTuru"] = "Program", ["MufredatAdi"] = "Müfredat", ["Ad"] = "Ad",
        ["DosyaAdi"] = "Dosya", ["OnayDurumu"] = "Onay durumu", ["AcikMi"] = "Ders kaydı",
        ["AkademikYilBaslangici"] = "Akademik yıl", ["Yariyil"] = "Yarıyıl", ["KuralSayisi"] = "Şart sayısı",
        ["IletisimEpostasi"] = "İletişim e-postası", ["GorusmeKonumu"] = "Görüşme yeri", ["Araliklar"] = "Görüşme saatleri",
        ["OturumAcik"] = "Oturum açık", ["TalepAlindi"] = "Talep alındı",
        ["KisiselEposta"] = "Kişisel e-posta", ["BekleyenKisiselEposta"] = "Doğrulanmayı bekleyen kişisel e-posta",
        ["KisiselEpostaOnayliMi"] = "Kişisel e-posta doğrulandı", ["KisiselSurumNo"] = "Belge sürümü",
        ["KisiselTur"] = "Belge türü", ["YenilemeGerekcesi"] = "Yenileme gerekçesi",
        ["BelgeTuru"] = "Belge türü", ["IstekMetni"] = "İstek açıklaması",
        ["KararGerekcesi"] = "Karar gerekçesi", ["Sonuclar"] = "Sonuçlar",
        ["SurumNo"] = "Sürüm", ["Surum"] = "Sürüm", ["Kurallar"] = "Kurallar", ["SayisalKurallar"] = "Sayısal kurallar",
        ["ToplamAkts"] = "Toplam AKTS", ["Dayanak"] = "Dayanak", ["Ortak"] = "Ortak kontenjan",
        ["Cap"] = "ÇAP kontenjanı", ["YanDal"] = "Yan Dal kontenjanı", ["DersKodu"] = "Ders kodu",
        ["KabulAkademikYilBaslangici"] = "Kabul yılı", ["KabulYariyili"] = "Kabul yarıyılı",
        ["KaynakAnaDal"] = "Kaynak ana dal", ["HedefBolum"] = "Hedef bölüm", ["SonKarar"] = "Program kararı",
        ["SilindiMi"] = "İptal edildi", ["ParolaYenilendiMi"] = "Parola yenilendi",
        ["ParolaDegisikligiZorunlu"] = "Parola değişikliği zorunlu", ["GeciciParolaVarMi"] = "Geçici parola",
        ["Tarih"] = "Tarih", ["BoyutBayt"] = "Boyut (bayt)", ["OgrenciNo"] = "Öğrenci numarası",
        ["Soyad"] = "Soyad", ["Email"] = "Kurumsal e-posta", ["EmailConfirmed"] = "E-posta doğrulandı"
    };

    private static readonly HashSet<string> TeknikAlanlar = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id", "ProgramId", "DonemId", "ListeId", "BelgeId", "GanoKaydiId", "KullaniciId", "OgrenciId",
        "GirenKullaniciId", "DuzeltenKullaniciId", "OnaylayanKullaniciId", "KararVerenKullaniciId", "OlusturanKullaniciId",
        "RowVersion", "Surum", "IstekId", "SeriId", "EkId", "GonderenKullaniciId", "DegisiklikAni", "OlusturulmaAni", "OnayAni", "KayitAni", "GonderimAni"
    };

    public static string IslemAdi(string value) => IslemAdlari.TryGetValue(value, out var label) ? label : KelimelereAyir().Replace(value, " $1").Trim();

    public static string VarlikAdi(string value) => value switch
    {
        "DersSecimi" => "Ders listesi", "DersDuzeltmeTalebi" => "Ders düzeltme isteği", "DersDenemesi" => "Ders notu",
        "GanoKontrolKaydi" or "GanoKontrolSonucu" => "GANO takibi", "OgrenciProgrami" => "Öğrenci programı",
        "ProgramDonemIzni" => "Kayıt dondurma", "ProgramTakipNotu" => "Koordinatör notu", "Belge" => "Belge",
        "EkBelgeIstegi" => "Belge isteği", "AkademikKosulSurumu" => "Akademik şartlar", "DersSablonu" or "Mufredat" => "Müfredat",
        "SohbetMesaji" => "Sohbet", "DersKayitKapisi" => "Ders kayıt dönemi", "Oturum" => "Oturum", "GuvenlikTalebi" => "Güvenlik talebi",
        "KisiselBelgeSerisi" => "Öğrenci belgesi", "UygulamaKullanicisi" => "Kullanıcı hesabı",
        "ProgramProtokolu" => "Program protokolü", "SecmeliKontenjan" => "Seçmeli ders kontenjanı",
        "KaynakAnaDal" => "Kaynak ana dal", "Donem" => "Akademik dönem",
        "PersonelGorusmeBilgisi" => "Görüşme bilgileri", "PersonelGorevAtama" => "Personel görevi",
        "KullaniciFotografi" => "Profil fotoğrafı", "GenelBelgeTanimi" => "Genel belge",
        "BelgeTaramaKaydi" => "Belge güvenlik taraması",
        _ => KelimelereAyir().Replace(value, " $1").Trim()
    };

    public static (IReadOnlyList<DenetimDegisiklikModeli> Degisiklikler, string? Gerekce) DegisiklikleriOku(string? onceki, string? sonraki, string? varlik = null)
    {
        using var oldDocument = BelgeyiAc(onceki);
        using var newDocument = BelgeyiAc(sonraki);
        if (varlik == "DersSablonu" && (oldDocument?.RootElement.ValueKind == JsonValueKind.Array ||
                                       newDocument?.RootElement.ValueKind == JsonValueKind.Array))
            return (MufredatDersDegisiklikleri(oldDocument?.RootElement, newDocument?.RootElement), null);

        if (varlik == nameof(SohbetMesaji) &&
            OkunmaDurumu(oldDocument?.RootElement) is { } oncekiOkunma &&
            OkunmaDurumu(newDocument?.RootElement) is { } sonrakiOkunma)
        {
            return (oncekiOkunma == sonrakiOkunma
                ? []
                : [new("Mesajların okunma durumu", oncekiOkunma, sonrakiOkunma)], null);
        }

        var oldValues = AlanlariOku(oldDocument?.RootElement, varlik);
        var newValues = AlanlariOku(newDocument?.RootElement, varlik);
        var changes = new List<DenetimDegisiklikModeli>();
        if (varlik == nameof(AkademikKosulSurumu))
        {
            AkademikKuralDegisiklikleri(oldValues, newValues, "Kurallar", changes);
            AkademikKuralDegisiklikleri(oldValues, newValues, "SayisalKurallar", changes);
        }
        if (varlik is nameof(DersSecimi) or nameof(DersDuzeltmeTalebi))
        {
            var alan = varlik == nameof(DersSecimi) ? "Kalemler" : "Dersler";
            var oncekiDersler = DersKodlariniOku(oldValues, alan);
            var sonrakiDersler = DersKodlariniOku(newValues, alan);
            if (oncekiDersler != sonrakiDersler)
                changes.Add(new("Ders kodları", oncekiDersler, sonrakiDersler));
        }
        JsonElement? reasonValue = newValues.TryGetValue("Gerekce", out var reasonElement) ? reasonElement
            : newValues.TryGetValue("KararGerekcesi", out var decisionReason) ? decisionReason : null;
        var reason = Deger(reasonValue);
        var keys = oldValues.Keys.Concat(newValues.Keys).Where(k => !TeknikAlanMi(k) && k is not ("Gerekce" or "KararGerekcesi"))
            .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            var oldValue = oldValues.GetValueOrDefault(key); var newValue = newValues.GetValueOrDefault(key);
            if (oldValue.ValueKind == JsonValueKind.Object || newValue.ValueKind == JsonValueKind.Object) continue;
            var before = AnlamliDeger(key, oldValue, varlik); var after = AnlamliDeger(key, newValue, varlik);
            if (before == after || before == "—" && after == "—") continue;
            changes.Add(new(AlanAdlari.TryGetValue(key, out var name) ? name : KelimelereAyir().Replace(key, " $1").Trim(), before, after));
        }
        if (changes.Count == 0 && (!string.IsNullOrWhiteSpace(onceki) || !string.IsNullOrWhiteSpace(sonraki)))
        {
            var before = BasitDeger(onceki); var after = BasitDeger(sonraki);
            if (before != after) changes.Add(new("Değer", before, after));
        }
        return (changes, string.IsNullOrWhiteSpace(reason) || reason == "—" ? null : reason);
    }

    private static string? OkunmaDurumu(JsonElement? snapshot)
    {
        if (snapshot is not { ValueKind: JsonValueKind.Array } rows || rows.GetArrayLength() == 0) return null;

        var okunan = 0;
        foreach (var row in rows.EnumerateArray())
        {
            if (row.ValueKind != JsonValueKind.Object || !row.TryGetProperty("OkunmaAni", out var okunma)) return null;
            if (okunma.ValueKind == JsonValueKind.String && okunma.TryGetDateTimeOffset(out _)) okunan++;
            else if (okunma.ValueKind != JsonValueKind.Null) return null;
        }

        var okunmayan = rows.GetArrayLength() - okunan;
        return $"{okunan} okundu, {okunmayan} okunmadı";
    }

    private static string DersKodlariniOku(Dictionary<string, JsonElement> alanlar, string alan)
    {
        if (!alanlar.Remove(alan, out var liste) || liste.ValueKind != JsonValueKind.Array) return "—";
        var kodlar = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var satir in liste.EnumerateArray())
            if (satir.ValueKind == JsonValueKind.Object &&
                (!satir.TryGetProperty("IptalAni", out var iptal) || iptal.ValueKind == JsonValueKind.Null) &&
                satir.TryGetProperty("DersKoduKopyasi", out var kod) &&
                kod.ValueKind == JsonValueKind.String && kod.GetString() is { Length: > 0 } metin)
                kodlar.Add(metin);
        return kodlar.Count == 0 ? "—" : string.Join(", ", kodlar);
    }

    private static void AkademikKuralDegisiklikleri(Dictionary<string, JsonElement> onceki, Dictionary<string, JsonElement> sonraki,
        string dizi, List<DenetimDegisiklikModeli> degisiklikler)
    {
        var sayisal = dizi == "SayisalKurallar";

        Dictionary<string, JsonElement> KurallariCikar(Dictionary<string, JsonElement> alanlar)
        {
            var kurallar = new Dictionary<string, JsonElement>();
            if (!alanlar.Remove(dizi, out var array) || array.ValueKind != JsonValueKind.Array) return kurallar;
            foreach (var kural in array.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object))
            {
                var kimlik = sayisal ? $"{Alan(kural, "Olcut")}/{Alan(kural, "MufredatId")}" :
                    Alan(kural, "KuralKimligi").ToString();
                if (!string.IsNullOrEmpty(kimlik)) kurallar.TryAdd(kimlik, kural);
            }
            return kurallar;
        }

        static JsonElement Alan(JsonElement kural, string ad) =>
            kural.ValueKind == JsonValueKind.Object && kural.TryGetProperty(ad, out var deger) ? deger : default;

        var eski = KurallariCikar(onceki);
        var yeni = KurallariCikar(sonraki);
        var alanlar = sayisal
            ? new (string Anahtar, string Ad)[] { ("AltSinir", "Alt sınır"), ("UstSinir", "Üst sınır"), ("Dayanak", "Dayanak") }
            : new (string Anahtar, string Ad)[]
            {
                ("NormalEsik", "Normal eşik"), ("AltEsik", "Alt eşik"), ("ReferansDegeri", "Referans değer"),
                ("IzinSayisi", "İzin sayısı"), ("ArdisikDonemSayisi", "Ardışık dönem sayısı"),
                ("Aciklama", "Açıklama ve dayanak"), ("EtkinMi", "Etkin")
            };

        var sira = 0;
        foreach (var kimlik in eski.Keys.Union(yeni.Keys))
        {
            sira++;
            var oncekiKural = eski.GetValueOrDefault(kimlik);
            var sonrakiKural = yeni.GetValueOrDefault(kimlik);
            var kural = sonrakiKural.ValueKind == JsonValueKind.Undefined ? oncekiKural : sonrakiKural;
            var olcut = Alan(kural, "Olcut");
            var baslik = sayisal && olcut.ValueKind == JsonValueKind.Number && olcut.TryGetInt32(out var no)
                ? SayisalKuralKurali.Ad((SayisalOlcut)no)
                : $"GANO kuralı {sira}";
            if (sayisal && Alan(kural, "MufredatId").ValueKind == JsonValueKind.String)
                baslik += $" (müfredat kuralı {sira})";

            foreach (var (anahtar, ad) in alanlar)
            {
                var once = Deger(Alan(oncekiKural, anahtar));
                var sonra = Deger(Alan(sonrakiKural, anahtar));
                if (once != sonra) degisiklikler.Add(new($"{baslik} | {ad}", once, sonra));
            }
        }
    }

    private static List<DenetimDegisiklikModeli> MufredatDersDegisiklikleri(JsonElement? onceki, JsonElement? sonraki)
    {
        static Dictionary<Guid, JsonElement> Dersler(JsonElement? snapshot)
        {
            var dersler = new Dictionary<Guid, JsonElement>();
            if (snapshot is not { ValueKind: JsonValueKind.Array } array) return dersler;
            foreach (var ders in array.EnumerateArray())
                if (ders.ValueKind == JsonValueKind.Object && ders.TryGetProperty("DersId", out var id) &&
                    id.ValueKind == JsonValueKind.String && id.TryGetGuid(out var kimlik))
                    dersler.TryAdd(kimlik, ders);
            return dersler;
        }

        static string Alan(JsonElement ders, string ad)
        {
            if (ders.ValueKind != JsonValueKind.Object || !ders.TryGetProperty(ad, out var deger)) return "—";
            if (ad == "Tur" && deger.ValueKind == JsonValueKind.Number && deger.TryGetInt32(out var tur))
                return tur switch { 1 => "Teknik seçmeli", 2 => "Sosyal seçmeli", 3 => "Zorunlu", _ => Deger(deger) };
            return AnlamliDeger(ad, deger, null);
        }

        var eski = Dersler(onceki);
        var yeni = Dersler(sonraki);
        var alanlar = new (string Anahtar, string Baslik)[]
        {
            ("Kod", "Ders kodu"), ("Ad", "Ders adı"), ("Kredi", "Kredi"), ("Akts", "AKTS"),
            ("MufredatYariyili", "Yarıyıl"), ("Tur", "Ders türü"), ("EtkinMi", "Katalogda etkin")
        };
        var sonuc = new List<DenetimDegisiklikModeli>();
        foreach (var kimlik in eski.Keys.Union(yeni.Keys))
        {
            var eskiDers = eski.GetValueOrDefault(kimlik);
            var yeniDers = yeni.GetValueOrDefault(kimlik);
            var kod = Alan(yeniDers.ValueKind == JsonValueKind.Undefined ? eskiDers : yeniDers, "Kod");
            foreach (var (anahtar, baslik) in alanlar)
            {
                var eskiDeger = Alan(eskiDers, anahtar);
                var yeniDeger = Alan(yeniDers, anahtar);
                if (eskiDeger != yeniDeger) sonuc.Add(new($"{kod} | {baslik}", eskiDeger, yeniDeger));
            }
        }
        return sonuc;
    }

    public static Guid? ProgramKimligi(string varlik, string anahtar, string? onceki, string? sonraki)
    {
        if (varlik is nameof(OgrenciProgrami) or nameof(ProgramProtokolu) && Guid.TryParse(anahtar, out var direct)) return direct;
        if (anahtar.Contains('/') && Guid.TryParse(anahtar.Split('/')[0], out var composite)) return composite;
        return JsonGuid(sonraki, "ProgramId") ?? JsonGuid(onceki, "ProgramId");
    }

    private static Dictionary<string, JsonElement> AlanlariOku(JsonElement? root, string? varlik)
    {
        var result = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (root is not { ValueKind: JsonValueKind.Object } value) return result;
        foreach (var property in value.EnumerateObject()) result[property.Name] = property.Value.Clone();
        // Eski not kaydı düz, yeni kayıt Deneme/Surum zarfındadır; iki taraf aynı alanlarla karşılaştırılır.
        var nestedKeys = varlik switch
        {
            nameof(DersDenemesi) => new[] { "Deneme", "Surum" },
            nameof(DersSecimi) => new[] { "Liste" },
            _ => Array.Empty<string>()
        };
        foreach (var key in nestedKeys)
            if (value.TryGetProperty(key, out var nested) && nested.ValueKind == JsonValueKind.Object)
                foreach (var property in nested.EnumerateObject()) result[property.Name] = property.Value.Clone();
        return result;
    }

    private static JsonDocument? BelgeyiAc(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim() == "null") return null;
        try { return JsonDocument.Parse(value); } catch (JsonException) { return null; }
    }

    private static Guid? JsonGuid(string? json, string name)
    {
        using var document = BelgeyiAc(json); if (document is null) return null;
        return GuidAra(document.RootElement, name);
    }

    private static Guid? GuidAra(JsonElement element, string name)
    {
        if (element.ValueKind == JsonValueKind.Object)
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals(name) && property.Value.ValueKind == JsonValueKind.String && Guid.TryParse(property.Value.GetString(), out var id)) return id;
                var nested = GuidAra(property.Value, name); if (nested is not null) return nested;
            }
        else if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) { var nested = GuidAra(item, name); if (nested is not null) return nested; }
        return null;
    }

    private static string AnlamliDeger(string key, JsonElement value, string? entity)
    {
        if (value.ValueKind == JsonValueKind.String && key is "DosyaAdi" or "Ad")
            return SunumGorunumu.BelgeAdi(Deger(value));
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number)) return Deger(value);
        if (key == "KisiselTur" || key is "Tur" or "BelgeTuru" && entity is "KisiselBelgeSerisi" or "EkBelgeIstegi")
            return number switch { 1 => "İmzalı form", 2 => "ÇAP/Yan Dal transkripti", 3 => "Ana dal transkripti", 4 => "Yönetim kurulu yazısı", 5 => "Diğer belge", _ => Deger(value) };
        if (entity == "EkBelgeIstegi" && key == "Durum")
            return number switch { 1 => "Bekliyor", 2 => "Yüklendi", 3 => "Onaylandı", 4 => "Reddedildi", 5 => "İptal edildi", _ => Deger(value) };
        if (entity == "DersDenemesi" && key == "Durum")
            return number switch { 1 => "Planlandı", 2 => "Alındı", 3 => "Geçti", 4 => "Kaldı", 5 => "Muaf", 6 => "Çıkarıldı", _ => Deger(value) };
        if (entity == "DersDenemesi" && key == "Kaynak")
            return number switch { 1 => "Öğrenci", 2 => "Koordinatör", 3 => "Geçmiş ders ve notlar", _ => Deger(value) };
        if (entity == "OgrenciProgrami" && key == "SonKarar")
            return number switch { 1 => "Mezuniyet", 2 => "Sertifika", 3 => "Kayıt kapatma", _ => Deger(value) };
        if ((entity == "Donem" && key == "Yariyil") || key == "KabulYariyili")
            return number switch { 1 => "Güz", 2 => "Bahar", _ => Deger(value) };
        if (entity == "ProgramDonemIzni" && key is "Baslangic" or "Bitis" && number >= 4 && number <= 19997)
        {
            var year = number / 2;
            return $"{year}–{year + 1} {(number % 2 == 0 ? "Güz" : "Bahar")}";
        }
        if (key == "Kapsam" && entity is "GanoKontrolKaydi" or "GanoKontrolSonucu")
            return number switch { 1 => "Ana Dal", 2 => "ÇAP", 3 => "Yan Dal", _ => Deger(value) };
        if (key == "OnayDurumu" || key == "Durum" && entity is "DersSecimi" or "Belge")
            return number switch { 1 => "Onay bekliyor", 2 => "Onaylandı", 3 => entity == "DersSecimi" ? "Düzeltme istendi" : "Reddedildi", 4 => "İptal edildi", _ => Deger(value) };
        if (key is "Tur" or "ProgramTuru" && entity is "OgrenciProgrami" or "DersSablonu" or "KaynakAnaDal")
            return number switch { 1 => "ÇAP", 2 => "Yan Dal", _ => Deger(value) };
        return Deger(value);
    }

    private static string Deger(JsonElement? value)
    {
        if (value is null || value.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return "—";
        return value.Value.ValueKind switch
        {
            JsonValueKind.True => "Evet", JsonValueKind.False => "Hayır", JsonValueKind.String => TarihVeyaMetin(value.Value.GetString()),
            JsonValueKind.Array => $"{value.Value.GetArrayLength()} kayıt", JsonValueKind.Object => $"{value.Value.EnumerateObject().Count()} alan",
            JsonValueKind.Number when value.Value.TryGetDecimal(out var number) => number.ToString("0.##", CultureInfo.GetCultureInfo("tr-TR")),
            _ => value.Value.ToString()
        };
    }

    private static string TarihVeyaMetin(string? value) => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
        ? TimeZoneInfo.ConvertTime(date, TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul")).ToString("dd.MM.yyyy HH:mm", CultureInfo.InvariantCulture)
        : string.IsNullOrWhiteSpace(value) ? "—" : value;

    private static string BasitDeger(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim() == "null") return "—";
        var trimmed = value.Trim();
        return trimmed.Length > 80 || trimmed.StartsWith('{') || trimmed.StartsWith('[') ? "Teknik ayrıntı" : trimmed.Trim('"');
    }

    private static bool TeknikAlanMi(string alan) => TeknikAlanlar.Contains(alan)
        || alan.EndsWith("Id", StringComparison.OrdinalIgnoreCase)
        || alan.EndsWith("Ani", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("(?<!^)([A-ZÇĞİÖŞÜ][a-zçğıöşü])", RegexOptions.CultureInvariant)]
    private static partial Regex KelimelereAyir();
}

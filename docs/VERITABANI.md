# Veritabanı Mimarisi, Şema ve Veri Bütünlüğü

Bu projede ilişkisel veritabanı yönetim sistemi olarak **Microsoft SQL Server**, veri erişim ve şema yönetimi katmanı olarak **Entity Framework Core 10 (`Microsoft.EntityFrameworkCore.SqlServer`)** ve kimlik yönetimi için **ASP.NET Core Identity** kullandım.

---

## 1. Migration Yapısı ve Veritabanı Oluşturma

Şema değişikliklerinin tamamı `Uygulama/CapYandal.Web/Data/Migrations/` altında kronolojik **34 adet EF Core migration** dosyası ile yönetilir (`20261009133839_IlkVeriModeli` → `20261203172425_BelgeKarantinaTaramasi`). Boş bir SQL Server veritabanında uygulandığında toplam **45 temel tablo** (`__EFMigrationsHistory` ile 46), **90 yabancı anahtar** ve **7 SQL koruma tetikleyicisi** oluşturulur.

### Yöntem A — EF Core Migration ile Boş Veritabanı Oluşturma (Önerilen)

Proje kökünde `Uygulama` klasörüne geçip bağlantı dizesini vererek boş veritabanını tüm tablolar, kısıtlar ve SQL tetikleyicileriyle birlikte oluşturabilirsiniz:

```powershell
cd Uygulama
dotnet tool restore --tool-manifest .config/dotnet-tools.json
$env:ConnectionStrings__CapYandal = "Server=localhost;Database=CapYandal;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
dotnet ef database update --project CapYandal.Web/CapYandal.Web.csproj
```

### Yöntem B — Yeniden Üretilebilir SQL Şema Betiği (`docs/veritabani-sema.sql`)

EF Core migration’larından ürettiğim [`docs/veritabani-sema.sql`](veritabani-sema.sql) betiği boş bir SQL Server veritabanında doğrudan çalıştırılabilir:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "CREATE DATABASE [CapYandal]"
sqlcmd -S "(localdb)\MSSQLLocalDB" -d "CapYandal" -i docs/veritabani-sema.sql -b
```

*(Not: Bu betik yalnızca şemayı oluşturur; canlı veritabanı yedeği, gerçek kullanıcı verisi veya parola özetleri teslim paketinde bulunmaz.)*

### Örnek Verilerin Yüklenmesi

Windows ortamında proje kökündeki `UYGULAMAYI_AC.cmd` başlatıcısını çalıştırdığımda `CapYandal.Deneme` aracı ayrı bir yerel veritabanında migration’ları uygular, dönemleri, resmî müfredat/katalog verilerini ve kurmaca örnek öğrenci/personel hesaplarını otomatik oluşturur.

---

## 2. Tablo Grupları ve Amaçları (45 Temel Tablo)

| Grup | Tablolar | Amaç |
| :--- | :--- | :--- |
| **Kimlik ve Kullanıcılar (9)** | `Kullanicilar`, `AspNetRoles`, `AspNetUserRoles`, `AspNetUserClaims`, `AspNetRoleClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `KullaniciFotograflari`, `PersonelGorusmeBilgileri` | Üç rolün (`Koordinator`, `Ogrenci`, `BolumBaskani`) kimlik bilgileri, parola özetleri, hesap kilidi, profil fotoğrafı ve personel görüşme/iletişim bilgileri. |
| **Program, Protokol ve Dönemler (6)** | `OgrenciProgramlari`, `ProgramProtokolleri`, `ProgramTakipNotlari`, `Donemler`, `ProgramDonemIzinleri`, `DersKayitKapilari` | Öğrencinin ÇAP/Yan Dal kaydı, atanmış müfredat şablonu ve protokol sürümü, koordinatöre özel takip notları, aktif/geçmiş dönemler, kayıt dondurma/mazeret izinleri ve dönemlik ders kaydı tarih/açıklık ayarları. |
| **Müfredat, Katalog ve Kontenjan (7)** | `Mufredatlar`, `KaynakAnaDallar`, `DersSablonlari`, `Dersler`, `SablonDersleri`, `SecmeliGereklilikleri`, `SablonDonemDersleri`, `SecmeliKontenjanlar` *(8 tablo)* | Kabul edilen kaynak ana dallar, ortak müfredat sürümleri, program bazlı ders şablonları, ders kataloğu, zorunlu/seçmeli havuzları ve dönemlik seçmeli kontenjan sınırları. |
| **Ders Kaydı, Deneme ve Notlar (6)** | `DersSecimleri`, `DersListeSurumleri`, `DersSecimKalemleri`, `DersDuzeltmeTalepleri`, `DersDenemeleri`, `DersDenemeSurumleri` | Dönemlik kişisel ders listeleri, onay/ret sürümleri, gönderim anındaki ders kodu/adı/kredi/AKTS kopyaları, ders bazında düzeltme istekleri, çoklu ders denemeleri ve not sürümleri. |
| **Belgeler ve Karantina Taraması (6)** | `Belgeler`, `BelgeTaramaKayitlari`, `KisiselBelgeSerileri`, `EkBelgeIstekleri`, `GenelBelgeTanimlari`, `EvrakGonderimleri` | Öğrenci evrak serileri ve sürümleri, genel dokümanlar ve kalıcı arşivi, ek belge istekleri, SHA-256 özetleri ve ClamAV tarama/karantina durumları (`Bekliyor`, `Temiz`, `Reddedildi`). |
| **GANO ve Dinamik Akademik Koşullar (5)** | `GanoKontrolKayitlari`, `GanoKontrolSonuclari`, `AkademikKosulSurumleri`, `KosulKumeleri`, `KosulDegerleri` | Koordinatörce kaynağıyla girilen GANO kayıtları, sürümlü yönerge/sayısal koşul tanımları ve her kontrol anında dondurulan değerlendirme sonuçları. |
| **Sohbet, E-posta ve Denetim (5)** | `SohbetMesajlari`, `SohbetMesajEkleri`, `SohbetTemizlikDurumlari`, `EpostaGonderimKayitlari`, `DegisiklikGecmisi` | Koordinatör–öğrenci kalıcı yazışmaları ve PDF ekleri, e-posta/davet gönderim kayıtları ve değiştirilemez işlem geçmişi. |

---

## 3. İlişkisel Şema (Mermaid ER Diyagramları)

Okunabilirliği korumak için gerçek EF Core modelindeki temel ilişkileri üç konu diyagramına ayırdım.

### 3.1. Kullanıcılar, Programlar, Müfredat ve Protokoller

```mermaid
erDiagram
    Kullanicilar ||--o{ OgrenciProgramlari : "OgrenciId"
    Kullanicilar ||--o| KullaniciFotograflari : "KullaniciId"
    Kullanicilar ||--o| PersonelGorusmeBilgileri : "KullaniciId"
    Mufredatlar ||--o{ DersSablonlari : "MufredatId"
    DersSablonlari ||--o{ SablonDersleri : "SablonId"
    Dersler ||--o{ SablonDersleri : "DersId"
    DersSablonlari |o--o{ OgrenciProgramlari : "MufredatSablonId"
    OgrenciProgramlari ||--o{ ProgramProtokolleri : "ProgramId"
    OgrenciProgramlari ||--o{ ProgramTakipNotlari : "ProgramId"
    OgrenciProgramlari ||--o{ ProgramDonemIzinleri : "ProgramId"
    Donemler ||--o| DersKayitKapilari : "DonemId"
    Donemler ||--o{ SecmeliKontenjanlar : "DonemId"
```

### 3.2. Ders Kaydı, Çoklu Deneme, GANO ve Dinamik Koşullar

```mermaid
erDiagram
    OgrenciProgramlari ||--o{ DersSecimleri : "ProgramId"
    Donemler ||--o{ DersSecimleri : "DonemId"
    DersSablonlari ||--o{ DersSecimleri : "SablonId"
    DersSecimleri ||--o{ DersListeSurumleri : "ListeId"
    DersSecimleri ||--o{ DersSecimKalemleri : "ListeId + ProgramId + DonemId + SablonId"
    DersSecimKalemleri ||--o{ DersDuzeltmeTalepleri : "KalemId + ListeId"
    DersSecimKalemleri ||--o{ DersDenemeleri : "DersSecimKalemiId + ProgramId + DonemId"
    DersDenemeleri ||--o{ DersDenemeSurumleri : "DenemeId"
    OgrenciProgramlari ||--o{ GanoKontrolKayitlari : "ProgramId"
    Donemler ||--o{ GanoKontrolKayitlari : "DonemId"
    GanoKontrolKayitlari ||--o{ GanoKontrolSonuclari : "GanoKaydiId"
    AkademikKosulSurumleri |o--o{ KosulKumeleri : "AkademikKosulSurumuId + ProgramTuru"
    KosulKumeleri ||--o{ KosulDegerleri : "KosulKumesiId"
    KosulDegerleri ||--o{ GanoKontrolSonuclari : "KosulKumesiId + KuralKodu"
```

### 3.3. Belgeler, Karantina Taraması, Sohbet ve Denetim

```mermaid
erDiagram
    OgrenciProgramlari ||--o{ KisiselBelgeSerileri : "ProgramId"
    Donemler ||--o{ KisiselBelgeSerileri : "DonemId"
    KisiselBelgeSerileri |o--o{ Belgeler : "KisiselBelgeSerisiId + ProgramId + ArsivDonemId"
    GenelBelgeTanimlari |o--o{ Belgeler : "GenelBelgeId + Tur"
    EkBelgeIstekleri |o--o{ Belgeler : "EkBelgeIstegiId + ProgramId + ArsivDonemId"
    EvrakGonderimleri |o--o{ Belgeler : "EvrakGonderimiId + ProgramId"
    Kullanicilar ||--o{ SohbetMesajlari : "OgrenciId / GonderenKullaniciId"
    SohbetMesajlari ||--o{ SohbetMesajEkleri : "MesajId"
    Kullanicilar ||--o{ DegisiklikGecmisi : "YapanKullaniciId"
    Kullanicilar ||--o{ EpostaGonderimKayitlari : "KullaniciId"
```

---

## 4. Veri Bütünlüğü, SQL Tetikleyicileri ve Sürüm Koruma Mantığı

1. **Birleşik Yabancı Anahtarlar (Composite FK):**
   - `DersSecimKalemleri → DersSecimleri` ilişkisi `ListeId + ProgramId + DonemId + SablonId` üzerinden bağlanır; farklı öğrencinin, dönemin veya şablonun dersi yanlış listeye eklenemez.
   - `DersDenemeleri → DersSecimKalemleri` ilişkisi `DersSecimKalemiId + ProgramId + DonemId` ile kapsam uyuşmazlığını veritabanı düzeyinde engeller.
   - `Belgeler → KisiselBelgeSerileri` ilişkisi `KisiselBelgeSerisiId + ProgramId + ArsivDonemId + KisiselTur` ile belge serisi bütünlüğünü korur.
2. **Anlık Kopya (Snapshot) ve Sürümleme:**
   - Ders seçildiğinde dersin o tarihteki kodu, adı, kredisi ve AKTS’si (`DersKoduKopyasi`, `DersAdiKopyasi`, `KrediKopyasi`, `AktsKopyasi`) kaleme kopyalanır; katalog sonradan güncellense veya pasife alınsa bile geçmiş öğrenci kayıtları bozulmaz.
   - Ders listeleri (`DersListeSurumleri`), ders notları (`DersDenemeSurumleri`), belgeler (`SurumNo`/`KisiselSurumNo`) ve akademik koşullar (`AkademikKosulSurumleri`) yeni sürüm üreterek ilerler; eski kayıtlar silinmez.
3. **Eşzamanlılık Kontrolü (`RowVersion`):**
   - Kritik tablolarda SQL Server `rowversion` alanı ile iyimser eşzamanlılık uygulanır; iki açık sekmeden eski sürümle yapılan gönderim güncel veriyi ezmez.
4. **Veritabanı Düzeyinde SQL Tetikleyicileri (7 Tetikleyici):**
   - `TR_DegisiklikGecmisi_Degismez`: `DegisiklikGecmisi` kayıtlarının güncellenmesini veya silinmesini engeller.
   - `TR_AkademikKosulSurumleri_Degismez`, `TR_KosulKumeleri_SurumKoruma`, `TR_KosulDegerleri_SurumKoruma`: Yayımlanmış akademik koşul sürümlerinin geçmişe dönük değiştirilmesini engeller.
   - `TR_ProgramDonemIzinleri_Koru`: Kayıtlı dönem izinlerinin izinsiz değiştirilmesini/silinmesini engeller.
   - `TR_DersDuzeltmeTalepleri_Koru`: Ders bazında düzeltme talebi geçmişini korur.
   - `TR_ProgramProtokolleri_Koru`: Atanmış öğrenci protokolü geçmişinin silinmesini veya bozulmasını engeller.
5. **Fiziksel Silme Yerine Pasife Alma / İptal:**
   - Hiçbir akademik kayıt fiziksel olarak silinmez; iptal, ret, arşiv veya pasif durumu gerekçesi ve zaman damgasıyla birlikte saklanır.

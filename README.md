# ÇAP / Yan Dal Öğrenci Takip Otomasyonu

Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Bölümüne gelen Çift Anadal (ÇAP) ve Yan Dal (YDP) öğrencilerinin ders, not, GANO, belge, akademik koşul ve yazışma süreçlerini tek bir web uygulamasında dijital olarak izlemek için geliştirdiğim otomasyon sistemidir.

- **Geliştirici:** Mehmet Buğra Tekin *(Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği)*
- **Canlı Uygulama:** https://mehmetbugratekin-001-site1.ftempurl.com
- **Hedef Kapsam:** Yalnızca Bilgisayar Mühendisliği Bölümüne kabul edilmiş ÇAP ve Yan Dal öğrencilerinin takibi (başvuru/seçim süreci kapsam dışındadır; OBİS bağlantısı yoktur, ileride entegrasyona uygun tekil öğrenci numarası anahtarıyla tasarlanmıştır).

---

## İçindekiler

1. [Kullanıcı Rolleri ve Yetkileri](#1-kullanıcı-rolleri-ve-yetkileri)
2. [Temel Özellikler](#2-temel-özellikler)
3. [Ara Sınav Sonrası Geliştirmeler](#3-ara-sınav-sonrası-geliştirmeler)
4. [Kullanılan Teknolojiler ve Sürümleri](#4-kullanılan-teknolojiler-ve-sürümleri)
5. [Proje Klasör Yapısı](#5-proje-klasör-yapısı)
6. [Hızlı Başlangıç ve Windows Kurulumu](#6-hızlı-başlangıç-ve-windows-kurulumu)
7. [Docker Kurulumu ve İmaj Bilgileri](#7-docker-kurulumu-ve-imaj-bilgileri)
8. [Veritabanı Kurulumu](#8-veritabanı-kurulumu)
9. [Örnek Hesaplara Erişim](#9-örnek-hesaplara-erişim)
10. [Demo Gelen Kutusu ve E-posta Akışı](#10-demo-gelen-kutusu-ve-e-posta-akışı)
11. [Önerilen Kısa Uçtan Uca Uygulama Akışı](#11-önerilen-kısa-uçtan-uca-uygulama-akışı)
12. [Ekran Görüntüleri ve Örnek Belgeler](#12-ekran-görüntüleri-ve-örnek-belgeler)
13. [Testlerin Çalıştırılması ve Güvenlik](#13-testlerin-çalıştırılması-ve-güvenlik)
14. [Kullanılan Bilinen Algoritmalar (Özet)](#14-kullanılan-bilinen-algoritmalar-özet)
15. [Belge Güvenliği, ClamAV ve Çalışma Koşulları](#15-belge-güvenliği-clamav-ve-çalışma-koşulları)

---

## 1. Kullanıcı Rolleri ve Yetkileri

Sistemde yalnızca üç rol bulunur; öğrenciler kendi kendine kayıt olamaz, hesapları koordinatör açar:

| Rol | Yetkiler | Sınırlar |
| :--- | :--- | :--- |
| **Koordinatör** | Öğrenci ekleme, müfredat/katalog/kontenjan yönetimi, ders ve belge onay/ret/düzeltme, geçmiş dönem ders/not aktarımı, GANO girişi, dinamik akademik koşul ve dönem yönetimi, ek belge isteme, gizli takip notu, sohbet, görev devri ve mezuniyet/sertifika/kayıt kapatma kararları. | Sistem uyarı üretir; akademik kararlar koordinatör gerekçesiyle kaydedilir ve işlem geçmişine yazılır. |
| **Öğrenci** | Kendi program bilgilerini, tamamlanan/kalan derslerini ve akademik koşul durumunu izleme; atanmış havuzdan dönemlik ders seçip onaya gönderme; belge/transkript yükleme; uygun dönemlerde not gönderme; koordinatörle ekli sohbet ve kişisel e-posta/şifre yönetimi. | Yalnızca kendi kayıtlarını görür; onaylanan kayıtlar kilitlenir; başka öğrencinin kaydına, belgesine veya sohbetine erişemez; belge silemez. |
| **Bölüm Başkanı** | Tüm öğrenci kartlarını, ders/not/belge durumlarını, dokümanları ve değiştirilemez işlem geçmişini izleme. | Tamamen salt okunurdur; hiçbir kayıt, onay, protokol atama veya ayar değişikliği yapamaz. |

---

## 2. Temel Özellikler

- **Ders Takibi ve Çoklu Deneme:** Dönem bazlı kişisel ders listeleri, onay/iade/kilit akışı, her dersin alındığı ve geçildiği dönem, sayısal/harf notu, durum (`Alındı`, `Geçti`, `Kaldı`, `Muaf`) ve tekrar alınan derslerin ayrı deneme kayıtlarıyla izlenmesi.
- **Protokol ve Müfredat Yönetimi:** Kabul dönemine ve kaynak ana dala uygun müfredat ataması, seçmeli kontenjan sınırları, katalog güncelleme/pasife alma ve `Protokole Göre Ders Takibi`.
- **Belge Yönetimi ve Karantina Taraması:** Öğrenci evrak arşivi, sürüm koruma (reddedilen veya yenilenen belge silinmez), ek belge isteği, dönem sonu ÇAP/Yan Dal transkripti kontrolü, genel doküman arşivi ve ClamAV destekli belge güvenliği.
- **Dinamik Yönerge Kuralları ve GANO:** Koda gömülü olmayan, sürümlü ÇAP/Yan Dal GANO ve sayısal koşulları (`AkademikKosulSurumleri`), kaynaklı GANO girişi ve geçmiş değerlendirmelerin korunması.
- **Kalıcı Sohbet ve Değiştirilemez İşlem Geçmişi:** Ekli koordinatör–öğrenci mesajlaşması ve SQL tetikleyicileriyle korunan `DegisiklikGecmisi`.

---

## 3. Ara Sınav Sonrası Geliştirmeler

Ara sınav sonrasında bildirilen güvenlik inceleme maddeleri (yetkisiz yanıtlar, şifre değişikliğinde eski oturum iptali, CSRF, hesap kilidi, oran sınırı, güçlü şifre politikası ve belge karantina taraması) ile seçmeli kontenjanı, protokol takibi sadeleştirmesi, akademik koşul düzenleyicisi ve mobil (390 px) düzenlemeleri tamamladım.

Ayrıntılı madde madde eşleştirme ve doğrulama durumu için: [`docs/ARA_SINAV_SONRASI_GELISTIRMELER.md`](docs/ARA_SINAV_SONRASI_GELISTIRMELER.md).

---

## 4. Kullanılan Teknolojiler ve Sürümleri

Kaynak kod (`global.json` ve `.csproj` dosyaları) üzerinden doğrulanan temel teknolojiler:

| Teknoloji / Paket | Sürüm | Projedeki Görevi |
| :--- | :--- | :--- |
| **.NET SDK / ASP.NET Core MVC & Razor** | `.NET 10.0` (`global.json`: `10.0.401`) | Web uygulaması, MVC denetleyicileri, Razor görünümleri, kimlik doğrulama, oran sınırı ve statik varlık (`MapStaticAssets`) sunumu. |
| **Microsoft SQL Server** | SQL Server / LocalDB (Docker: `2022-latest`) | İlişkisel veritabanı, birleşik yabancı anahtarlar, `rowversion` eşzamanlılık ve 7 adet koruma tetikleyicisi. |
| **Entity Framework Core (`SqlServer`, `Design`)** | `10.0.12` (`dotnet-ef`: `10.0.12`) | ORM veri erişimi, 34 adet şema migration dosyası ve şema betiği üretimi. |
| **ASP.NET Core Identity (`EntityFrameworkCore`)** | `10.0.16` | Üç rollü kimlik yönetimi, parola politikası, PBKDF2 parola özetleme, hesap kilidi ve güvenlik belirteçleri. |
| **SkiaSharp (+ Linux NativeAssets)** | `3.119.4` | Profil fotoğraflarının 300×400 JPEG olarak yeniden kodlanması ve güvenli görsel doğrulaması. |
| **MailKit** | `4.17.0` | Gerçek SMTP yapılandırıldığında TLS üzerinden e-posta gönderimi. |
| **System.Security.Cryptography.Pkcs** | `10.0.13` | Belge içerik ve kriptografik bileşen desteği. |
| **xUnit & `Microsoft.AspNetCore.Mvc.Testing`** | `2.9.3` / `10.0.12` | Birim, HTTP/MVC ve yalıtılmış SQL Server bütünlük testleri. |
| **ClamAV (`clamd`) + `CapYandal.TaramaIscisi`** | Haricî servis + `.NET 10` işçi | Karantinadaki PDF/DOCX dosyalarının `zINSTREAM` protokolüyle antivirüs taraması. |

---

## 5. Proje Klasör Yapısı

```text
.
├── README.md                              # Ana kurulum ve başvuru belgesi
├── UYGULAMAYI_AC.cmd / UYGULAMAYI_AC.ps1  # Windows tek tık yerel deneme başlatıcısı
├── global.json                            # .NET SDK 10.0.401 sabitlemesi
├── Dockerfile                             # Çok aşamalı web, migrate ve bootstrap imajı
├── compose.yaml / compose.demo.yaml       # SQL Server + Web + ClamAV + Demo kutusu kurulumu
├── .dockerignore / .env.example           # Docker dışlama ve örnek ortam değişkenleri
├── .gitignore                             # Sırlar, yerel çıktılar ve derleme dışlamaları
├── Docker/
│   └── Kurulum/                           # Docker ilk koordinatör oluşturma aracı
├── Gelistirme/
│   └── Veri/                              # Resmî müfredat ve katalog veri kaynakları
├── Uygulama/
│   ├── CapYandal.slnx                     # Çözüm dosyası
│   ├── .config/dotnet-tools.json          # Yerel dotnet-ef aracı bildirimi
│   ├── CapYandal.Web/                     # Ana ASP.NET Core MVC uygulaması
│   ├── CapYandal.TaramaIscisi/            # Ayrı ClamAV tarama işçisi
│   ├── CapYandal.Deneme/                  # Yerel örnek veri ve başlatıcı aracı
│   └── CapYandal.Tests/                   # xUnit ve yalıtılmış SQL test projesi
└── docs/
    ├── ARA_SINAV_SONRASI_GELISTIRMELER.md # Ara sınav sonrası geliştirmeler
    ├── VERITABANI.md                      # Veritabanı mimarisi ve Mermaid ER diyagramları
    ├── veritabani-sema.sql                # Boş veritabanı için üretilen SQL şema betiği
    ├── ORNEK_HESAPLAR_VE_SENARYOLAR.md    # Örnek hesaplar ve 23 özellik senaryosu
    ├── ONERILEN_KISA_UCTAN_UCA_SUNUM_AKISI.md # 10–15 dakikalık kısa uçtan uca akış
    ├── TEST_VE_GUVENLIK.md                # Testler, güvenlik ve bilinen algoritmalar
    ├── sunum-gorselleri/                  # Kişisel veri içermeyen ekran görüntüleri
    └── ornek-belgeler/                    # Deneme için sade PDF ve DOCX örnekleri
```

---

## 6. Hızlı Başlangıç ve Windows Kurulumu

### Gereksinimler
- Windows 10/11, **.NET SDK 10** (`10.0.401` veya uyumlu `10.0.x`), yerel **Microsoft SQL Server** (`lpc:localhost`, Windows kimlik doğrulaması; tek başına LocalDB bu varsayılan bağlantıyı sağlamayabilir) ve yerel HTTPS geliştirme sertifikası (`dotnet dev-certs https --trust`).

### Tek Adımda Çalıştırma
1. Proje kökündeki **`UYGULAMAYI_AC.cmd`** dosyasına çift tıklayın (veya PowerShell’de `.\UYGULAMAYI_AC.ps1` çalıştırın; geniş inceleme verisi için `.\UYGULAMAYI_AC.ps1 -IncelemeSenaryolari`).
2. İlk açılışta ayrı bir yerel veritabanı (`output/yerel-deneme`) hazırlanır, migration’lar uygulanır ve örnek hesaplar oluşturulur.
3. Terminal açık kaldığı sürece uygulama **`https://localhost:7298/Hesap/Giris`** adresinde çalışır.
4. Oluşturulan yerel örnek hesapların giriş bilgileri **`output/yerel-deneme/GIRIS_BILGILERI.html`** dosyasında otomatik hazırlanır.

---

## 7. Docker Kurulumu ve İmaj Bilgileri

Projede çok aşamalı [`Dockerfile`](Dockerfile), [`compose.yaml`](compose.yaml), Demo Gelen Kutusu ek yapılandırması [`compose.demo.yaml`](compose.demo.yaml), [`.dockerignore`](.dockerignore) ve [`.env.example`](.env.example) yer alır.

### Servisler ve Kalıcılık
- **`db` (`mcr.microsoft.com/mssql/server:2022-latest`):** Sağlık kontrollü (`sqlcmd SELECT 1`) SQL Server; veriler `sql` adlı kalıcı hacimde tutulur.
- **`migrate` (`capyandal-migrate:yerel`):** Veritabanı sağlıklı olunca EF Core migration’larını uygular.
- **`bootstrap` (`capyandal-bootstrap:yerel`, profil: `kurulum`):** Boş veritabanında ilk koordinatör hesabını ve başlangıç dönemini oluşturur.
- **`web` (`capyandal-web:yerel`):** ASP.NET Core uygulaması (`https://localhost:8080`), yüklenen belgeler ve koruma anahtarları `belgeler` (`/data`) kalıcı hacminde saklanır.
- **`clamav` (`clamav/clamav:stable`):** `web` servisiyle aynı ağ ad alanında port `3310` üzerinden antivirüs taraması sağlar.

### Komutlar
```powershell
# 1. Örnek ortam dosyasını kopyalayın ve güçlü parolalar belirleyin
Copy-Item .env.example .env

# 2. Yerel HTTPS sertifikasını oluşturun (.env içindeki DOCKER_HTTPS_PASSWORD ile aynı parola)
dotnet dev-certs https -ep ./localhost.pfx -p "<sertifika-parolasi>"

# 3. Üç yerel imajı derleyin, veritabanını/kataloğu hazırlayın ve ilk koordinatörü oluşturun
docker compose --profile kurulum build
docker compose --profile kurulum run --rm bootstrap

# 4. Uygulamayı Demo Gelen Kutusu etkin olarak başlatın
docker compose -f compose.yaml -f compose.demo.yaml up -d

# Durdurma ve verileri koruyarak yeniden başlatma (hacimler silinmez)
docker compose stop
docker compose -f compose.yaml -f compose.demo.yaml up -d
```

### İmaj Teslim Önerisi
İmajları dış bir kayıt defterine (Docker Hub vb.) yüklemeden çevrimdışı arşiv olarak teslim etmek için derleme sonrası `docker save -o capyandal-imajlar.tar capyandal-web:yerel capyandal-migrate:yerel capyandal-bootstrap:yerel` komutuyla tek arşiv üretilip hedef makinede `docker load -i capyandal-imajlar.tar` ile yüklenebilir.

> **Doğrulama Notu (16–17 Aralık 2026):** Yukarıdaki komut sırası Docker Desktop (`29.10.1`) üzerinde yalıtılmış bir compose projesinde baştan sona çalıştırıldı: `capyandal-web:yerel`, `capyandal-migrate:yerel` ve `capyandal-bootstrap:yerel` imajları derlendi (`RC=0`), SQL Server 2022 sağlık kontrolü (`healthy`), `migrate` (`Exited 0`), `bootstrap` (`RC=0`, ilk koordinatör + etkin dönem + resmî `2026–2027` ders kataloğu), `web` (`HTTPS 200`), `clamav` (`healthy`, temiz PDF/DOCX kabul + EICAR test imzalı DOCX reddi), Demo Gelen Kutusu üzerinden 3 rol girişi ve `docker compose stop` / `up -d` sonrası veritabanı ile `/data` dosya kalıcılığı doğrulandı.

---

## 8. Veritabanı Kurulumu

Uygulama 45 temel tablo (`__EFMigrationsHistory` ile 46), 34 EF Core migration, 90 yabancı anahtar ve 7 SQL koruma tetikleyicisi kullanır. Boş veritabanı `dotnet ef database update` veya doğrudan [`docs/veritabani-sema.sql`](docs/veritabani-sema.sql) betiğiyle oluşturulabilir.

Tablolar, yabancı anahtarlar, tetikleyiciler, sürümleme mantığı ve Mermaid ER diyagramları için: [`docs/VERITABANI.md`](docs/VERITABANI.md).

---

## 9. Örnek Hesaplara Erişim

- **Yerel kurulumda:** `UYGULAMAYI_AC.cmd` çalıştırıldığında `output/yerel-deneme/GIRIS_BILGILERI.html` dosyası otomatik üretilir; hoca ek bir dosya istemeden `koordinator`, `bolum.baskani` ve örnek öğrenci hesaplarıyla giriş yapabilir.
- **23 özellik için örnek öğrenci eşleşmesi ve canlı hesap durum özeti:** [`docs/ORNEK_HESAPLAR_VE_SENARYOLAR.md`](docs/ORNEK_HESAPLAR_VE_SENARYOLAR.md).

---

## 10. Demo Gelen Kutusu ve E-posta Akışı

Sunum ve yerel inceleme ortamlarında harici SMTP yapılandırmadan tüm davet ve doğrulama akışlarının denenebilmesi için **Demo Gelen Kutusu** geliştirdim (`EpostaGonderimi__Etkin=false` ve `EpostaGonderimi__DemoSunumKullaniciAdi` etkin olduğunda açılır):

1. **Öğrenci İletileri:** Koordinatör `Öğrenciler` (`/Panel/Ogrenciler`) ekranındaki **Demo Gelen Kutusu** bağlantısına tıklar.
2. **Daveti Bulma ve İlk Şifre:** Öğrenci numarasıyla filtreleyerek davet satırını bulur; **Şifremi oluştur** bağlantısı çıkış yapılmış oturumda açılır ve öğrenci kendi şifresini belirleyerek giriş yapar.
3. **Personel Davetleri:** `Hesap Yönetimi` (`/Panel/HesapYonetimi`) ekranındaki personel davet bağlantısı üzerinden yeni personel davetleri izlenir (`EpostaGonderimi__DemoPersonelDaveti=true`).
4. **Kişisel E-posta Doğrulaması:** Öğrenci `/Hesap/Kurulum` ekranından kişisel iletişim adresi eklediğinde veya değiştirdiğinde doğrulama iletisi Demo Gelen Kutusunda hazırlanır; yeni adres önceki bağlantıyı geçersiz kılar.
5. **Gerçek SMTP Ayrımı:** Gerçek e-posta teslimi için `MailKit` tabanlı `SmtpEpostaGonderici` hazırdır; ancak canlı sunumda ve yerel denemede harici SMTP yapılandırılmamıştır. Demo Gelen Kutusu gerçek SMTP teslimi yerine geçmez.

---

## 11. Önerilen Kısa Uçtan Uca Uygulama Akışı

10–15 dakikalık tam sunum ve değerlendirme akışı (öğrenci ekleme → Demo Gelen Kutusu → ilk şifre → ders seçimi → dolu kontenjan → iade/onay/kilit → evrak → sohbet → not takibi → bölüm başkanı → işlem geçmişi): [`docs/ONERILEN_KISA_UCTAN_UCA_SUNUM_AKISI.md`](docs/ONERILEN_KISA_UCTAN_UCA_SUNUM_AKISI.md).

---

## 12. Ekran Görüntüleri ve Örnek Belgeler

Kişisel veri, parola ve özel bağlantı içermeyen seçilmiş ekran görüntüleri (`docs/sunum-gorselleri/`):

| Masaüstü (1366 px) | Mobil Tarayıcı (390 px) |
| :---: | :---: |
| ![Giriş Ekranı Masaüstü](docs/sunum-gorselleri/giris-ekrani-masaustu.png) | ![Giriş Ekranı Mobil](docs/sunum-gorselleri/giris-ekrani-mobil-tarayici.png) |
| ![Şifre Değiştirme Masaüstü](docs/sunum-gorselleri/sifre-degistirme-masaustu.png) | ![Şifre Değiştirme Mobil](docs/sunum-gorselleri/sifre-degistirme-mobil-tarayici.png) |
| ![Dokümanlar Masaüstü](docs/sunum-gorselleri/dokumanlar-masaustu.png) | ![Dokümanlar Mobil](docs/sunum-gorselleri/dokumanlar-mobil-tarayici.png) |
| ![Not Takibi ve Protokol Masaüstü](docs/sunum-gorselleri/not-takibi-ve-protokol-masaustu.png) | ![Protokole Göre Ders Takibi Mobil](docs/sunum-gorselleri/protokol-ders-takibi-mobil-tarayici.png) |

Belge yükleme ve sohbet eki denemeleri için resmî/imzalı izlenimi vermeyen, kişisel verisiz örnek dosyalar:
- [`docs/ornek-belgeler/Ornek-Ders-Kayit-Belgesi.pdf`](docs/ornek-belgeler/Ornek-Ders-Kayit-Belgesi.pdf)
- [`docs/ornek-belgeler/Ornek-Sohbet-Eki.pdf`](docs/ornek-belgeler/Ornek-Sohbet-Eki.pdf)
- [`docs/ornek-belgeler/Ornek-Dilekce-Taslagi.docx`](docs/ornek-belgeler/Ornek-Dilekce-Taslagi.docx)

---

## 13. Testlerin Çalıştırılması ve Güvenlik

```powershell
# Derleme ve birim testleri
dotnet test Uygulama/CapYandal.slnx -c Release

# Gerçek SQL Server bütünlük testleri (her test ayrı geçici veritabanı kullanır)
$env:CAPYANDAL_SQL_TESTLERI = "1"
dotnet test Uygulama/CapYandal.Tests/CapYandal.Tests.csproj -c Release

# Bağımlılık güvenlik denetimi
dotnet list Uygulama/CapYandal.slnx package --vulnerable --include-transitive
```

Tüm test araçları, güvenlik kontrolleri ve doğrulanmış sonuçlar için: [`docs/TEST_VE_GUVENLIK.md`](docs/TEST_VE_GUVENLIK.md).

---

## 14. Kullanılan Bilinen Algoritmalar (Özet)

- **PBKDF2-HMAC-SHA512** *(ASP.NET Core Identity `PasswordHasher` varsayılan V3)*: Kullanıcı parolalarının tek yönlü özetlenerek saklanması.
- **SHA-256** (`SHA256.HashData`): Yüklenen belgeler, sohbet ekleri ve profil fotoğraflarında **bütünlük doğrulaması** ve tarama işçisi anahtar doğrulaması *(antivirüs taraması değildir)*.
- **Sabit Zamanlı Karşılaştırma** (`CryptographicOperations.FixedTimeEquals`): Anahtar ve belirteç özetlerinin zamanlama sızıntısız karşılaştırılması.
- **CSPRNG** (`RandomNumberGenerator.GetBytes`): 32 baytlık kriptografik oturum anahtarları ve güvenlik belirteçleri.
- **ASP.NET Core Data Protection** *(Encrypt-then-MAC: `AES-256-CBC` simetrik şifreleme + `HMACSHA256` bütünlük doğrulaması)*: Oturum çerezi (`__Host-CapYandal`), antiforgery belirteci, Identity belirteçleri ve süreli Demo Gelen Kutusu çerezinin korunması.
- **Brotli & Gzip** (`MapStaticAssets`): Statik CSS/JS varlıklarının sıkıştırılması.
- **ClamAV İmza Taraması (`zINSTREAM`)**: Karantinadaki dosyaların zararlı içerik taraması.

Ayrıntılı kaynak eşleştirmesi: [`docs/TEST_VE_GUVENLIK.md#3-kullanılan-bilinen-algoritmalar`](docs/TEST_VE_GUVENLIK.md#3-kullanılan-bilinen-algoritmalar).

---

## 15. Belge Güvenliği, ClamAV ve Çalışma Koşulları

- **Sunucu İçi Kontroller:** PDF ve DOCX yüklemelerinde izin verilen tür, 10 MB boyut sınırı, yapısal biçim doğrulaması, SHA-256 bütünlük kaydı ve öğrenci sahiplik/yetki sınırı her zaman sunucuda uygulanır.
- **Karantina ve `CapYandal.TaramaIscisi`:** Canlı sunucuda paylaşımlı barındırma nedeniyle `BelgeTaramasi__IsciAnahtariSha256` (32 baytlık rastgele anahtarın hex SHA-256 özeti) ile karantina modu kullanılır. İşçi makinesinde güncel imzalı `clamd` servisi çalışır ve şu ortam değişkenleriyle başlatılır (bu değerler kaynak koda veya GitHub’a yazılmaz):
  - `CAPYANDAL_TARAMA_SITE`: HTTPS site kökü
  - `CAPYANDAL_TARAMA_PORTU`: Yerel `clamd` TCP portu
  - `CAPYANDAL_TARAMA_ANAHTARI`: 64 karakterlik hex makine anahtarı
  - Çalıştırma: `dotnet run --project Uygulama/CapYandal.TaramaIscisi`
- **Canlı Çalışma Koşulu ve Sınırlamalar:**
  - Canlı site **SmarterASP** üzerinde barındırılmaktadır; mevcut ClamAV tarama işçisi geliştiricinin yerel bilgisayarında çalışmaktadır.
  - **Bilgisayar kapalıyken** canlıya yeni yüklenen belgeler güvenlik taraması sonucu bekler ve tarama `Temiz` dönmeden açılmaz/indirilmez. Sürekli açık yetkili bir kurum sunucusu `Uygulama/CapYandal.TaramaIscisi` işçisini ve `clamd` servisini kesintisiz barındırabilir.
  - Hocanın canlı siteyi kullanmak için kendi bilgisayarına ClamAV kurması **gerekmez**. Yerel `UYGULAMAYI_AC.cmd` başlatıcısında antivirüs taraması varsayılan olarak kapalıdır; yerel antivirüslü gösterim için ClamAV ve tarama işçisi ayrıca yapılandırılır.
  - **Açık Kalan Kullanıcı / Altyapı Maddeleri:** Ev provası (`920260032`), sınıf gösterimi (`920260033`), fiziksel telefon testi, gerçek harici SMTP teslimi ve bilgisayar kapalıyken sürekli canlı belge taraması henüz gerçekleştirilmemiştir / kurum altyapısına bağlıdır.

---

### Üçüncü Taraf Lisanslar

Yerel olarak barındırılan açık kaynak yazı tiplerinin (Open Sans, Inter, JetBrains Mono, Montserrat) **SIL Open Font License (OFL)** bildirimleri `Uygulama/CapYandal.Web/wwwroot/fonts/` altında korunmuştur.

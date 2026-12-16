# Örnek Hesaplar ve Özellik Bazlı Deneme Senaryoları

Bu belgede, uygulamanın yerel Windows (`UYGULAMAYI_AC.cmd` / `UYGULAMAYI_AC.ps1 -IncelemeSenaryolari`) ve Docker kurulumlarında oluşturduğu örnek hesapları, otomatik üretilen verilerin kesin kapsamını ve her bir sistem özelliğinin yerel ortamda nasıl denenebileceğini açıkladım.

> **Gizlilik Notu:** Gerçek öğrenci verileri, canlı sunucu hesap envanteri, canlı parolalar, özel davet bağlantıları ve yerel çalışma raporları GitHub paketine eklenmemiştir; bu bilgiler yalnızca yetkili sunum ortamında ayrı özel dosyada tutulur.

---

## 1. Yerel Windows Kurulumunda Otomatik Oluşturulan Hesaplar ve Veriler

Proje kökündeki `UYGULAMAYI_AC.cmd` başlatıcısı (veya PowerShell’den `.\UYGULAMAYI_AC.ps1 -IncelemeSenaryolari`) ayrı bir yerel SQL Server veritabanı hazırlar ve giriş bilgilerini yalnızca o Windows kullanıcısına açık olan `output/yerel-deneme/` klasöründe üretir (`.gitignore` ile GitHub dışındadır):

- **Personel giriş bilgileri:** `output/yerel-deneme/GIRIS_BILGILERI.html`
  - `koordinator` — **Koordinatör** (tüm kayıt, onay, kural, dönem ve hesap yönetimi yetkileri)
  - `bolum.baskani` — **Bölüm Başkanı** (salt okunur izleme ve işlem geçmişi)
- **Öğrenci ilk şifre davetleri:** `output/yerel-deneme/POSTA_KUTUSU.html` (ve `EPOSTALAR.html`)
  - Yerel başlatıcı örnek öğrencilere hazır parola atamak yerine gerçek uygulamayla aynı **ilk şifre daveti** akışını üretir; inceleyici istediği öğrencinin davet bağlantısını açıp kendi şifresini belirleyerek öğrenci paneline girer.

### `UYGULAMAYI_AC.cmd` (Temel Mod) ile Otomatik Oluşan Öğrenciler

| Numara | Program Türü | Durum | Otomatik Hazırlanan İçerik (`DenemeBaslatici.cs`) |
| :--- | :--- | :--- | :--- |
| `900000101` | ÇAP | **Pasif / kapanmış** | Pasif ÇAP program görünümü ve işlem geçmişi örneği. |
| `900000102` – `900000105` | ÇAP | **Aktif** | Resmî `2026–2027` ÇAP müfredatı (`Makine Mühendisliği` / `Elektrik-Elektronik Mühendisliği`), bireysel örnek plan (`3301156 — Bilgisayar Mühendisliğine Giriş`) ve ilk şifre daveti. |
| `900000106` | Yan Dal | **Pasif / kapanmış** | Pasif Yan Dal program görünümü ve işlem geçmişi örneği. |
| `900000107` – `900000110` | Yan Dal | **Aktif** | `2026–2027` Yan Dal örnek ders havuzu, bireysel örnek plan ve ilk şifre daveti. |

### `.\UYGULAMAYI_AC.ps1 -IncelemeSenaryolari` ile Eklenen Otomatik Veriler (`IncelemeSenaryolari.cs`)

Bu parametreyle başlatıldığında yukarıdaki kayıtlara ek olarak:
1. ÇAP ve Yan Dal için varsayılan **GANO ve sayısal AKTS koşulları** (`171` / `135` AKTS) kaydedilir ve etkin dönemin **ders kayıt kapısı açılır**.
2. `900000101`–`900000110` için dönemlik **GANO kayıtları** otomatik eklenir:
   - **ÇAP:** `900000101`, `900000104` → ana dal `3,20` (**sağlıyor / yeşil**); `900000102`, `900000105` → ana dal `2,60` (**ilk düşme hakkı / sarı**); `900000103` → ana dal `2,30` (**alt sınır altı / kırmızı**).
   - **Yan Dal:** `900000107`, `900000109` → ana dal `3,10`, yan dal `2,40` (**sağlıyor**); `900000106`, `900000110` → ana dal `2,20`, yan dal `1,80` (**uyarı**); `900000108` → **GANO eklenmez** (*değerlendirme yok* görünümü).

> **Önemli Ayrım:** Yerel başlatıcılar (`UYGULAMAYI_AC.cmd` ve `-IncelemeSenaryolari`), geçmiş döneme ait başarısız olup tekrar geçilmiş ders (`FF → CB`), eksik not (`Not girilmedi`) veya eksik dönem sonu transkripti kayıtlarını **otomatik üretmez**. Bu senaryolar aşağıdaki tabloda gösterildiği gibi koordinatör ekranından birkaç saniyede oluşturulup doğrudan gözlenebilir; ayrıca canlı sunum ortamında ders gösterimi için önceden hazırlanmış ek örnek öğrenci geçmişleri bulunur.

---

## 2. Docker Kurulumunda Hesap ve Başlangıç Verisi

Docker ortamında `docker compose --profile kurulum run --rm bootstrap` komutu yalnızca `.env` dosyasında tanımlanan ilk `koordinator` hesabını, etkin akademik dönemi (`2026–2027 Güz`), resmî `2026–2027` ÇAP/Yan Dal müfredat şablonlarını, temel akademik koşulları ve açık ders kayıt kapısını oluşturur.

`compose.demo.yaml` ile başlatıldığında koordinatör `/PersonelHesap` ekranından Bölüm Başkanı, `/OgrenciKayit/Ekle` ekranından yeni öğrenci ekleyip davet bağlantılarını doğrudan `/DemoGelenKutusu` üzerinden açarak üç rolün tamamını deneyebilir.

---

## 3. Tüm Özellikler İçin Yerel Deneme Senaryoları Tablosu (23 Özellik)

Aşağıdaki tabloda her özelliğin yerel kurulumda **otomatik hazır mı**, yoksa **koordinatör/öğrenci adımıyla mı** denendiğini açıkça ayırdım:

| # | Özellik / Senaryo | Yerel Hazırlık Durumu | Kullanılacak Hesap ve Ekran | Adım ve Gözlenecek Sonuç |
| :---: | :--- | :--- | :--- | :--- |
| 1 | **ÇAP ve Yan Dal karşılaştırması** | **Otomatik hazır** (`-IncelemeSenaryolari`) | `koordinator` → `/Panel/Ogrenciler`, `900000102` (ÇAP) & `900000107` (Yan Dal) | Farklı müfredat havuzları, GANO eşikleri ve kredi/AKTS koşulları. |
| 2 | **Aktif ve pasif (kapanmış) programlar** | **Otomatik hazır** | `koordinator` → `/Panel/Ogrenciler` (`900000101` ÇAP pasif, `900000106` Yan Dal pasif) | Pasif filtreleme ve kapanmış programlarda salt okunur tarihçe. |
| 3 | **GANO ve akademik koşul uyarıları** | **Otomatik hazır** (`-IncelemeSenaryolari`) | `koordinator` → `/Panel/OgrenciAyrintisi`: `900000104` (yeşil), `900000102` (sarı), `900000103` (kırmızı), `900000108` (GANO yok), `900000110` (Yan Dal uyarı) | Kaynaklı GANO geçmişi ve açılır `Dayanak` / `Açıklama` ile koşul sonucu. |
| 4 | **Geçmiş dönem ders ve not girişi** | **Koordinatör adımıyla** *(kabul yılı ≤ önceki dönem olan öğrenciyle)* | `koordinator` → `/OgrenciKayit/Ekle` (`2025–2026 Güz` kabul) → `/Panel/DersNotTakibi` (`Geçmiş ders ve notlar`) | Geçmiş döneme ders ve not eklenerek `Ders Takibi` ve `Ders Geçmişi` güncellenir. |
| 5 | **Tamamlanan ve kalan dersler (Kr/AKTS)** | **Koordinatör adımıyla** *(4. adım sonrası)* | `koordinator` / Öğrenci → `/Panel/OgrenciAyrintisi` (`Ders Takibi`), `/Panel/DersGecmisi` | Onaylı geçti/muaf ders toplamları ile kalan yükümlülüklerin görünümü. |
| 6 | **Başarısız ders ve tekrar alıp geçme** | **Koordinatör adımıyla** *(yerelde otomatik oluşmaz)* | `koordinator` → `/Panel/DersNotTakibi`: `2025–2026 Güz` için `3301156` (`38 / FF / Kaldı`), ardından `2025–2026 Bahar` için `3301156` (`72 / CB / Geçti`) | Aynı dersin iki denemesi ayrı satırda görünür; kredi/AKTS toplamına yalnız bir kez sayılır. |
| 7 | **Eksik not (Not girilmedi)** | **Koordinatör adımıyla** *(yerelde otomatik oluşmaz)* | `koordinator` → `/Panel/DersNotTakibi`: geçmiş dönem dersi not girilmeden (`Alındı`) kaydedilir | `Alındı / Not girilmedi` durumu görünür ve tamamlanan toplama katılmaz. |
| 8 | **Protokollü ve protokolsüz öğrenci** | **Otomatik hazır** (`900000102` bireysel planlı) + yeni öğrenciyle protokolsüz | `koordinator` → `/Panel/DersGecmisi` | Protokollü öğrencide yükümlülük tablosu (`3301156 — …`); protokolsüzde açılır atama paneli. |
| 9 | **Öğrenciye özel ders ekleme/çıkarma** | **Koordinatör adımıyla** | `koordinator` → `/Panel/OnayTakip` (onaylı liste üzerinde) | Gerekçeli ekleme/çıkarma ve daha önce geçilmiş notların korunması. |
| 10 | **Katalog ve müfredat düzenleme** | **Otomatik hazır** | `koordinator` → `/Panel/Dokumanlar` (`Ders Katalogları`) | Ders ekleme, güncelleme, pasife alma ve geçmiş kayıtların korunması. |
| 11 | **Seçmeli kontenjanın dolması** | **Koordinatör + Öğrenci adımıyla** | `koordinator` → `/Panel/AkademikKosullar` (`3301575` kontenjanı `1`), Öğrenci → `/Panel/DersKaydi` | Dolu seçmeli seçim penceresinden gizlenir; eşzamanlı istekte `HTTP 409`. |
| 12 | **Ders kaydı, iade, onay ve kilit** | **Öğrenci + Koordinatör adımıyla** (`900000102`) | `POSTA_KUTUSU.html` ile `900000102` şifre belirler → `/Panel/DersKaydi` ↔ `/Panel/OnayTakip` | Gerekçeli iade, ders değişikliği, yeniden gönderim, kesin onay ve düzenleme kilidi. |
| 13 | **Eksik dönem sonu transkripti** | **Koordinatör adımıyla** *(yerelde otomatik oluşmaz)* | Geçmiş dönem onaylı ders kaydı eklenen öğrenci → `/Panel/DersNotTakibi` (alt tablo) | Transkript yokken alt tabloda görünür; `ÇAP/Yan Dal transkripti` yüklenince listeden çıkar. |
| 14 | **Belge yükleme, ret ve yeni sürüm** | **Öğrenci + Koordinatör adımıyla** | Öğrenci (`900000102`) → `/Panel/Evrak` (`docs/ornek-belgeler/Ornek-Ders-Kayit-Belgesi.pdf`) ↔ Koordinatör | Gerekçeli ret, eski sürümün arşivde korunması ve yeni sürümün onaylanması. |
| 15 | **Ek belge isteme** | **Koordinatör + Öğrenci adımıyla** | `koordinator` → `/Panel/OgrenciAyrintisi` → Öğrenci `/Panel/Evrak` | Ek belge isteği oluşturma, yükleme ve onay döngüsü. |
| 16 | **Doküman arşivleme ve geri alma** | **Otomatik hazır** | `koordinator` → `/Panel/Dokumanlar` (`docs/ornek-belgeler/Ornek-Dilekce-Taslagi.docx`) | Arşive alma, öğrencinin arşivliye erişememesi (`404`) ve geri çıkarma. |
| 17 | **Kayıt dondurma ve mazeretli kayıt** | **Koordinatör adımıyla** | `koordinator` → `/Panel/OgrenciAyrintisi` (`Dönem İzinleri`) | İzin/dondurma kaydı, ardışık devamsızlık hesabının kesilmesi ve mazeretli ders kaydı. |
| 18 | **Akademik koşul ekleme, değiştirme ve kaldırma** | **Otomatik hazır** (`-IncelemeSenaryolari`) | `koordinator` → `/Panel/AkademikKosullar` | Yeni kural sürümü oluşturma, iki aşamalı kaldırma onayı ve eski sürümlerin korunması. |
| 19 | **Dönem ilerletme ve güvenli geri alma** | **Otomatik hazır** | `koordinator` → `/Panel/AkademikKosullar` (`Akademik Dönem`) | Yeni döneme geçiş ve bağlı kayıt yoksa önceki döneme güvenli dönüş. |
| 20 | **Mezuniyet, sertifika ve kayıt kapatma** | **Koordinatör adımıyla** | `koordinator` → `/Panel/OgrenciAyrintisi` (`Program Kararı`) | Gerekçeli karar; sistem yalnız uyarı verir, son karar koordinatördedir. |
| 21 | **Kişisel e-posta doğrulaması** | **Öğrenci adımıyla** (`900000102`) | Öğrenci → `/Hesap/Kurulum`, doğrulama bağlantısı → `POSTA_KUTUSU.html` / `/DemoGelenKutusu` | Adres ekleme/değiştirme, eski bağlantının iptali ve doğrulama durumu. |
| 22 | **Şifre değiştirme ve eski oturum iptali** | **Öğrenci / Personel adımıyla** | İki ayrı tarayıcı oturumu → `/Hesap/ParolaDegistir` | İlk açılışta şifre kuralları görünür; değişiklik sonrası eski oturumlar kapanır. |
| 23 | **Personel görev devri, yetki sınırları ve işlem geçmişi** | **Otomatik hazır** | `bolum.baskani` → `/Panel/Ogrenciler`, `/IslemGecmisi`; `koordinator` → `/PersonelHesap` | Salt okunur inceleme, yazma uçlarında `/Hesap/Yetkisiz`, görev devrinde eski oturumun kapanması ve silinemez denetim geçmişi. |

---

## 4. Canlı Sunum Ortamı Notu

Canlı uygulama (`https://mehmetbugratekin-001-site1.ftempurl.com`) sunum gösterimi için önceden hazırlanmış ek örnek öğrenci geçmişlerini içerir. Canlı hesap kullanıcı adları ve parolaları gizlilik gereği GitHub deposu dışında ayrı özel listede saklanır; `920260032` (ev provası) ve `920260033` (sınıf gösterimi) numaraları sunumdaki canlı kayıt akışı için boş tutulmuştur.

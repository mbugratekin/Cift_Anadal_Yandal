# Önerilen Kısa Uçtan Uca Uygulama Akışı (10–15 Dakika)

Bu rehber, Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Çift Anadal (ÇAP) ve Yan Dal (YDP) Öğrenci Takip Otomasyonunun tüm ana iş akışlarını yaklaşık **10–15 dakikada** uçtan uca göstermek için hazırladığım adım adım kılavuzdur.

- **Canlı Uygulama:** `https://mehmetbugratekin-001-site1.ftempurl.com`
- **Yerel Uygulama (`UYGULAMAYI_AC.cmd`):** `https://localhost:7298/Hesap/Giris`
- **Etkin Dönem (Canlıda Değiştirilmez):** `2026–2027 Güz`
- **Ayrılmış Boş Numaralar:** `920260032` (Ev Provası) ve `920260033` (Sınıf Gösterimi) — her ikisi de kendi gösteriminden önce boş bırakılır.
- **Örnek Belge Dosyaları:** [`docs/ornek-belgeler/`](ornek-belgeler/) içindeki [`Ornek-Ders-Kayit-Belgesi.pdf`](ornek-belgeler/Ornek-Ders-Kayit-Belgesi.pdf), [`Ornek-Sohbet-Eki.pdf`](ornek-belgeler/Ornek-Sohbet-Eki.pdf) ve [`Ornek-Dilekce-Taslagi.docx`](ornek-belgeler/Ornek-Dilekce-Taslagi.docx) dosyalarını kullanabilirsiniz.

---

## 1. İki Ayrı Gösterim Profili

| Alan | Ev Provası | Sınıf Gösterimi |
| :--- | :--- | :--- |
| **Öğrenci Numarası** | `920260032` | `920260033` |
| **Adı Soyadı (Kurmaca)** | `Örnek Öğrenci Bir` | `Örnek Öğrenci İki` |
| **Program Türü** | `Çift Anadal` | `Çift Anadal` |
| **Kaynak Ana Dal** | `Elektrik-Elektronik Mühendisliği` | `Makine Mühendisliği` |
| **Kabul Dönemi** | `2026–2027 Güz` | `2026–2027 Güz` |
| **Dolu Seçmeli Örneği (Ön Koşul)** | `3301575 İLERİ DİJİTAL SİSTEMLER` (`1 / 1`) | `3301575 İLERİ DİJİTAL SİSTEMLER` (`1 / 1`) |
| **Alternatif Seçmeli (Boş)** | `3301561 SİNYAL İŞLEME` | `3301562 TASARIM DESENLERİ` |
| **Zorunlu Ders** | `3301156 BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ` | `3301156 BİLGİSAYAR MÜHENDİSLİĞİNE GİRİŞ` |

---

## 2. Adım Adım Ana Uygulama Akışı

### Adım 1 — Öğrenci Ekleme
- **Rol:** Koordinatör (`koordinator`)
- **Örnek Öğrenci:** `920260032` (Ev) / `920260033` (Sınıf)
- **Menü ve Ekran:** `Öğrenciler` → `/Panel/Ogrenciler` → `/OgrenciKayit/Ekle`
- **Tıklanacak Düğme:** `Öğrenci ekle` → formu doldur → `Öğrenciyi ekle`
- **Girilecek Örnek Bilgiler:** Tablodaki öğrenci numarası, kurmaca ad-soyad, önce `Program türü = Çift Anadal`, ardından `Ana dal`, `Kabul yılı = 2026`, `Yarıyıl = Güz`.
- **Beklenen Sonuç:** Öğrenci kaydı oluşur, uygun müfredat otomatik bağlanır ve ilk şifre daveti hazırlanır.
- **Ön Koşul / Ortam:** Numaranın henüz kayıtlı olmaması. **Canlı veya Yerel.**

### Adım 2 — Demo Gelen Kutusu ve İlk Şifre Oluşturma
- **Rol:** Koordinatör → Öğrenci (çıkış yapılmış oturum veya ayrı tarayıcı profili)
- **Örnek Öğrenci:** `920260032` / `920260033`
- **Menü ve Ekran:** `Öğrenciler` sayfası üstündeki `Demo Gelen Kutusu` bağlantısı → `/DemoGelenKutusu` → `/Hesap/ParolaOlustur`
- **Tıklanacak Düğme:** Öğrenci numarası ile ara → davet satırında `Şifremi oluştur` → şifre alanlarını doldur → `Şifremi oluştur`
- **Girilecek Örnek Bilgiler:** 8–20 karakter, en az bir büyük/küçük harf, rakam ve özel karakter içeren, boşluk ve öğrenci numarası/adı içermeyen güçlü bir yerel şifre.
- **Beklenen Sonuç:** İlk şifre belirlenir, kurumsal e-posta doğrulaması tamamlanır, davet tek kullanımlık olarak kapanır ve `/Hesap/Giris` açılır.
- **Ön Koşul / Ortam:** Demo Gelen Kutusu etkin olmalı (`EpostaGonderimi__Etkin=false`). **Canlı veya Yerel.**

### Adım 3 — Öğrenci Girişi
- **Rol:** Öğrenci (`920260032` / `920260033`)
- **Menü ve Ekran:** `/Hesap/Giris` → `/Panel/Ogrenci`
- **Tıklanacak Düğme:** `GİRİŞ`
- **Girilecek Örnek Bilgiler:** Öğrenci numarası + Adım 2’de belirlenen şifre.
- **Beklenen Sonuç:** Öğrenci ana ekranında kendi program bilgileri, `Ders Takibi` ve `Akademik Koşul Sonuçları` görüntülenir.
- **Ortam:** **Canlı veya Yerel.**

### Adım 4 — Ders Seçimi, Dolu Kontenjan Kontrolü, Alternatif Ders ve Onaya Gönderme
- **Rol:** Öğrenci (`920260032` / `920260033`)
- **Menü ve Ekran:** `Ders Kaydı` → `/Panel/DersKaydi`
- **Tıklanacak Düğme:** `Ders Seç` → arama kutusu → `+` ile ders ekle → `Seçimi tamamla` → `Onaya gönder`
- **Girilecek Örnek Bilgiler:**
  1. *(Dolu kontenjan ön koşulu etkinse)* Arama kutusuna `3301575` yazılır → dolu seçmeli gizlendiği için `"Seçilebilecek ders bulunamadı."` mesajı görülür.
  2. Zorunlu ders `3301156` ve boş kontenjanlı alternatif seçmeli (**Ev:** `3301561`, **Sınıf:** `3301562`) eklenip onaya gönderilir.
- **Beklenen Sonuç:** Liste `Onay bekliyor` durumuyla koordinatöre iletilir.
- **Ön Koşul / Ortam:** Canlıda tüm seçmeliler varsayılan `Sınır yok` durumundadır; canlı kontenjanı değiştirmeden dolu kontenjan göstermek için **Yerel** ortam kullanılır, normal ders seçimi **Canlı veya Yerel**de yapılır.

### Adım 5 — Koordinatör Gerekçeli İade, Öğrenci Yeniden Gönderimi, Kesin Onay ve Kilit
- **Rol:** Koordinatör → Öğrenci → Koordinatör → Öğrenci
- **Menü ve Ekran:** Koordinatör `Onay Takip` (`/Panel/OnayTakip`) ↔ Öğrenci `Ders Kaydı` (`/Panel/DersKaydi`)
- **Tıklanacak Düğme:**
  1. Koordinatör öğrenciyi seçer → `Düzeltmeye gönder` → gerekçe yazar → `Kararı kaydet`.
  2. Öğrenci gerekçeyi görür, listeyi düzenler → `Onaya gönder`.
  3. Koordinatör listeyi inceler → `Onayla` → `Kararı kaydet`.
- **Girilecek Örnek Bilgiler:** Gerekçe: `"Seçmeli ders yerine müfredattaki diğer teknik seçmeliyi ekleyin."`
- **Beklenen Sonuç:** Onay sonrası öğrenci ekranında ders seçimi kilitlenir, durum `Kaydedildi / Onaylandı` olur ve her aşama sürüm geçmişine yazılır.
- **Ortam:** **Canlı veya Yerel.**

### Adım 6 — Evrak Yükleme, Tarama, Önizleme ve Koordinatör Onayı
- **Rol:** Öğrenci → Koordinatör
- **Örnek Öğrenci:** `920260032` / `920260033`
- **Menü ve Ekran:** `Evraklar` (`/Panel/Evrak`)
- **Tıklanacak Düğme:** Dosya seç ([`Ornek-Ders-Kayit-Belgesi.pdf`](ornek-belgeler/Ornek-Ders-Kayit-Belgesi.pdf)) → tür seç (`Ders kayıt formu` / `Diğer belge`) → `Yükle` → tarama tamamlanınca PDF aç/indir → Koordinatör `Onayla` (veya gerekçeli `Reddet`).
- **Beklenen Sonuç:** Dosya karantina taramasından `Temiz` geçtikten sonra açılır/indirilir; koordinatör kararı ve belge sürümleri saklanır.
- **Ön Koşul / Ortam:** Canlıda yerel ClamAV işçisi bilgisayar açıkken ~3 saniyede tarar; yerel başlatıcıda (`UYGULAMAYI_AC.cmd`) antivirüs kapalıdır, tür/boyut/yapı kontrolü uygulanır. **Canlı veya Yerel.**

### Adım 7 — Ekli Sohbet
- **Rol:** Öğrenci ↔ Koordinatör
- **Menü ve Ekran:** `Sohbet` (`/Panel/Sohbet`)
- **Tıklanacak Düğme:** Mesaj yaz + dosya ekle ([`Ornek-Sohbet-Eki.pdf`](ornek-belgeler/Ornek-Sohbet-Eki.pdf)) → `Gönder`
- **Girilecek Örnek Bilgiler:** `"Ders kayıt belgesini yükledim, kontrol edebilir misiniz?"`
- **Beklenen Sonuç:** Mesaj ve PDF eki kalıcı olarak kaydedilir; okunmamış bildirim sayacı güncellenir; başka öğrenciler bu yazışmayı göremez.
- **Ortam:** **Canlı veya Yerel.**

### Adım 8 — Not Takibi, Çoklu Deneme ve Protokol İncelemesi
- **Rol:** Koordinatör
- **Örnek Öğrenci:** `900000201` (geçmiş dönemli, çoklu denemeli ve protokollü öğrenci; yeni kayıt `920260032`/`920260033` için kabul öncesi dönem yoktur)
- **Menü ve Ekran:** `Not Takibi` (`/Panel/DersNotTakibi`) → `900000201` satırını aç (`/Panel/DersGecmisi`)
- **Tıklanacak Düğme:** Dönem tablolarını ve alttaki `Protokole Göre Ders Takibi` tablosunu incele.
- **Beklenen Sonuç:** `3301156` dersinin `2025–2026 Güz` (`38 / FF / Kaldı`) ve `2025–2026 Bahar` (`72 / CB / Geçti`) denemeleri ayrı görünür; tamamlanan toplam `6 ders / 20,5 Kredi / 25 AKTS` ve protokol tablosu (`3301156 — Bilgisayar Mühendisliğine Giriş`) net izlenir.
- **Ortam:** **Canlı** *(veya yerel `-IncelemeSenaryolari`)*.

### Adım 9 — Bölüm Başkanı (Salt Okunur) ve Değiştirilemez İşlem Geçmişi
- **Rol:** Bölüm Başkanı (`bolum.baskani`)
- **Menü ve Ekran:** `Öğrenciler` (`/Panel/Ogrenciler`) → öğrenci kartı → `İşlem Geçmişi` (`/IslemGecmisi`)
- **Tıklanacak Düğme:** Öğrenci ayrıntısını ve `İşlem Geçmişi` sayfasını aç (filtrele).
- **Beklenen Sonuç:** Bölüm Başkanı tüm kayıtları, ders/not/belge durumlarını ve işlem geçmişini (kim, ne zaman, eski/yeni değer) eksiksiz görür; ancak hiçbir ekleme, onay, protokol atama veya değişiklik düğmesine sahip değildir.
- **Ortam:** **Canlı veya Yerel.**

---

## 3. Ana Akışa Eklenebilecek Kısa Senaryolar

- **Dönem ilerletme/geri alma, genel akademik koşul sürümü değiştirme, eksik dönem sonu transkripti, personel görev devri ve kalıcı mezuniyet/sertifika kararları:** Canlı veriyi ve etkin dönemi (`2026–2027 Güz`) etkilememek için **yalnızca yerel ortamda** gösterilir. Tüm 23 ek özellik için uygun örnek öğrenci eşleşmesi [`docs/ORNEK_HESAPLAR_VE_SENARYOLAR.md`](ORNEK_HESAPLAR_VE_SENARYOLAR.md) belgesindedir.

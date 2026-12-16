# Gerçek uygulamada kalıcı yerel deneme

Proje kökündeki `UYGULAMAYI_AC.cmd` dosyasına çift tıklayın. Kaynak uygulamanın kendi Razor ekranları ve servisleri Kestrel üzerinde açılır; ekran görüntüsü galerisi değildir. Terminal açık kalmalı; Ctrl+C durdurur. Aynı başlatıcı tekrar çalıştırıldığında mevcut hesaplar, ders listeleri ve işlem geçmişi korunur.

Adres: `https://localhost:7298/Hesap/Giris`. Normal geliştirme adresi 7198 ve statik galeri 5279'dan ayrıdır. SQL Server ve .NET SDK bu bilgisayarda kurulu olmalıdır. Gerekirse geliştirme HTTPS sertifikasına yalnız kendi bilgisayarınızda `dotnet dev-certs https --trust` komutuyla güvenin; uygulamanın HTTPS/CSRF/yetki kontrollerini kapatmayın.

Başlangıçta doğrudan `https://localhost:7298/Hesap/Giris` açılır. Özel `output/yerel-deneme/BASLANGIC.html` dosyasında personel deneme hesapları ve yönergeler bulunur; gerektiğinde elle açılır. Bu dosya sentetik personel şifreleri içerir, paylaşılmamalıdır. `POSTA_KUTUSU.html` öğrenci davetlerini ve diğer deneme postalarını gösterir. Yeni posta için sayfayı yenileyin. Bu dizin kaynak denetiminden hariçtir, webden sunulmaz ve Windows erişimi yalnız mevcut kullanıcıyla sınırlandırılır.

## Öğrenci olarak deneme

1. Başlangıç dosyasından yerel posta kutusunu açın.
2. `deneme.900000101@selcuk.edu.tr` alıcısının **en yeni** ilk parola iletisini açın.
3. Bağlantıdan kendi şifrenizi belirleyin. Bu, gerçek okul posta kutusu doğrulaması değil; yerel posta taşıyıcısıyla yapılan denemedir.
4. Normal giriş ekranında kullanıcı adına `900000101`, şifreye belirlediğiniz şifreyi yazın.
5. Ders Kaydı bölümünde 2026 Güz döneminde dersleri kendiniz seçip gönderin; sohbeti, belgeleri ve profil işlemlerini deneyin.
6. Çıkış yapıp koordinatörle girin; öğrencinin listesini inceleyip karar verin. Aynı tarayıcıdaki sekmeler aynı oturumu paylaşır; eşzamanlı iki rol için farklı tarayıcı veya özel pencere kullanın.

Öğrenciler `900000101`–`900000105` ÇAP, `900000106`–`900000110` yan daldır. Beşer öğrenci iki kaynak bölüme dağıtılmıştır: Elektrik-Elektronik ve Makine. Başlangıçta kişisel ders listesi veya akademik onay doldurulmaz; bunları uygulamadan kendiniz oluşturursunuz. Fotoğraflar da kullanıcı tarafından yüklenebilir.

ÇAP müfredatları mevcut 2026–2027 resmî katalog ve iki kaynak bölüm protokolünden gelir. Yan dalın doğrulanmış protokolü olmadığı için gerçek katalogdan seçilen alt küme açıkça **yalnız deneme** olarak adlandırılır; kurumsal akademik onay değildir. Denemeye uygun olarak 2026 Güz ders kayıt kapısı başlangıçta açıktır; koordinatör kapatabilir. Sonraki başlatmalar kapıyı veya kullanıcı değişikliklerini sıfırlamaz.

## Teknik sınırlar

- Ayrı GUID adlı `CapYandal_Deneme_...` SQL veritabanı ve veritabanına işlenmiş sahiplik kimliği kullanılır. Mevcut geliştirme/kurum veritabanları hedef alınmaz. İlk boş yedek CHECKSUM/VERIFYONLY ile doğrulanır; yalnız yeni boş DB'ye migration uygulanır. Sonraki çalıştırmalarda otomatik migration, silme, restore veya yeniden seed yoktur.
- Gerçek uygulamanın mevcut `Microsoft.AspNetCore.Mvc.Testing` 10.0.12 yerel barındırma altyapısı kullanılır. Bu ayrı araç üretim projesine/paketine eklenmez; herkese açık test/davet endpoint'i eklenmez. Kimlik, CSRF, kayıt sahipliği, parola, kilit ve hız sınırları korunur. Personel ilk hesapları yalnız sentetik başlangıç verisidir.
- SMTP varsayılan olarak kapalıdır; yerel Gmail ayarıyla açılabilir. Kapalıyken postalar özel yerel posta kutusuna teslim edilir. İlk kurulum başlangıç öğrencilerinin davetlerini oluşturur; normal yeniden başlatma yeni davet göndermez, mevcut bağlantıları geçersiz kılmaz ve yeni işlem kaydı üretmez. Davetin süresi dolmuşsa koordinatör öğrenci kartından yeniden gönderir. Normal tek kullanımlık bağlantı ve 24 saat sınırı korunur.
- Yerel denemede belgeler ayrı özel depoda tutulur. PDF/DOCX tür, boyut ve yapı denetimleri uygulanır. Bu deneme başlatıcısı antivirüs taraması başlatmaz.
- Anahtarlar denemeye özel kalıcı dizinde Windows DPAPI ile korunur; oturum çerezi normal geliştirme uygulamasından ayrı ad taşır.
- 16 Ekim doğrulaması: ayrı araç 0 hata/0 uyarıyla derlendi; kurulum ve yeniden başlatma, normal koordinatör girişi ve 10 öğrenci listesi gerçek Edge ile kontrol edildi. Önceki 464 testin sonucu ayrı teslim raporundadır; bu başlatıcı eklendikten sonra tam paket yeniden çalıştırılmış değildir. Bütün kişisel işlem kombinasyonlarının manuel denendiği iddia edilmez.

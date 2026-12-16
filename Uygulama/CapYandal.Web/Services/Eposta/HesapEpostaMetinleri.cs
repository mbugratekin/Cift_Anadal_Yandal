namespace CapYandal.Web.Services.Eposta;

public static class HesapEpostaMetinleri
{
    public static EpostaIletisi IlkSifre(string address, string link, string? ogrenciNo = null) => new(address,
        "Selçuk Üniversitesi ÇAP / Yan Dal — öğrenci hesabınız",
        $"Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Çift Anadal / Yan Dal Otomasyonu\n\n" +
        $"Bölüm koordinatörünüz öğrenci hesabınızı oluşturdu. Bu ileti başvuru veya kabul kararı değildir. Şifrenizi belirlemek için bağlantıyı açın:\n\n{link}\n\n" +
        "Bağlantı 24 saat geçerlidir ve tek kullanımlıktır. Şifrenizi oluşturduğunuzda bu e-posta adresi doğrulanır. " +
        "Sonra öğrenci numaranız ve şifrenizle normal giriş ekranından giriş yapın. " +
        "Bu kayıt size ait değilse bağlantıyı kullanmayın ve bölüm koordinatörünüzle iletişime geçin.",
        new(ogrenciNo, DemoEpostaTuru.IlkSifre, link));
    public static EpostaIletisi SifreSifirlandi(string address, string? ogrenciNo = null) => new(address,
        "ÇAP / Yan Dal şifreniz değiştirildi",
        "Hesabınızın şifresi sıfırlama bağlantısı üzerinden değiştirildi. Eski oturumlarınız kapatıldı.\n\n" +
        "Bu işlemi siz yapmadıysanız uygulamanın normal giriş ekranından yeniden şifre sıfırlama isteyin " +
        "ve bölüm koordinatörünüzle iletişime geçin. Şifrenizi kimseyle paylaşmayın.",
        new(ogrenciNo, DemoEpostaTuru.SifreYenilendi, null));

    public static EpostaIletisi KisiselAdresDogrulama(string address, string link, string? ogrenciNo = null) => new(address,
        "ÇAP / Yan Dal kişisel e-posta doğrulama",
        $"Kişisel e-posta adresinizi doğrulamak için bağlantıyı açın ve açılan sayfada onaylayın:\n\n{link}\n\n" +
        "Bağlantı 24 saat geçerlidir ve tek kullanımlıktır. Bu isteği siz başlatmadıysanız iletiyi yok sayın.",
        new(ogrenciNo, DemoEpostaTuru.KisiselAdresDogrulama, link));

    public static EpostaIletisi SifreSifirlama(string address, string link, string? ogrenciNo = null) => new(address,
        "ÇAP / Yan Dal şifre sıfırlama",
        $"Şifre sıfırlama isteğiniz alındı. Yeni şifrenizi belirlemek için aşağıdaki tek kullanımlık bağlantıyı açın:\n\n{link}\n\n" +
        "Bağlantı 24 saat geçerlidir. Bu isteği siz başlatmadıysanız bu e-postayı yok sayabilirsiniz.",
        new(ogrenciNo, DemoEpostaTuru.SifreSifirlama, link));
}

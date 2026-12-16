namespace CapYandal.Deneme;

// Yalnız önceden oluşturulmuş sentetik karakterler; gerçek kişinin cinsiyeti çıkarılmaz.
internal static class SentetikPortreEslesmesi
{
    private static readonly string[] Adlar = ["Aslı","Kerem","Zeynep","Oğuz","Melis","Emre","Sude","Kaan","Ceren","Yusuf","İrem","Berk","Nazlı","Alp","Ada","Utku","Dila","Can"];
    private static readonly string[] Soyadlar = ["Yalçın","Akın","Güneş","Erdem","Kılıç","Öztürk","Bulut","Yücel","Acar","Çetin","Kurt","Avcı","Ekinci","Esen","Tekin","Taş","Gür","Özer"];
    internal static readonly string[] Numaralar = Enumerable.Range(900000201,5).Concat(Enumerable.Range(900000211,8)).Concat(Enumerable.Range(900000221,5))
        .Select(x => x.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    internal static int? Portre(string number, string? ad, string? soyad)
    {
        var i = Array.IndexOf(Numaralar, number);
        return i < 0 || Adlar[i] != ad || Soyadlar[i] != soyad ? null : i % 2 == 0 ? 3 + i / 2 % 4 : 1 + i / 2 % 2;
    }
}

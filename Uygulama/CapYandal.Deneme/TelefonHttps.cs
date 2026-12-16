using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace CapYandal.Deneme;

// İsteğe bağlı, kısa süreli yerel test. Normal başlatma yalnız loopback'te kalır.
internal static class TelefonHttps
{
    internal static readonly IPAddress Adres=IPAddress.Parse("192.168.0.68");
    private const string ServerThumbprint="7FCF0D6FA24E8947674511DEDC4740550EE81BF8";
    private const string RootThumbprint="5A81D555B7AFBA202DB8FB5934C5B5D1047675D2";
    internal static X509Certificate2 Sertifika()
    {
        if(!NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up)
            .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Any(a=>a.Address.Equals(Adres)))
            throw new InvalidOperationException("Telefon test IP adresi bilgisayarda yok; ağ dinleyicisi açılmadı.");
        using var store=new X509Store(StoreName.My,StoreLocation.CurrentUser);store.Open(OpenFlags.ReadOnly);
        var servers=store.Certificates.Find(X509FindType.FindByThumbprint,ServerThumbprint,false);
        var roots=store.Certificates.Find(X509FindType.FindByThumbprint,RootThumbprint,false);
        if(servers.Count!=1||roots.Count!=1)throw new InvalidOperationException("Beklenen geçici telefon sertifikaları bulunamadı.");
        var server=servers[0];var root=roots[0];
        using var chain=new X509Chain();chain.ChainPolicy.TrustMode=X509ChainTrustMode.CustomRootTrust;
        chain.ChainPolicy.CustomTrustStore.Add(root);chain.ChainPolicy.ApplicationPolicy.Add(new Oid("1.3.6.1.5.5.7.3.1"));
        // Geçici yerel CA'nın CRL/OCSP servisi yoktur; imza, süre ve EKU kontrolü yapılır.
        chain.ChainPolicy.RevocationMode=X509RevocationMode.NoCheck;
        var san=server.Extensions.OfType<X509SubjectAlternativeNameExtension>().SingleOrDefault();
        if(!server.HasPrivateKey||san is null||!san.EnumerateIPAddresses().Contains(Adres)||!chain.Build(server))
            throw new InvalidOperationException("Telefon HTTPS sertifikası doğrulanamadı; güvenlik atlanmadı.");
        return server;
    }
}

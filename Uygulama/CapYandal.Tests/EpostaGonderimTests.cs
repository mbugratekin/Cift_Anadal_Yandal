using CapYandal.Web.Services.Eposta;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Xunit;

namespace CapYandal.Tests;

public sealed class EpostaGonderimTests
{
    [Fact]
    public void Production_TestAlicisiYapilandirmasiniReddeder()
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment("Production"));
        var result = validator.Validate(null, new EpostaGonderimOptions { TestAlicisi = "test@example.com" });
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Development_EtkinGonderimTestAlicisiYokkenReddedilir()
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Development));
        var result = validator.Validate(null, EtkinOptions(testRecipient: null));
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void Staging_TekTestAlicisinaYonlendirmeyiKabulEder()
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Staging));
        var settings = EtkinOptions(testRecipient: "teslim@example.com");
        Assert.True(validator.Validate(null, settings).Succeeded);
        using var message = SmtpEpostaGonderici.HazirlaMesaj(
            new EpostaIletisi("sentetik@selcuk.edu.tr", "Davet", "bağlantı"), settings, true);
        Assert.Equal("teslim@example.com", Assert.Single(message.To.Mailboxes).Address);
    }

    [Fact]
    public async Task EtkinDegilseDevreDisiSonucuDonerVeAgKullanimaz()
    {
        var sender = new SmtpEpostaGonderici(
            Options.Create(new EpostaGonderimOptions()),
            new TestHostEnvironment(Environments.Development));
        var result = await sender.GonderAsync(new EpostaIletisi("ignored@example.com", "konu", "gövde"));
        Assert.Equal(EpostaGonderimSonucu.DevreDisi, result);
    }

    [Theory]
    [InlineData((EpostaSmtpTlsModu)99, "smtp.example.com", 587)]
    [InlineData(EpostaSmtpTlsModu.StartTls, "", 587)]
    [InlineData(EpostaSmtpTlsModu.StartTls, "smtp.example.com", 0)]
    [InlineData(EpostaSmtpTlsModu.StartTls, "smtp.example.com", 65536)]
    public void EtkinGonderim_HostPortVeyaTlsGecersizseReddedilir(EpostaSmtpTlsModu tlsMode, string host, int port)
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Production));
        var result = validator.Validate(null, EtkinOptions(tlsMode, host, port, testRecipient: null));
        Assert.False(result.Succeeded);
    }

    [Fact]
    public void GecerliProductionYapilandirmasiKabulEdilir()
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Production));
        Assert.True(validator.Validate(null, EtkinOptions(testRecipient: null)).Succeeded);
    }

    [Fact]
    public void SslOnConnectGecerliGonderimYapilandirmasindaKabulEdilir()
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Production));
        Assert.True(validator.Validate(null, EtkinOptions(EpostaSmtpTlsModu.SslOnConnect, testRecipient: null)).Succeeded);
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://example.com?host=attacker.example")]
    [InlineData("https://user@example.com")]
    public void EtkinGonderim_GuvenliUygulamaAdresiOlmadanReddedilir(string applicationAddress)
    {
        var validator = new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Production));
        var options = EtkinOptions(testRecipient: null, applicationAddress: applicationAddress);

        Assert.False(validator.Validate(null, options).Succeeded);
    }

    [Theory]
    [InlineData(true, "test@example.com")]
    [InlineData(false, "personal@example.com")]
    public void MimeMesajiTekToAlicisiniKullanirVeCcBccEklemez(bool isDevelopment, string expectedAddress)
    {
        var settings = EtkinOptions(testRecipient: isDevelopment ? "test@example.com" : null);
        using var message = SmtpEpostaGonderici.HazirlaMesaj(
            new EpostaIletisi("personal@example.com", "konu", "gövde"), settings, isDevelopment);

        Assert.Single(message.To.Mailboxes);
        Assert.Empty(message.Cc);
        Assert.Empty(message.Bcc);
        Assert.Equal(expectedAddress, message.To.Mailboxes.Single().Address);
    }

    [Theory]
    [InlineData("s1@selcuk.edu.tr", "demo+ogrenci1@gmail.com")]
    [InlineData("S2@SELCUK.EDU.TR", "demo+ogrenci2@gmail.com")]
    [InlineData("diger@selcuk.edu.tr", "test@example.com")]
    public void DavetVeSifirlamaDogruGeciciAliciyaGider(string original, string expected)
    {
        var settings = EtkinOptions(mappings: [
            new() { OkulAdresi = "s1@selcuk.edu.tr", TeslimAdresi = "demo+ogrenci1@gmail.com" },
            new() { OkulAdresi = "s2@selcuk.edu.tr", TeslimAdresi = "demo+ogrenci2@gmail.com" }]);
        Assert.True(new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Development)).Validate(null, settings).Succeeded);
        foreach (var subject in new[] { "İlk parola daveti", "Parola sıfırlama" })
        {
            using var message = SmtpEpostaGonderici.HazirlaMesaj(new(original, subject, "bağlantı"), settings, true);
            Assert.Equal(expected, Assert.Single(message.To.Mailboxes).Address);
            Assert.Empty(message.Cc); Assert.Empty(message.Bcc);
        }
    }

    [Fact]
    public void ProductionEslemeyiDogrulamadaVeGonderimdeReddeder()
    {
        var settings = EtkinOptions(testRecipient: null, mappings: [new() { OkulAdresi = "s1@selcuk.edu.tr", TeslimAdresi = "demo@gmail.com" }]);
        Assert.False(new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Production)).Validate(null, settings).Succeeded);
        Assert.Throws<InvalidOperationException>(() => SmtpEpostaGonderici.HazirlaMesaj(new("s1@selcuk.edu.tr", "konu", "gövde"), settings, false));
    }

    [Theory]
    [InlineData("bozuk", "demo@gmail.com")]
    [InlineData("s1@selcuk.edu.tr", "bozuk")]
    public void GecersizEslemeReddedilir(string school, string target)
    {
        var settings = EtkinOptions(mappings: [new() { OkulAdresi = school, TeslimAdresi = target }]);
        Assert.False(new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Development)).Validate(null, settings).Succeeded);
    }

    [Fact]
    public void MukerrerEslemeReddedilir()
    {
        var settings = EtkinOptions(mappings: [
            new() { OkulAdresi = "s1@selcuk.edu.tr", TeslimAdresi = "demo+1@gmail.com" },
            new() { OkulAdresi = "S1@selcuk.edu.tr", TeslimAdresi = "demo+2@gmail.com" }]);
        Assert.False(new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Development)).Validate(null, settings).Succeeded);
        Assert.Throws<InvalidOperationException>(() => SmtpEpostaGonderici.HazirlaMesaj(new("s1@selcuk.edu.tr", "konu", "gövde"), settings, true));
    }

    [Fact]
    public void BosEslemeYuvasiTekAliciyaDoner()
    {
        var settings = EtkinOptions(mappings: [new(), new()]);
        Assert.True(new EpostaGonderimOptionsValidator(new TestHostEnvironment(Environments.Development)).Validate(null, settings).Succeeded);
        using var message = SmtpEpostaGonderici.HazirlaMesaj(new("s1@selcuk.edu.tr", "konu", "gövde"), settings, true);
        Assert.Equal("test@example.com", Assert.Single(message.To.Mailboxes).Address);
    }

    private static EpostaGonderimOptions EtkinOptions(
        EpostaSmtpTlsModu tlsMode = EpostaSmtpTlsModu.StartTls,
        string host = "smtp.example.com",
        int port = 587,
        string? testRecipient = "test@example.com",
        string applicationAddress = "https://cap.example.edu.tr",
        List<GeciciEpostaAlicisi>? mappings = null) => new()
    {
        Etkin = true,
        Sunucu = host,
        Port = port,
        TlsModu = tlsMode,
        GonderenAdresi = "sender@example.com",
        UygulamaAdresi = applicationAddress,
        TestAlicisi = testRecipient,
        GeciciAlicilar = mappings ?? []
    };

    private sealed class TestHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "CapYandal.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}

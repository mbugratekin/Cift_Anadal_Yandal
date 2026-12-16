using CapYandal.Web.Models;
using Xunit;

namespace CapYandal.Tests;

public class MufredatGorunumTests
{
    [Theory]
    [InlineData("Yeni Müfredat (2023 ve sonrası)", "Yeni Müfredat")]
    [InlineData("Eski Müfredat (2023 öncesi)", "Eski Müfredat")]
    [InlineData("2027 Müfredatı", "2027 Müfredatı")]
    [InlineData("Yeni Müfredat (İngilizce)", "Yeni Müfredat (İngilizce)")]
    [InlineData(null, "Adlandırılmamış müfredat")]
    public void YalnizYilAraligiEtiketiniGizler(string? input, string expected) => Assert.Equal(expected, MufredatGorunumu.Ad(input));

    [Fact]
    public void KapsamProgramBolumVeYiliTekKezGosterir()
        => Assert.Equal("ÇAP / Makine Mühendisliği / 2026–2027",
            MufredatGorunumu.Kapsam("ÇAP", "Makine Mühendisliği", "2026–2027 ÇAP — Makine Mühendisliği"));
}

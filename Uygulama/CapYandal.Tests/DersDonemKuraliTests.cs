using CapYandal.Web.Data.Entities;
using CapYandal.Web.Services.DersKaydi;
using Xunit;

namespace CapYandal.Tests;

public sealed class DersDonemKuraliTests
{
    private static Donem Period(int year, AkademikYariyil term) => new() { AkademikYilBaslangici = year, Yariyil = term };

    [Theory]
    [InlineData(2023, AkademikYariyil.Bahar, false)]
    [InlineData(2024, AkademikYariyil.Guz, false)]
    [InlineData(2024, AkademikYariyil.Bahar, true)]
    [InlineData(2025, AkademikYariyil.Guz, true)]
    [InlineData(2026, AkademikYariyil.Guz, true)]
    [InlineData(2026, AkademikYariyil.Bahar, false)]
    public void AlinmadanOnceVeyaGelecekteGecilmisGosterilemez(int year, AkademikYariyil term, bool expected) =>
        Assert.Equal(expected, DersDonemKurali.GecilmeGecerli(Period(2024, AkademikYariyil.Bahar), Period(year, term), Period(2026, AkademikYariyil.Guz)));

    [Fact]
    public void BilinmeyenGecilmeVeyaIslemDonemiTahminEdilmez()
    {
        var taken = Period(2024, AkademikYariyil.Guz);
        Assert.False(DersDonemKurali.GecilmeGecerli(taken, null, taken));
        Assert.False(DersDonemKurali.GecilmeGecerli(taken, taken, null));
    }
}

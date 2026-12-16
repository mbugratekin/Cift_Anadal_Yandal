using System.ComponentModel.DataAnnotations;
using CapYandal.Web.Models;
using Xunit;

namespace CapYandal.Tests;

public sealed class TekParolaHatasiTests
{
    [Fact]
    public void TekrarAlanlarininBoslukHatasiTurkcedir()
    {
        foreach (var model in new object[] { new SifreDegistirModel(), new IlkSifreModel(), new SifreSifirlamaModel() })
        {
            var errors = new List<ValidationResult>();
            Assert.False(Validator.TryValidateProperty("", new(model) { MemberName = "YeniParolaTekrar" }, errors));
            Assert.Contains(errors, error => error.ErrorMessage!.Contains("tekrar yazın"));
            Assert.DoesNotContain(errors, error => error.ErrorMessage!.Contains("field is required"));
        }
    }
}

using System.ComponentModel.DataAnnotations;

namespace CapYandal.Web.Models;

public sealed class IlkSifreModel
{
    public Guid UserId { get; set; }
    [Required(ErrorMessage = "Davet bağlantısı eksik."), StringLength(32, MinimumLength = 32, ErrorMessage = "Davet bağlantısı geçersiz.")]
    public string DavetId { get; set; } = string.Empty;
    [Required(ErrorMessage = "Davet bağlantısı eksik."), StringLength(4096, ErrorMessage = "Davet bağlantısı geçersiz.")]
    public string Token { get; set; } = string.Empty;
    [Required(ErrorMessage = "Şifrenizi yazın."), StringLength(20, MinimumLength = 8, ErrorMessage = "Şifre 8–20 karakter arasında olmalıdır.")]
    [BoslukIcermez]
    [DataType(DataType.Password), Display(Name = "Şifre")]
    public string YeniParola { get; set; } = string.Empty;
    [Required(ErrorMessage = "Şifrenizi tekrar yazın."), Compare(nameof(YeniParola), ErrorMessage = "Şifreler aynı olmalıdır.")]
    [BoslukIcermez]
    [DataType(DataType.Password), Display(Name = "Şifre tekrar")]
    public string YeniParolaTekrar { get; set; } = string.Empty;
}

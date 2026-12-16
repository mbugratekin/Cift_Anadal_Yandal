using Microsoft.Extensions.Options;
using CapYandal.Web.Services.Hesap;

namespace CapYandal.Web.Services.Eposta;

public static class EpostaServisKayitlari
{
    public static IServiceCollection AddEpostaGonderimi(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<IValidateOptions<EpostaGonderimOptions>, EpostaGonderimOptionsValidator>();
        services.AddOptions<EpostaGonderimOptions>()
            .Bind(configuration.GetSection(EpostaGonderimOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<DemoEpostaKutusu>();
        services.AddTransient<SmtpEpostaGonderici>();
        services.AddTransient<IEpostaGonderici>(provider =>
            provider.GetRequiredService<IOptions<EpostaGonderimOptions>>().Value.DemoEtkin
                ? provider.GetRequiredService<DemoEpostaKutusu>()
                : provider.GetRequiredService<SmtpEpostaGonderici>());
        services.AddScoped<ISifreSifirlamaServisi, SifreSifirlamaServisi>();
        services.AddScoped<IlkDavetServisi>();
        services.AddScoped<IKisiselEpostaKurulumServisi, KisiselEpostaKurulumServisi>();
        return services;
    }
}

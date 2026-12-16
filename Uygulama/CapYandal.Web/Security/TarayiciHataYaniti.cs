using System.Text.Encodings.Web;

namespace CapYandal.Web.Security;

public static class TarayiciHataYaniti
{
    private const string BoyutHatasiMetni = "Gönderim boyutu izin verilen sınırı aşıyor.";

    public static bool JsonIstegiMi(HttpRequest request) =>
        request.GetTypedHeaders().Accept.Any(value => (value.Quality ?? 1) > 0 &&
            (string.Equals(value.MediaType.Value, "application/json", StringComparison.OrdinalIgnoreCase) ||
             value.MediaType.Value?.EndsWith("+json", StringComparison.OrdinalIgnoreCase) == true));

    public static bool AjaxIstegiMi(HttpRequest request) =>
        request.Headers["X-Requested-With"].Any(value =>
            string.Equals(value, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase)) ||
        (request.Headers.TryGetValue("Sec-Fetch-Mode", out var mode) && mode != "navigate");

    public static bool HtmlIstegiMi(HttpRequest request)
    {
        if (HttpMethods.IsHead(request.Method) || AjaxIstegiMi(request)) return false;

        var accept = request.GetTypedHeaders().Accept;
        return accept.Any(value => (value.Quality ?? 1) > 0 &&
                string.Equals(value.MediaType.Value, "text/html", StringComparison.OrdinalIgnoreCase)) &&
            !JsonIstegiMi(request);
    }

    public static async Task YazAsync(HttpContext context)
    {
        if (context.Response.HasStarted || !string.IsNullOrEmpty(context.Response.ContentType)) return;

        if (context.Response.StatusCode == StatusCodes.Status413PayloadTooLarge && !HtmlIstegiMi(context.Request))
        {
            if (JsonIstegiMi(context.Request))
            {
                context.Response.Headers.CacheControl = "no-store";
                await context.Response.WriteAsJsonAsync(new { hata = BoyutHatasiMetni }, context.RequestAborted);
                return;
            }
            if (AjaxIstegiMi(context.Request))
            {
                context.Response.Headers.CacheControl = "no-store";
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync(BoyutHatasiMetni, context.RequestAborted);
                return;
            }
            return;
        }

        var (title, description) = context.Response.StatusCode switch
        {
            StatusCodes.Status404NotFound => ("Sayfa bulunamadı", "İstediğiniz sayfa veya kayıt bulunamadı."),
            StatusCodes.Status413PayloadTooLarge => ("Gönderim çok büyük", "Dosya ya da form boyutunu küçültüp yeniden deneyin."),
            StatusCodes.Status429TooManyRequests => ("Çok fazla istek", "Bir süre bekleyip yeniden deneyin."),
            _ => (null, null)
        };
        if (title is null || !HtmlIstegiMi(context.Request)) return;

        var pathBase = HtmlEncoder.Default.Encode(context.Request.PathBase.Value ?? "");
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        await context.Response.WriteAsync($"""
            <!doctype html>
            <html lang="tr">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>{title} | Çift Anadal / Yan Dal</title>
                <link rel="stylesheet" href="{pathBase}/css/site.css">
            </head>
            <body>
                <main class="page-width">
                    <section class="intro" aria-labelledby="hata-basligi">
                        <h1 id="hata-basligi">{title}</h1>
                        <p>{description}</p>
                        <a href="{pathBase}/">Başlangıç sayfasına dön</a>
                    </section>
                </main>
            </body>
            </html>
            """, context.RequestAborted);
    }
}

using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Caching.Memory;

namespace CapYandal.Web.Security;

// Tekil oturum deposu: normal çıkışta yalnızca ilgili oturum anahtarını sunucudan siler.
public sealed class BellekOturumDeposu(TimeProvider clock) : ITicketStore, IDisposable
{
    private static readonly TimeSpan VarsayilanSure = TimeSpan.FromHours(8);
    private static readonly TimeSpan EnKisaSure = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan EnUzunSure = TimeSpan.FromHours(24);
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 50_000 });
    private readonly object gate = new();

    public Task<string> StoreAsync(AuthenticationTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        var key = "oturum:" + Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var ttl = SureHesapla(ticket);
        lock (gate)
        {
            cache.Set(key, ticket, new MemoryCacheEntryOptions
            {
                Size = 1,
                AbsoluteExpirationRelativeToNow = ttl
            });
        }
        return Task.FromResult(key);
    }

    public Task RenewAsync(string key, AuthenticationTicket ticket)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);
        ArgumentNullException.ThrowIfNull(ticket);
        var ttl = SureHesapla(ticket);
        lock (gate)
        {
            // Çıkış veya süre dolumu sonrası kaldırılmış anahtar yenilemeyle diriltilmez.
            if (!cache.TryGetValue(key, out _)) return Task.CompletedTask;
            cache.Set(key, ticket, new MemoryCacheEntryOptions
            {
                Size = 1,
                AbsoluteExpirationRelativeToNow = ttl
            });
        }
        return Task.CompletedTask;
    }

    public Task<AuthenticationTicket?> RetrieveAsync(string key)
    {
        if (string.IsNullOrEmpty(key)) return Task.FromResult<AuthenticationTicket?>(null);
        lock (gate)
        {
            if (!cache.TryGetValue(key, out AuthenticationTicket? ticket) || ticket is null)
                return Task.FromResult<AuthenticationTicket?>(null);

            if (ticket.Properties.ExpiresUtc is { } exp && exp <= clock.GetUtcNow())
            {
                cache.Remove(key);
                return Task.FromResult<AuthenticationTicket?>(null);
            }
            return Task.FromResult<AuthenticationTicket?>(ticket);
        }
    }

    public Task RemoveAsync(string key)
    {
        if (!string.IsNullOrEmpty(key))
        {
            lock (gate) cache.Remove(key);
        }
        return Task.CompletedTask;
    }

    public void Dispose() => cache.Dispose();

    private TimeSpan SureHesapla(AuthenticationTicket ticket)
    {
        if (ticket.Properties.ExpiresUtc is not { } exp) return VarsayilanSure;
        var remaining = exp - clock.GetUtcNow();
        if (remaining < EnKisaSure) return EnKisaSure;
        return remaining > EnUzunSure ? EnUzunSure : remaining;
    }
}

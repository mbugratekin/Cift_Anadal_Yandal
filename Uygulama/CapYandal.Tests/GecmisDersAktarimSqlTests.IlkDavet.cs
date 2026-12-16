using CapYandal.Web.Data;
using CapYandal.Web.Data.Entities;
using CapYandal.Web.Models;
using CapYandal.Web.Security;
using CapYandal.Web.Services.Hesap;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace CapYandal.Tests;

public sealed partial class GecmisDersAktarimSqlTests
{
    // Davet geçerliliği — mevcut sentetik kabul DB'sinde her ret nedeni ayrı sınanır ve başlangıç durumuna döner.
    private static async Task IlkDavetGecerlilikSinirlari(IServiceProvider services, IlkDavetServisi invitations, IlkSifreModel input, Guid programId)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var users = services.GetRequiredService<UserManager<UygulamaKullanicisi>>();
        var user = (await users.FindByIdAsync(input.UserId.ToString()))!;
        async Task GecersizOlmali()
        {
            Assert.False(await invitations.GecerliMiAsync(user.Id, input.DavetId, input.Token));
            Assert.Equal(SifreSifirlamaSonucu.BaglantiGecersiz, await invitations.OlusturAsync(input));
            Assert.False(await users.HasPasswordAsync(user));
        }
        var tokenOptions = services.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value;
        var lifetime = tokenOptions.TokenLifespan;
        try { tokenOptions.TokenLifespan = TimeSpan.FromSeconds(-1); await GecersizOlmali(); }
        finally { tokenOptions.TokenLifespan = lifetime; }
        var address = user.Email;
        try
        {
            user.Email = "sentetik.degisen@example.invalid"; Assert.True((await users.UpdateAsync(user)).Succeeded);
            await GecersizOlmali();
        }
        finally { user.Email = address; Assert.True((await users.UpdateAsync(user)).Succeeded); }
        Assert.True((await users.RemoveFromRoleAsync(user, UygulamaRolleri.Ogrenci)).Succeeded);
        try { await GecersizOlmali(); }
        finally { Assert.True((await users.AddToRoleAsync(user, UygulamaRolleri.Ogrenci)).Succeeded); }
        var program = await db.OgrenciProgramlari.SingleAsync(x => x.Id == programId);
        var activeProgram = program.AktifMi;
        try { program.AktifMi = false; await db.SaveChangesAsync(); await GecersizOlmali(); }
        finally { program.AktifMi = activeProgram; await db.SaveChangesAsync(); }
        var activeAccount = user.AktifMi;
        try
        {
            user.AktifMi = false; Assert.True((await users.UpdateAsync(user)).Succeeded);
            Assert.True(await invitations.GecerliMiAsync(user.Id, input.DavetId, input.Token));
        }
        finally { user.AktifMi = activeAccount; Assert.True((await users.UpdateAsync(user)).Succeeded); }
        Assert.True(await invitations.GecerliMiAsync(user.Id, input.DavetId, input.Token));
    }
}

using Kronyx.Domain.Common;
using Kronyx.Domain.Settings;
using Kronyx.Domain.Users;

namespace Kronyx.Tests.Domain;

public class SettingsTests
{
    [Fact]
    public void General_RequiresName_AndValidatesEmail()
    {
        var s = SystemSettings.CreateDefault();
        s.UpdateGeneral(" Minha App ", "SUPORTE@x.com");
        Assert.Equal("Minha App", s.AppName);
        Assert.Equal("suporte@x.com", s.SupportEmail);
        Assert.Throws<DomainException>(() => s.UpdateGeneral(" ", null));
        Assert.Throws<DomainException>(() => s.UpdateGeneral("A", "sem-arroba"));
    }

    [Fact]
    public void Login_ValidatesImage()
    {
        var s = SystemSettings.CreateDefault();
        s.UpdateLogin(LoginType.Both, "data:image/png;base64,AAAA");
        Assert.Equal(LoginType.Both, s.LoginType);
        s.UpdateLogin(LoginType.Single, "  ");
        Assert.Null(s.LoginBackgroundImage);
        Assert.Throws<DomainException>(() => s.UpdateLogin(LoginType.Single, "data:text/html;base64,AAAA"));
    }

    [Theory]
    [InlineData(0, 5, 15, 30)]
    [InlineData(90, 0, 15, 30)]
    [InlineData(90, 5, 0, 30)]
    [InlineData(90, 5, 15, 1)]
    public void Security_RejectsOutOfRange(int days, int attempts, int lockout, int session)
        => Assert.Throws<DomainException>(() => SystemSettings.CreateDefault().UpdateSecurity(true, days, attempts, lockout, session));

    [Fact]
    public void SsoProvider_ValidatesPerType_AndKeepsSecretOnUpdate()
    {
        var ad = new ActiveDirectoryData("ldap://ad", 389, false, "DC=x", "x.local", "svc", "segredo", null);
        var provider = SsoProvider.Create(new("AD", SsoProviderType.ActiveDirectory, true, ad, null, null));
        Assert.Equal("sAMAccountName", provider.AdLoginAttribute);

        provider.Update(new("AD2", SsoProviderType.ActiveDirectory, true, ad with { BindPassword = "" }, null, null));
        Assert.Equal("segredo", provider.AdBindPassword);

        Assert.Throws<DomainException>(() => SsoProvider.Create(new("AD", SsoProviderType.ActiveDirectory, true, ad with { BindPassword = null }, null, null)));
        Assert.Throws<DomainException>(() => SsoProvider.Create(new("E", SsoProviderType.MicrosoftEntraId, true, null, null, null)));
        Assert.Throws<DomainException>(() => SsoProvider.Create(new("", SsoProviderType.Federation, true, null, null, null)));
    }

    [Fact]
    public void User_LocksAfterMaxAttempts_AndUnlocksOnSuccess()
    {
        var now = DateTime.UtcNow;
        var user = User.Create("A", "a", "h");
        user.RegisterFailure(2, 10, now);
        Assert.False(user.IsLocked(now));
        user.RegisterFailure(2, 10, now);
        Assert.True(user.IsLocked(now));
        Assert.False(user.IsLocked(now.AddMinutes(11)));
        user.RegisterSuccess();
        Assert.False(user.IsLocked(now));
    }
}

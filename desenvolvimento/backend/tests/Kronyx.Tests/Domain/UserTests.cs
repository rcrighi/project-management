using Kronyx.Domain.Common;
using Kronyx.Domain.Users;
using Kronyx.Infrastructure.Auth;

namespace Kronyx.Tests.Domain;

public class UserTests
{
    [Fact]
    public void Create_NormalizesLogin()
    {
        var user = User.Create(" Ana ", " ANA ", "hash");

        Assert.Equal("ana", user.Login);
        Assert.Equal("Ana", user.Name);
        Assert.True(user.Active);
    }

    [Theory]
    [InlineData("", "a", "h")]
    [InlineData("n", " ", "h")]
    [InlineData("n", "a", "")]
    public void Create_Invalid_Throws(string name, string login, string hash)
        => Assert.Throws<DomainException>(() => User.Create(name, login, hash));

    [Fact]
    public void PasswordHasher_VerifiesOnlyCorrectPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.Hash("segredo");

        Assert.True(hasher.Verify(hash, "segredo"));
        Assert.False(hasher.Verify(hash, "outro"));
        Assert.False(hasher.Verify("lixo", "segredo"));
        Assert.NotEqual(hash, hasher.Hash("segredo"));
    }
}

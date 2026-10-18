using Kronyx.Domain.Common;
using Kronyx.Domain.Customers;

namespace Kronyx.Tests.Domain;

public class CustomerTests
{
    [Fact]
    public void Create_WithValidData_NormalizesValues()
    {
        var customer = Customer.Create("  Maria  ", " Maria@Teste.COM ");

        Assert.Equal("Maria", customer.Name);
        Assert.Equal("maria@teste.com", customer.Email);
        Assert.NotEqual(Guid.Empty, customer.Id);
    }

    [Theory]
    [InlineData("", "a@b.com")]
    [InlineData("  ", "a@b.com")]
    [InlineData("Maria", "")]
    [InlineData("Maria", "sem-arroba")]
    public void Create_WithInvalidData_Throws(string name, string email)
        => Assert.Throws<DomainException>(() => Customer.Create(name, email));
}

using Kronyx.Domain.Common;

namespace Kronyx.Domain.Customers;

public class Customer : Entity
{
    public string Name { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private Customer() { }

    public static Customer Create(string name, string email)
    {
        var customer = new Customer();
        customer.Update(name, email);
        return customer;
    }

    public void Update(string name, string email)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome é obrigatório.");
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            throw new DomainException("E-mail inválido.");

        Name = name.Trim();
        Email = email.Trim().ToLowerInvariant();
    }
}

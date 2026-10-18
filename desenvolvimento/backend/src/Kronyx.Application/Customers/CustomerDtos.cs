using Kronyx.Domain.Customers;

namespace Kronyx.Application.Customers;

public record CustomerRequest(string Name, string Email);

public record CustomerResponse(Guid Id, string Name, string Email, DateTime CreatedAt)
{
    public static CustomerResponse From(Customer c) => new(c.Id, c.Name, c.Email, c.CreatedAt);
}

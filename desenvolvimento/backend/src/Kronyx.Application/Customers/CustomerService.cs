using Kronyx.Application.Common;
using Kronyx.Domain.Customers;

namespace Kronyx.Application.Customers;

public class CustomerService(ICustomerRepository repository) : ICustomerService
{
    public async Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken ct = default)
    {
        var customer = Customer.Create(request.Name, request.Email);
        if (await repository.GetByEmailAsync(customer.Email, ct) is not null)
            throw new ConflictException("Já existe um cliente com este e-mail.");

        await repository.AddAsync(customer, ct);
        await repository.SaveChangesAsync(ct);
        return CustomerResponse.From(customer);
    }

    public async Task<CustomerResponse> GetAsync(Guid id, CancellationToken ct = default)
        => CustomerResponse.From(await FindAsync(id, ct));

    public async Task<IReadOnlyList<CustomerResponse>> ListAsync(CancellationToken ct = default)
        => (await repository.ListAsync(ct)).Select(CustomerResponse.From).ToList();

    public async Task<CustomerResponse> UpdateAsync(Guid id, CustomerRequest request, CancellationToken ct = default)
    {
        var customer = await FindAsync(id, ct);
        customer.Update(request.Name, request.Email);

        var existing = await repository.GetByEmailAsync(customer.Email, ct);
        if (existing is not null && existing.Id != id)
            throw new ConflictException("Já existe um cliente com este e-mail.");

        await repository.SaveChangesAsync(ct);
        return CustomerResponse.From(customer);
    }

    public async Task DeleteAsync(Guid id, CancellationToken ct = default)
    {
        repository.Remove(await FindAsync(id, ct));
        await repository.SaveChangesAsync(ct);
    }

    private async Task<Customer> FindAsync(Guid id, CancellationToken ct)
        => await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Cliente não encontrado.");
}

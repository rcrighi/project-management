namespace Kronyx.Application.Customers;

public interface ICustomerService
{
    Task<CustomerResponse> CreateAsync(CustomerRequest request, CancellationToken ct = default);
    Task<CustomerResponse> GetAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerResponse>> ListAsync(CancellationToken ct = default);
    Task<CustomerResponse> UpdateAsync(Guid id, CustomerRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid id, CancellationToken ct = default);
}

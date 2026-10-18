using Kronyx.Application.Common;
using Kronyx.Application.Customers;
using Kronyx.Domain.Customers;

namespace Kronyx.Tests.Application;

public class CustomerServiceTests
{
    private readonly FakeRepository _repo = new();
    private readonly CustomerService _service;

    public CustomerServiceTests() => _service = new CustomerService(_repo);

    [Fact]
    public async Task Create_PersistsCustomer()
    {
        var result = await _service.CreateAsync(new("Ana", "ana@x.com"));

        Assert.Single(_repo.Items);
        Assert.Equal("ana@x.com", result.Email);
    }

    [Fact]
    public async Task Create_DuplicateEmail_ThrowsConflict()
    {
        await _service.CreateAsync(new("Ana", "ana@x.com"));

        await Assert.ThrowsAsync<ConflictException>(() => _service.CreateAsync(new("Outra", "ANA@x.com")));
    }

    [Fact]
    public async Task Get_Unknown_ThrowsNotFound()
        => await Assert.ThrowsAsync<NotFoundException>(() => _service.GetAsync(Guid.NewGuid()));

    [Fact]
    public async Task Update_ChangesData()
    {
        var created = await _service.CreateAsync(new("Ana", "ana@x.com"));

        var updated = await _service.UpdateAsync(created.Id, new("Ana Lima", "lima@x.com"));

        Assert.Equal("Ana Lima", updated.Name);
        Assert.Equal("lima@x.com", updated.Email);
    }

    [Fact]
    public async Task Delete_RemovesCustomer()
    {
        var created = await _service.CreateAsync(new("Ana", "ana@x.com"));

        await _service.DeleteAsync(created.Id);

        Assert.Empty(_repo.Items);
    }

    private sealed class FakeRepository : ICustomerRepository
    {
        public List<Customer> Items { get; } = [];
        public Task<Customer?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(c => c.Id == id));
        public Task<Customer?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(c => c.Email == email));
        public Task<IReadOnlyList<Customer>> ListAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Customer>>(Items);
        public Task AddAsync(Customer customer, CancellationToken ct = default) { Items.Add(customer); return Task.CompletedTask; }
        public void Remove(Customer customer) => Items.Remove(customer);
        public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;
    }
}

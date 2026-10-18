using System.Net;
using System.Net.Http.Json;
using Kronyx.Application.Customers;

namespace Kronyx.Tests.Api;

public class CustomersApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await _client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Customers_WithoutToken_ReturnsUnauthorized()
    {
        var response = await factory.CreateClient().GetAsync("/api/customers");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Crud_FullFlow()
    {
        var create = await _client.PostAsJsonAsync("/api/customers", new CustomerRequest("João", "joao@x.com"));
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<CustomerResponse>();

        var get = await _client.GetFromJsonAsync<CustomerResponse>($"/api/customers/{created!.Id}");
        Assert.Equal("joao@x.com", get!.Email);

        var put = await _client.PutAsJsonAsync($"/api/customers/{created.Id}", new CustomerRequest("João S", "joao@x.com"));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        var delete = await _client.DeleteAsync($"/api/customers/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var after = await _client.GetAsync($"/api/customers/{created.Id}");
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidEmail_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync("/api/customers", new CustomerRequest("X", "invalido"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Create_DuplicateEmail_ReturnsConflict()
    {
        await _client.PostAsJsonAsync("/api/customers", new CustomerRequest("A", "dup@x.com"));

        var response = await _client.PostAsJsonAsync("/api/customers", new CustomerRequest("B", "dup@x.com"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }
}

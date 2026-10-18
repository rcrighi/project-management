using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Expenses;
using Kronyx.Application.Projects;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Expenses;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Api;

public class ExpensesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private static readonly DateOnly Day = new(2026, 10, 19);
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<Guid> NewProjectAsync()
        => (await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Custos " + Guid.NewGuid().ToString("N")[..6], ProjectType.Web, "1.0", ProjectStatus.Planned, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;

    private static ExpenseRequest Fixed(string name, decimal value, ExpenseNature nature = ExpenseNature.Capex, ExpenseStatus status = ExpenseStatus.Planned)
        => new(name, nature, ExpenseBehavior.Fixed, value, 1, null, Day, status, null);

    private static ExpenseRequest Variable(string name, decimal unit, decimal qty, ExpenseNature nature = ExpenseNature.Opex, ExpenseStatus status = ExpenseStatus.Planned)
        => new(name, nature, ExpenseBehavior.Variable, unit, qty, "licenças", Day, status, "obs");

    private Task<HttpResponseMessage> Post(Guid project, ExpenseRequest r) => _client.PostAsJsonAsync($"/api/projects/{project}/expenses", r, J);

    [Fact]
    public async Task WithoutToken_ReturnsUnauthorized()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{Guid.NewGuid()}/expenses")).StatusCode);

    [Fact]
    public async Task UnknownProject_ReturnsNotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{Guid.NewGuid()}/expenses")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Post(Guid.NewGuid(), Fixed("X", 1))).StatusCode);
    }

    [Fact]
    public async Task Crud_FullFlow_AndTotals()
    {
        var project = await NewProjectAsync();
        var created = await Post(project, Variable("Licenças do software", 150.5m, 10));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var e = (await created.Content.ReadFromJsonAsync<ExpenseResponse>(J))!;
        Assert.Equal(1505m, e.Total);
        Assert.Equal("licenças", e.Unit);

        var put = await _client.PutAsJsonAsync($"/api/projects/{project}/expenses/{e.Id}", Fixed("Servidor", 3000m), J);
        var updated = (await put.Content.ReadFromJsonAsync<ExpenseResponse>(J))!;
        Assert.Equal(3000m, updated.Total);
        Assert.Equal(1m, updated.Quantity);
        Assert.Equal("", updated.Unit); // custo fixo não tem unidade

        var list = (await _client.GetFromJsonAsync<ExpensesResponse>($"/api/projects/{project}/expenses", J))!;
        Assert.Single(list.Items);
        Assert.Equal(3000m, list.Summary.Capex);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}/expenses/{e.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/projects/{project}/expenses/{e.Id}")).StatusCode);
    }

    [Fact]
    public async Task Summary_SplitsByNatureBehaviorAndStatus()
    {
        var project = await NewProjectAsync();
        await Post(project, Fixed("Hardware", 10000m, ExpenseNature.Capex, ExpenseStatus.Incurred));
        await Post(project, Variable("Licenças", 100m, 5, ExpenseNature.Opex));
        await Post(project, Variable("Nuvem", 200m, 3, ExpenseNature.Opex, ExpenseStatus.Incurred));

        var s = (await _client.GetFromJsonAsync<ExpensesResponse>($"/api/projects/{project}/expenses", J))!.Summary;

        Assert.Equal(11100m, s.Total);
        Assert.Equal(10000m, s.Capex);
        Assert.Equal(1100m, s.Opex);
        Assert.Equal(10000m, s.Fixed);
        Assert.Equal(1100m, s.Variable);
        Assert.Equal(10600m, s.Incurred);
        Assert.Equal(500m, s.Planned);
        Assert.Equal(3, s.Count);
    }

    [Fact]
    public async Task Validation_RejectsInvalidData()
    {
        var project = await NewProjectAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Fixed(" ", 10))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Fixed("Neg", -1))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Variable("Qtd", 10, 0))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Fixed(new string('x', 151), 10))).StatusCode);
    }

    [Fact]
    public async Task ProjectCost_IncludesOtherCosts_InTotalExecutedAndBreakdown()
    {
        var project = await NewProjectAsync();
        await _client.PostAsJsonAsync($"/api/projects/{project}/resources", new ResourceRequest("Ana", null, 100m), J);
        var s = (await (await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("T", null, 2), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J))!;
        var t = s.Tasks[0];
        await _client.PutAsJsonAsync($"/api/projects/{project}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, 2, Day, 50, "Ana", "", []), J); // 1.600 de mão de obra, 800 executado
        await Post(project, Fixed("Hardware", 5000m, ExpenseNature.Capex, ExpenseStatus.Incurred));
        await Post(project, Variable("Licenças", 100m, 4, ExpenseNature.Opex));

        var cost = (await _client.GetFromJsonAsync<ProjectCostResponse>($"/api/projects/{project}/cost", J))!;

        Assert.Equal(1600m, cost.LaborCost);
        Assert.Equal(5400m, cost.OtherCost);
        Assert.Equal(7000m, cost.TotalCost);
        Assert.Equal(5800m, cost.ExecutedCost); // 800 de mão de obra + 5.000 já realizados
        Assert.Equal(5000m, cost.OtherIncurred);
        Assert.Equal(5000m, cost.Capex);
        Assert.Equal(400m, cost.Opex);
        Assert.Equal(5000m, cost.FixedCost);
        Assert.Equal(400m, cost.VariableCost);
        Assert.Equal(2, cost.Expenses.Count);
    }

    [Fact]
    public async Task DeletingTheProject_RemovesItsExpenses()
    {
        var project = await NewProjectAsync();
        await Post(project, Fixed("Hardware", 10m));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{project}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{project}/expenses")).StatusCode);
    }

    private static ExpenseRequest Recurring(string name, decimal unit, decimal qty, ExpenseRecurrence? recurrence, bool recurring = true, ExpenseBehavior behavior = ExpenseBehavior.Variable)
        => new(name, ExpenseNature.Opex, behavior, unit, qty, "licenças", Day, ExpenseStatus.Planned, null, recurring, recurrence);

    [Fact]
    public async Task RecurringVariableCost_KeepsRecurrence_AndExposesMonthlyEquivalent()
    {
        var project = await NewProjectAsync();
        var r = await Post(project, Recurring("Licenças trimestrais", 100m, 12, ExpenseRecurrence.Quarterly)); // 1.200 por trimestre = 400/mês

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        var e = (await r.Content.ReadFromJsonAsync<ExpenseResponse>(J))!;
        Assert.True(e.IsRecurring);
        Assert.Equal(ExpenseRecurrence.Quarterly, e.Recurrence);
        Assert.Equal(1200m, e.Total);
        Assert.Equal(400m, e.MonthlyEquivalent);
    }

    [Theory]
    [InlineData(ExpenseRecurrence.Weekly, 433.33)]
    [InlineData(ExpenseRecurrence.Monthly, 100)]
    [InlineData(ExpenseRecurrence.Quarterly, 33.33)]
    [InlineData(ExpenseRecurrence.Semiannual, 16.67)]
    [InlineData(ExpenseRecurrence.Annual, 8.33)]
    public async Task MonthlyEquivalent_ConvertsEachFrequency(ExpenseRecurrence recurrence, double expected)
    {
        var project = await NewProjectAsync();

        var e = (await (await Post(project, Recurring("Serviço", 100m, 1, recurrence))).Content.ReadFromJsonAsync<ExpenseResponse>(J))!;

        Assert.Equal((decimal)expected, e.MonthlyEquivalent);
    }

    [Fact]
    public async Task Recurring_RequiresFrequency_AndIsIgnoredForFixedCosts()
    {
        var project = await NewProjectAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Post(project, Recurring("Sem frequência", 10m, 1, null))).StatusCode);

        var fixedCost = (await (await Post(project, Recurring("Fixo", 500m, 1, ExpenseRecurrence.Monthly, behavior: ExpenseBehavior.Fixed))).Content.ReadFromJsonAsync<ExpenseResponse>(J))!;
        Assert.False(fixedCost.IsRecurring);
        Assert.Null(fixedCost.Recurrence);
        Assert.Equal(0m, fixedCost.MonthlyEquivalent);
    }

    [Fact]
    public async Task SwitchingToNonRecurring_ClearsTheFrequency()
    {
        var project = await NewProjectAsync();
        var e = (await (await Post(project, Recurring("Nuvem", 200m, 1, ExpenseRecurrence.Monthly))).Content.ReadFromJsonAsync<ExpenseResponse>(J))!;

        var put = await _client.PutAsJsonAsync($"/api/projects/{project}/expenses/{e.Id}", Recurring("Nuvem", 200m, 1, ExpenseRecurrence.Monthly, recurring: false), J);

        var updated = (await put.Content.ReadFromJsonAsync<ExpenseResponse>(J))!;
        Assert.False(updated.IsRecurring);
        Assert.Null(updated.Recurrence);
    }

    [Fact]
    public async Task Summary_AndProjectCost_SumTheRecurringMonthlyCost()
    {
        var project = await NewProjectAsync();
        await Post(project, Recurring("Nuvem", 300m, 1, ExpenseRecurrence.Monthly));      // 300/mês
        await Post(project, Recurring("Suporte", 1200m, 1, ExpenseRecurrence.Annual));    // 100/mês
        await Post(project, Variable("Pontual", 50m, 2));                                // não recorrente

        var list = (await _client.GetFromJsonAsync<ExpensesResponse>($"/api/projects/{project}/expenses", J))!;
        Assert.Equal(400m, list.Summary.RecurringMonthly);
        Assert.Equal(2, list.Summary.RecurringCount);

        var cost = (await _client.GetFromJsonAsync<ProjectCostResponse>($"/api/projects/{project}/cost", J))!;
        Assert.Equal(400m, cost.RecurringMonthly);
        Assert.Equal(1600m, cost.OtherCost); // o custo estimado conta uma ocorrência de cada: 300 + 1.200 + 100
        Assert.Contains(cost.Expenses, x => x.Recurrence == "Annual" && x.MonthlyEquivalent == 100m);
    }
}

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Ai;
using Kronyx.Application.Ai.Assistant;
using Kronyx.Application.Comments;
using Kronyx.Application.Impacts;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Ai;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Impacts;
using Kronyx.Domain.Projects;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class FakeCompletion : IAiCompletion
{
    public string Reply { get; set; } = "## ok";
    public AiCompletionRequest? Last { get; set; }
    public Task<string> CompleteAsync(AiCompletionRequest request, CancellationToken ct = default) { Last = request; return Task.FromResult(Reply); }
}

public class AiAssistantApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly FakeCompletion _ai = new();
    private readonly HttpClient _client;
    private readonly HttpClient _anonymous;

    public AiAssistantApiTests(ApiFactory factory)
    {
        var f = factory.WithWebHostBuilder(b => b.ConfigureServices(s =>
        {
            foreach (var d in s.Where(d => d.ServiceType == typeof(IAiCompletion)).ToList()) s.Remove(d);
            s.AddSingleton<IAiCompletion>(_ai);
        }));
        _anonymous = f.CreateClient();
        _client = f.CreateClient();
        var login = _client.PostAsJsonAsync("/api/auth/login", new Kronyx.Application.Auth.LoginRequest("admin", "admin123")).GetAwaiter().GetResult();
        _client.DefaultRequestHeaders.Authorization = new("Bearer", login.Content.ReadFromJsonAsync<Kronyx.Application.Auth.LoginResponse>().GetAwaiter().GetResult()!.Token);
    }

    private async Task<Guid> NewAccountAsync(string provider = "Mistral")
    {
        var r = await _client.PostAsJsonAsync("/api/settings/ai/accounts", new AiAccountRequest("Assistente " + Guid.NewGuid().ToString("N")[..6], Enum.Parse<AiProvider>(provider), "modelo-x", null, "chave-123456", true, false), J);
        return (await r.Content.ReadFromJsonAsync<AiAccountResponse>(J))!.Id;
    }

    private async Task<(Guid Project, ScheduleResponse Schedule)> NewProjectAsync(string name)
    {
        var p = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        var id = (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        var s = await _client.PostAsJsonAsync($"/api/projects/{id}/schedule/tasks", new AddTaskRequest("Integrar gateway de pagamento", null, 2), J);
        return (id, (await s.Content.ReadFromJsonAsync<ScheduleResponse>(J))!);
    }

    private Task<HttpResponseMessage> Run(Guid account, AssistantAction action, Guid? project, string? input)
        => _client.PostAsJsonAsync("/api/ai/assistant/run", new AssistantRunRequest(account, null, action, project, input), J);

    [Fact]
    public async Task RequiresToken()
        => Assert.Equal(HttpStatusCode.Unauthorized, (await _anonymous.PostAsJsonAsync("/api/ai/assistant/run", new { }, J)).StatusCode);

    [Fact]
    public async Task AnalyzeDelays_SendsTasksImpactsAndDiary_ToTheModel()
    {
        var account = await NewAccountAsync();
        var (p, s) = await NewProjectAsync("Projeto com atraso");
        var task = s.Tasks[0];
        // Tarefa que começou há 20 dias e deveria ter terminado: atrasada.
        await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{task.Id}", new UpdateTaskRequest(task.Name, 2, task.Start.AddDays(-20), 30, "Ana", "", []), J);
        await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{task.Id}/impacts", new ImpactRequest(ImpactCategory.ClientApproval, ImpactSeverity.High, "Banco ainda não liberou o sandbox", 7), J);
        await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks/{task.Id}/comments", new CommentRequest(CommentKind.Daily, "Aguardando credenciais do adquirente", null), J);
        _ai.Reply = "## Resumo\nanálise";

        var r = await Run(account, AssistantAction.AnalyzeDelays, p, "Foque no gateway");
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var body = await r.Content.ReadFromJsonAsync<AssistantRunResponse>(J);
        Assert.Equal("## Resumo\nanálise", body!.Content);
        Assert.Equal("modelo-x", body.Model);

        var sent = _ai.Last!;
        Assert.Contains("motivos de atraso", sent.System);
        Assert.Contains("Integrar gateway de pagamento", sent.User);
        Assert.Contains("ATRASADA", sent.User);
        Assert.Contains("Banco ainda não liberou o sandbox", sent.User);
        Assert.Contains("Aguardando credenciais do adquirente", sent.User);
        Assert.Contains("Foque no gateway", sent.User);
        Assert.Contains("término", sent.User); // mudança de prazo vinda da auditoria
        Assert.DoesNotContain("chave-123456", sent.User + sent.System);
    }

    private async Task<Guid> FinancialProjectAsync()
    {
        var created = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Projeto financeiro", ProjectType.Web, "1.0", ProjectStatus.Planned, null, 20000m, 50000m), J);
        var id = (await created.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        await _client.PostAsJsonAsync($"/api/projects/{id}/resources", new Kronyx.Application.Resources.ResourceRequest("Ana", "Dev", 100m), J);
        await _client.PostAsJsonAsync($"/api/projects/{id}/resources", new Kronyx.Application.Resources.ResourceRequest("Bia", "QA", 0m), J);
        var s = await (await _client.PostAsJsonAsync($"/api/projects/{id}/schedule/tasks", new AddTaskRequest("Construir API", null, 10), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J);
        var t = s!.Tasks[0];
        await _client.PutAsJsonAsync($"/api/projects/{id}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, 10, t.Start, 50, "Ana", "", []), J);
        return id;
    }

    [Theory]
    [InlineData(AssistantAction.FinancialAnalysis, "análise financeira")]
    [InlineData(AssistantAction.CostReduction, "REDUZIR O CUSTO")]
    [InlineData(AssistantAction.ProfitMaximization, "MAXIMIZAR O LUCRO")]
    [InlineData(AssistantAction.FinancialScenarios, "simular cenários financeiros")]
    public async Task FinancialActions_SendTheFinancialContext_AndTheirOwnInstructions(AssistantAction action, string marker)
    {
        var account = await NewAccountAsync();
        var project = await FinancialProjectAsync();
        _ai.Reply = "## Análise";

        var r = await Run(account, action, project, null);

        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var sent = _ai.Last!;
        Assert.Contains(marker, sent.System);
        Assert.Contains("REGRAS FINANCEIRAS", sent.System);
        Assert.Contains("## Financeiro", sent.User);
        Assert.Contains("R$ 20.000,00", sent.User);            // valor planejado
        Assert.Contains("R$ 50.000,00", sent.User);            // retorno
        Assert.Contains("R$ 8.000,00", sent.User);             // 10 d × 8 h × R$ 100
        Assert.Contains("R$ 4.000,00", sent.User);             // executado: 50%
        Assert.Contains("LUCRO", sent.User);
        Assert.Contains("SEM VALOR/HORA", sent.User);          // Bia sem valor
        Assert.Contains("Construir API", sent.User);
    }

    [Fact]
    public async Task FinancialActions_RequireAProject()
    {
        var account = await NewAccountAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await Run(account, AssistantAction.FinancialAnalysis, null, null)).StatusCode);
    }

    [Fact]
    public async Task OtherActions_AlsoCarryTheFinancialSection()
    {
        var account = await NewAccountAsync();
        var project = await FinancialProjectAsync();

        await Run(account, AssistantAction.ExecutiveSummary, project, null);

        Assert.Contains("## Financeiro", _ai.Last!.User);
    }

    [Fact]
    public async Task Validations()
    {
        var account = await NewAccountAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await Run(account, AssistantAction.AnalyzeDelays, null, null)).StatusCode);          // sem projeto
        Assert.Equal(HttpStatusCode.BadRequest, (await Run(account, AssistantAction.CreateSchedule, null, "curto")).StatusCode);      // escopo curto
        Assert.Equal(HttpStatusCode.BadRequest, (await Run(account, AssistantAction.Ask, null, "  ")).StatusCode);                    // pergunta vazia
        Assert.Equal(HttpStatusCode.NotFound, (await Run(Guid.NewGuid(), AssistantAction.Ask, null, "oi")).StatusCode);                // conta inexistente
    }

    [Fact]
    public async Task CreateSchedule_ParsesTheProposal_AndAppliesItToAProject()
    {
        var account = await NewAccountAsync();
        _ai.Reply = """
            Claro! Aqui está:
            ```json
            {"summary":"Plano em 2 fases","assumptions":["Equipe de 3 pessoas"],
             "tasks":[
              {"name":"Fase 1 - Descoberta","durationDays":0,"level":0},
              {"name":"Levantar requisitos","durationDays":3,"level":1,"resources":"Analista","dependsOn":[]},
              {"name":"Prototipar telas","durationDays":4,"level":1,"dependsOn":[2],"notes":"Aceite pelo cliente"},
              {"name":"Fase 2 - Construção","durationDays":0,"level":0,"dependsOn":[3]},
              {"name":"Desenvolver API","durationDays":10,"level":1,"dependsOn":[3,99,4]}
             ]}
            ```
            """;
        var r = await Run(account, AssistantAction.CreateSchedule, null, "Sistema de pedidos com catálogo, carrinho e pagamento online para a loja.");
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var run = await r.Content.ReadFromJsonAsync<AssistantRunResponse>(J);
        var plan = run!.Plan!;
        Assert.Equal(5, plan.Tasks.Count);
        Assert.Equal(new[] { 0, 1, 1, 0, 1 }, plan.Tasks.Select(t => t.Level));
        Assert.Empty(plan.Tasks[3].DependsOn!);                    // fase não tem predecessora
        Assert.Equal(new[] { 3 }, plan.Tasks[4].DependsOn!);        // posição inválida (99) e de fase (4) descartadas

        var p = await (await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Destino " + Guid.NewGuid().ToString("N")[..5], ProjectType.Web, "1", ProjectStatus.Planned, null), J)).Content.ReadFromJsonAsync<ProjectResponse>(J);
        var apply = await _client.PostAsJsonAsync("/api/ai/assistant/schedule/apply", new ApplyPlanRequest(p!.Id, plan), J);
        Assert.True(apply.IsSuccessStatusCode, await apply.Content.ReadAsStringAsync());
        var result = await apply.Content.ReadFromJsonAsync<ApplyPlanResponse>(J);
        Assert.Equal(5, result!.Created);
        Assert.Equal(2, result.Dependencies);

        var schedule = (await _client.GetFromJsonAsync<ScheduleResponse>($"/api/projects/{p.Id}/schedule", J))!;
        Assert.Equal(new[] { 0, 1, 1, 0, 1 }, schedule.Tasks.Select(t => t.Level));
        Assert.Equal(["Fase 1 - Descoberta", "Levantar requisitos", "Prototipar telas", "Fase 2 - Construção", "Desenvolver API"], schedule.Tasks.Select(t => t.Name));
        var proto = schedule.Tasks[2];
        Assert.Equal("Aceite pelo cliente", proto.Notes);
        Assert.Equal(2, Assert.Single(proto.Predecessors).RowNumber);
        Assert.True(proto.Start > schedule.Tasks[1].Start);          // a predecessora empurrou o início
        Assert.Equal("Analista", schedule.Tasks[1].ResourceNames);
        Assert.True(schedule.Tasks[0].IsSummary);
    }

    [Fact]
    public async Task CreateSchedule_WithUnparseableAnswer_ReturnsTextAndAWarning()
    {
        var account = await NewAccountAsync();
        _ai.Reply = "Não consegui montar o cronograma.";
        var run = await (await Run(account, AssistantAction.CreateSchedule, null, "Um aplicativo de entregas com rastreamento em tempo real.")).Content.ReadFromJsonAsync<AssistantRunResponse>(J);
        Assert.Null(run!.Plan);
        Assert.NotNull(run.Warning);
        Assert.Equal("Não consegui montar o cronograma.", run.Content);
    }

    [Fact]
    public void TryParsePlan_IsTolerant()
    {
        Assert.Null(AiAssistantService.TryParsePlan("sem json"));
        Assert.Null(AiAssistantService.TryParsePlan("{\"tasks\":[]}"));
        var plan = AiAssistantService.TryParsePlan("{\"tasks\":[{\"name\":\"A\",\"level\":9,\"durationDays\":-4},{\"name\":\"\"}]}");
        Assert.Single(plan!.Tasks);
        Assert.Equal(2, plan.Tasks[0].Level);      // limitado ao máximo
        Assert.Equal(0, plan.Tasks[0].DurationDays);
    }

    // ---- revisão do cronograma com aprovação de cada ajuste ----

    private async Task<(Guid Project, ScheduleResponse Schedule)> ProjectWithThreeTasksAsync()
    {
        var p = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest("Revisão " + Guid.NewGuid().ToString("N")[..6], ProjectType.Web, "1.0", ProjectStatus.InProgress, null), J);
        var id = (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        ScheduleResponse? s = null;
        foreach (var (name, days) in new[] { ("Backend", 5), ("Testes", 3), ("Deploy", 2) })
            s = await (await _client.PostAsJsonAsync($"/api/projects/{id}/schedule/tasks", new AddTaskRequest(name, s?.Tasks[^1].Id, days), J)).Content.ReadFromJsonAsync<ScheduleResponse>(J);
        return (id, s!);
    }

    private const string ReviewJson = """
        {"summary":"Cronograma apertado no backend.",
         "risks":[{"title":"Backend subestimado","severity":"High","description":"5 dias para algo complexo","evidence":"impactos abertos","rows":[1,99]}],
         "adjustments":[
          {"type":"ChangeDuration","taskRow":1,"durationDays":8,"title":"Aumentar duração do backend","rationale":"#1 estourou estimativas"},
          {"type":"AddDependency","taskRow":2,"predecessorRow":1,"lagDays":0,"title":"Testes dependem do backend","rationale":"não testar antes de pronto"},
          {"type":"AssignResource","taskRow":3,"resources":"Ana","title":"Definir responsável do deploy","rationale":"#3 sem dono"},
          {"type":"AddTask","afterRow":2,"name":"Buffer de homologação","durationDays":2,"notes":"Margem para correções","title":"Incluir buffer","rationale":"risco de retrabalho"},
          {"type":"ChangeDuration","taskRow":99,"durationDays":4,"title":"linha inexistente","rationale":"x"},
          {"type":"ChangeDuration","taskRow":1,"durationDays":5,"title":"igual ao atual","rationale":"x"},
          {"type":"ChangeStart","taskRow":2,"start":"data-ruim","title":"data inválida","rationale":"x"},
          {"type":"Inventado","taskRow":2,"title":"tipo desconhecido","rationale":"x"}
         ]}
        """;

    [Fact]
    public async Task ReviewSchedule_KeepsOnlyValidAdjustments_ResolvedAgainstTheRealSchedule()
    {
        var account = await NewAccountAsync();
        var (p, _) = await ProjectWithThreeTasksAsync();
        _ai.Reply = ReviewJson;

        var r = await Run(account, AssistantAction.ReviewSchedule, p, "Foque no backend");
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        var run = await r.Content.ReadFromJsonAsync<AssistantRunResponse>(J);
        var review = run!.Review!;
        Assert.Equal(4, review.Adjustments.Count);
        Assert.Equal(4, review.Discarded);
        Assert.Contains("descartados", run.Warning);
        Assert.Equal([1], review.Risks[0].Rows);                  // linha 99 não existe
        var dur = review.Adjustments[0];
        Assert.Equal(AdjustmentType.ChangeDuration, dur.Type);
        Assert.Equal("Backend", dur.TaskName);
        Assert.Equal("5 dias úteis", dur.CurrentText);
        Assert.Equal("8 dias úteis", dur.ProposedText);
        Assert.NotNull(dur.TaskId);
        Assert.Contains("revisar o cronograma", _ai.Last!.System);
        Assert.Contains("Carga por responsável", _ai.Last.User);
    }

    [Fact]
    public async Task ApprovedAdjustments_AreAppliedToTheSchedule_OneByOne_AndDocumentedInTheDiary()
    {
        var account = await NewAccountAsync();
        var (p, before) = await ProjectWithThreeTasksAsync();
        _ai.Reply = ReviewJson;
        var review = (await (await Run(account, AssistantAction.ReviewSchedule, p, null)).Content.ReadFromJsonAsync<AssistantRunResponse>(J))!.Review!;

        async Task<(HttpStatusCode Status, ApplyAdjustmentResponse? Body)> Approve(ScheduleAdjustment a)
        {
            var res = await _client.PostAsJsonAsync("/api/ai/assistant/schedule/adjustments/apply", new ApplyAdjustmentRequest(p, a), J);
            return (res.StatusCode, res.IsSuccessStatusCode ? await res.Content.ReadFromJsonAsync<ApplyAdjustmentResponse>(J) : null);
        }
        async Task<ScheduleResponse> Current() => (await _client.GetFromJsonAsync<ScheduleResponse>($"/api/projects/{p}/schedule", J))!;

        // 1) duração: o término do projeto avança
        var d = await Approve(review.Adjustments[0]);
        Assert.Equal(HttpStatusCode.OK, d.Status);
        Assert.True(d.Body!.TaskFinishAfter > d.Body.TaskFinishBefore);
        Assert.Equal(8, (await Current()).Tasks[0].DurationDays);

        // 2) dependência: Testes passa a começar depois do Backend
        Assert.Equal(HttpStatusCode.OK, (await Approve(review.Adjustments[1])).Status);
        var s2 = await Current();
        Assert.Equal(1, Assert.Single(s2.Tasks[1].Predecessors).RowNumber);
        Assert.True(s2.Tasks[1].Start > s2.Tasks[0].Finish);

        // 3) responsável
        Assert.Equal(HttpStatusCode.OK, (await Approve(review.Adjustments[2])).Status);
        Assert.Equal("Ana", (await Current()).Tasks[2].ResourceNames);

        // 4) nova tarefa logo após "Testes" (linha 3 passa a ser o buffer)
        Assert.Equal(HttpStatusCode.OK, (await Approve(review.Adjustments[3])).Status);
        var s4 = await Current();
        Assert.Equal(["Backend", "Testes", "Buffer de homologação", "Deploy"], s4.Tasks.Select(t => t.Name));
        Assert.Equal("Margem para correções", s4.Tasks[2].Notes);
        Assert.Equal(2, s4.Tasks[2].DurationDays);

        // cada decisão ficou registrada no diário da tarefa
        var diary = await _client.GetFromJsonAsync<List<CommentResponse>>($"/api/projects/{p}/schedule/tasks/{s4.Tasks[0].Id}/comments", J);
        Assert.Contains(diary!, c => c.Kind == CommentKind.Decision && c.Content.Contains("Aumentar duração do backend") && c.Content.Contains("5 dias úteis → 8 dias úteis"));
    }

    [Fact]
    public async Task ApplyAdjustment_IsRefused_WhenTheScheduleChangedSinceTheAnalysis()
    {
        var account = await NewAccountAsync();
        var (p, before) = await ProjectWithThreeTasksAsync();
        _ai.Reply = ReviewJson;
        var review = (await (await Run(account, AssistantAction.ReviewSchedule, p, null)).Content.ReadFromJsonAsync<AssistantRunResponse>(J))!.Review!;

        // Outra pessoa altera a duração do Backend antes da aprovação.
        var t = before.Tasks[0];
        await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, 6, t.Start, 0, "", "", []), J);

        var res = await _client.PostAsJsonAsync("/api/ai/assistant/schedule/adjustments/apply", new ApplyAdjustmentRequest(p, review.Adjustments[0]), J);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("mudou", await res.Content.ReadAsStringAsync());
        Assert.Equal(6, (await _client.GetFromJsonAsync<ScheduleResponse>($"/api/projects/{p}/schedule", J))!.Tasks[0].DurationDays); // nada foi sobrescrito
    }

    [Fact]
    public async Task ReviewSchedule_NeverProposesChangesToCompletedTasks()
    {
        var account = await NewAccountAsync();
        var (p, before) = await ProjectWithThreeTasksAsync();
        var t = before.Tasks[0];
        await _client.PutAsJsonAsync($"/api/projects/{p}/schedule/tasks/{t.Id}", new UpdateTaskRequest(t.Name, t.DurationDays, t.Start, 100, "", "", []), J);
        _ai.Reply = """{"summary":"x","risks":[],"adjustments":[{"type":"ChangeDuration","taskRow":1,"durationDays":9,"title":"t","rationale":"r"}]}""";
        var run = await (await Run(account, AssistantAction.ReviewSchedule, p, null)).Content.ReadFromJsonAsync<AssistantRunResponse>(J);
        Assert.Empty(run!.Review!.Adjustments);
        Assert.Equal(1, run.Review.Discarded);
    }

    [Fact]
    public async Task ReviewSchedule_WithUnparseableAnswer_ReturnsTheTextAndAWarning()
    {
        var account = await NewAccountAsync();
        var (p, _) = await ProjectWithThreeTasksAsync();
        _ai.Reply = "Não tenho sugestões.";
        var run = await (await Run(account, AssistantAction.ReviewSchedule, p, null)).Content.ReadFromJsonAsync<AssistantRunResponse>(J);
        Assert.Null(run!.Review);
        Assert.NotNull(run.Warning);
        Assert.Equal("Não tenho sugestões.", run.Content);
    }
}

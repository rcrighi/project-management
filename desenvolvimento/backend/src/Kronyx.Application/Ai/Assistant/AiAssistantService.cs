using System.Diagnostics;
using System.Text.Json;
using Kronyx.Application.Ai.Repository;
using Kronyx.Application.Common;
using Kronyx.Application.Comments;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Ai;
using Kronyx.Domain.Common;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Ai.Assistant;

public interface IAiAssistantService
{
    Task<AssistantRunResponse> RunAsync(AssistantRunRequest request, CancellationToken ct = default);
    Task<ApplyPlanResponse> ApplyPlanAsync(ApplyPlanRequest request, CancellationToken ct = default);
    /// <summary>Aplica ao cronograma UM ajuste aprovado pelo gerente.</summary>
    Task<ApplyAdjustmentResponse> ApplyAdjustmentAsync(ApplyAdjustmentRequest request, CancellationToken ct = default);
}

public class AiAssistantService(
    IAiAccountRepository accounts, ISecretProtector secrets, IAiCompletion completion, ProjectContextBuilder contextBuilder, RepositoryContextBuilder repositoryContext, IScheduleService schedules,
    Comments.ICommentService comments, ICurrentUser user) : IAiAssistantService
{
    private const int MaxPlanTasks = 200;

    public async Task<AssistantRunResponse> RunAsync(AssistantRunRequest r, CancellationToken ct = default)
    {
        var account = await accounts.GetAsync(r.AccountId, ct) ?? throw new NotFoundException("Conta de IA não encontrada.");
        if (!account.Active) throw new DomainException("A conta de IA selecionada está inativa.");
        var model = string.IsNullOrWhiteSpace(r.Model) ? account.Model : r.Model.Trim();
        if (account.AuthMode == AiAuthMode.ApiKey && string.IsNullOrEmpty(model)) throw new DomainException("Escolha o modelo que será usado.");

        var input = (r.Input ?? string.Empty).Trim();
        if (input.Length > 20_000) throw new DomainException("O texto informado é grande demais (máximo de 20.000 caracteres).");
        if (r.Action == AssistantAction.CreateSchedule && input.Length < 20) throw new DomainException("Descreva o escopo do projeto (pelo menos algumas frases) para gerar o cronograma.");
        if (r.Action == AssistantAction.Ask && input.Length == 0) throw new DomainException("Escreva a pergunta.");
        if (r.ProjectId is null && r.Action is not (AssistantAction.CreateSchedule or AssistantAction.Ask)) throw new DomainException("Escolha o projeto a ser analisado.");

        if (RepositoryActions.IsRepository(r.Action)) return await RunRepositoryAsync(r, account, model, input, ct);

        ProjectContext? context = null;
        if (r.ProjectId is { } projectId && r.Action != AssistantAction.CreateSchedule) context = await contextBuilder.BuildAsync(projectId, ct);

        var key = account.EncryptedApiKey is null ? null : secrets.Unprotect(account.EncryptedApiKey);
        var sw = Stopwatch.StartNew();
        var text = await completion.CompleteAsync(new AiCompletionRequest(
            account.Provider, account.AuthMode, account.BaseUrl, key, model,
            AssistantPrompts.System(r.Action), AssistantPrompts.User(context?.Text, input, r.Action)), ct);
        var elapsed = (int)sw.ElapsedMilliseconds;

        if (r.Action == AssistantAction.ReviewSchedule)
        {
            var review = ScheduleReviewParser.Parse(text, await schedules.GetAsync(r.ProjectId!.Value, ct));
            return review is null
                ? new(r.Action, text, null, account.Provider, model ?? "(padrão do CLI)", elapsed, context?.Truncated ?? false, "Não foi possível interpretar a resposta como revisão de cronograma. Veja o texto abaixo ou tente novamente (um modelo maior costuma acertar o formato).")
                : new(r.Action, ReviewMarkdown(review), null, account.Provider, model ?? "(padrão do CLI)", elapsed, context?.Truncated ?? false,
                    review.Discarded > 0 ? $"{review.Discarded} ajuste(s) sugerido(s) pela IA foram descartados por não corresponderem ao cronograma atual." : context?.Truncated == true ? "O projeto é grande: parte dos registros mais antigos ficou de fora da análise." : null, review);
        }

        if (r.Action != AssistantAction.CreateSchedule)
            return new(r.Action, text, null, account.Provider, model ?? "(padrão do CLI)", elapsed, context?.Truncated ?? false,
                context?.Truncated == true ? "O projeto é grande: parte dos registros mais antigos ficou de fora da análise." : null);

        var plan = TryParsePlan(text);
        return plan is null
            ? new(r.Action, text, null, account.Provider, model ?? "(padrão do CLI)", elapsed, false, "Não foi possível interpretar a resposta como cronograma. Veja o texto abaixo ou tente novamente (um modelo maior costuma acertar o formato).")
            : new(r.Action, PlanMarkdown(plan), plan, account.Provider, model ?? "(padrão do CLI)", elapsed, false, null);
    }

    /// <summary>Análises técnicas: lê os repositórios do projeto nas APIs dos serviços e entrega ao modelo um retrato técnico (sem segredos).</summary>
    private async Task<AssistantRunResponse> RunRepositoryAsync(AssistantRunRequest r, AiAccount account, string? model, string input, CancellationToken ct)
    {
        var plan = RepositoryActions.PlanFor(r.Action);
        var context = await repositoryContext.BuildAsync(r.ProjectId!.Value, r.RepositoryUrl, plan.Focus, plan.CodeFiles, plan.Vulnerabilities, ct);
        if (!context.AnyReadable)
            throw new DomainException("Não foi possível ler nenhum repositório do projeto: " + string.Join(" ", context.Repositories.Select(x => $"{x.Name}: {x.Message}")));

        var key = account.EncryptedApiKey is null ? null : secrets.Unprotect(account.EncryptedApiKey);
        var sw = Stopwatch.StartNew();
        var text = await completion.CompleteAsync(new AiCompletionRequest(
            account.Provider, account.AuthMode, account.BaseUrl, key, model, AssistantPrompts.System(r.Action), AssistantPrompts.User(context.Text, input, r.Action)), ct);

        var warnings = new List<string>();
        var failed = context.Repositories.Where(x => x.Status != RepositoryContextStatus.Ok).ToList();
        if (failed.Count > 0) warnings.Add($"{failed.Count} repositório(s) não puderam ser lidos: {string.Join("; ", failed.Select(x => $"{x.Name} ({x.Message})"))}");
        if (context.Truncated) warnings.Add("Os repositórios são grandes: a análise considerou uma amostra dos arquivos.");
        var hidden = context.Repositories.Sum(x => x.SecretsHidden);
        if (hidden > 0) warnings.Add($"{hidden} possível(is) segredo(s) foram ocultados antes do envio ao modelo.");
        return new(r.Action, text, null, account.Provider, model ?? "(padrão do CLI)", (int)sw.ElapsedMilliseconds, context.Truncated, warnings.Count == 0 ? null : string.Join(" ", warnings), null, context.Repositories);
    }

    private static string ReviewMarkdown(ScheduleReview r)
    {
        var lines = new List<string> { r.Summary, "", "## Riscos" };
        lines.AddRange(r.Risks.Count == 0 ? ["Nenhum risco relevante identificado."] : r.Risks.Select(k => $"- **{k.Title}** ({k.Severity}): {k.Description}"));
        lines.Add("\n## Ajustes propostos");
        lines.AddRange(r.Adjustments.Count == 0 ? ["Nenhum ajuste necessário."] : r.Adjustments.Select((a, i) => $"{i + 1}. **{a.Title}** — {(a.TaskName is null ? "" : $"#{a.TaskRow} {a.TaskName}: ")}{a.CurrentText} → {a.ProposedText}. {a.Rationale}"));
        return string.Join("\n", lines);
    }

    // ---- ajustes aprovados ----

    private const int MaxDuration = 365;

    public async Task<ApplyAdjustmentResponse> ApplyAdjustmentAsync(ApplyAdjustmentRequest request, CancellationToken ct = default)
    {
        var adj = request.Adjustment;
        var projectId = request.ProjectId;
        var before = await schedules.GetAsync(projectId, ct);
        ScheduleTaskResponse Find(Guid? id, string what) => before.Tasks.FirstOrDefault(t => t.Id == id) ?? throw new ConflictException($"{what} não existe mais no cronograma. Gere a revisão novamente.");
        void Same(string expected, string actual)
        {
            if (expected != actual) throw new ConflictException("O cronograma mudou desde a análise da IA (este item já foi alterado). Gere a revisão novamente para ver ajustes atualizados.");
        }
        static void NotDone(ScheduleTaskResponse t)
        {
            if (t.IsSummary) throw new DomainException("Fases (tarefas-resumo) não são ajustadas diretamente: ajuste as tarefas dentro delas.");
            if (t.PercentComplete >= 100) throw new DomainException($"A tarefa #{t.RowNumber} já está concluída.");
        }
        UpdateTaskRequest Edit(ScheduleTaskResponse t, int? duration = null, DateOnly? start = null, string? resources = null, IReadOnlyList<DependencyRequest>? preds = null)
            => new(t.Name, duration ?? t.DurationDays, start ?? t.PlannedStart, t.PercentComplete, resources ?? t.ResourceNames, t.Notes, preds ?? t.Predecessors.Select(p => new DependencyRequest(p.TaskId, p.Type, p.LagDays)).ToList());

        ScheduleResponse after;
        Guid commentTask;
        var target = before.Tasks.FirstOrDefault(t => t.Id == adj.TaskId);

        switch (adj.Type)
        {
            case AdjustmentType.ChangeDuration:
            {
                var t = Find(adj.TaskId, "A tarefa"); NotDone(t);
                if (adj.DurationDays is null or < 0 or > MaxDuration) throw new DomainException($"A duração deve estar entre 0 e {MaxDuration} dias.");
                Same(adj.ExpectedCurrent, t.DurationDays.ToString(System.Globalization.CultureInfo.InvariantCulture));
                after = await schedules.UpdateTaskAsync(projectId, t.Id, Edit(t, duration: adj.DurationDays), ct);
                commentTask = t.Id;
                break;
            }
            case AdjustmentType.ChangeStart:
            {
                var t = Find(adj.TaskId, "A tarefa"); NotDone(t);
                if (adj.Start is null) throw new DomainException("Informe a nova data de início.");
                Same(adj.ExpectedCurrent, t.PlannedStart.ToString("yyyy-MM-dd"));
                after = await schedules.UpdateTaskAsync(projectId, t.Id, Edit(t, start: adj.Start), ct);
                commentTask = t.Id;
                break;
            }
            case AdjustmentType.AssignResource:
            {
                var t = Find(adj.TaskId, "A tarefa"); NotDone(t);
                var who = (adj.Resources ?? "").Trim();
                if (who.Length is 0 or > 200) throw new DomainException("Informe o responsável (até 200 caracteres).");
                Same(adj.ExpectedCurrent, t.ResourceNames.Trim());
                after = await schedules.UpdateTaskAsync(projectId, t.Id, Edit(t, resources: who), ct);
                commentTask = t.Id;
                break;
            }
            case AdjustmentType.AddDependency:
            {
                var t = Find(adj.TaskId, "A tarefa"); NotDone(t);
                var p = Find(adj.PredecessorId, "A predecessora");
                var lag = Math.Clamp(adj.LagDays ?? 0, -365, 365);
                var existing = t.Predecessors.FirstOrDefault(x => x.TaskId == p.Id);
                Same(adj.ExpectedCurrent, existing is null ? "none" : $"{existing.Type}{existing.LagDays}");
                var preds = t.Predecessors.Where(x => x.TaskId != p.Id).Select(x => new DependencyRequest(x.TaskId, x.Type, x.LagDays)).Append(new DependencyRequest(p.Id, DependencyType.FS, lag)).ToList();
                after = await schedules.UpdateTaskAsync(projectId, t.Id, Edit(t, preds: preds), ct);
                commentTask = t.Id;
                break;
            }
            case AdjustmentType.RemoveDependency:
            {
                var t = Find(adj.TaskId, "A tarefa"); NotDone(t);
                var p = Find(adj.PredecessorId, "A predecessora");
                var existing = t.Predecessors.FirstOrDefault(x => x.TaskId == p.Id);
                if (existing is null) throw new ConflictException("Esse vínculo não existe mais. Gere a revisão novamente.");
                Same(adj.ExpectedCurrent, $"{existing.Type}{existing.LagDays}");
                after = await schedules.UpdateTaskAsync(projectId, t.Id, Edit(t, preds: t.Predecessors.Where(x => x.TaskId != p.Id).Select(x => new DependencyRequest(x.TaskId, x.Type, x.LagDays)).ToList()), ct);
                commentTask = t.Id;
                break;
            }
            case AdjustmentType.AddTask:
            {
                var anchor = Find(adj.TaskId, "A tarefa de referência");
                var name = (adj.NewTaskName ?? "").Trim();
                if (name.Length is 0 or > 200) throw new DomainException("Informe o nome da nova tarefa (até 200 caracteres).");
                if (adj.DurationDays is null or < 0 or > MaxDuration) throw new DomainException($"A duração deve estar entre 0 e {MaxDuration} dias.");
                var known = before.Tasks.Select(t => t.Id).ToHashSet();
                after = await schedules.AddTaskAsync(projectId, new AddTaskRequest(name, anchor.Id, adj.DurationDays.Value), ct);
                var created = after.Tasks.Single(t => !known.Contains(t.Id));
                if (!string.IsNullOrWhiteSpace(adj.NewTaskNotes))
                    after = await schedules.UpdateTaskAsync(projectId, created.Id, Edit(created) with { Notes = adj.NewTaskNotes.Trim() }, ct);
                commentTask = created.Id;
                target = created;
                break;
            }
            default:
                throw new DomainException("Tipo de ajuste inválido.");
        }

        // Registra o porquê no diário da tarefa: a decisão fica documentada para auditoria e base de conhecimento.
        var note = $"Ajuste aprovado via Assistente de IA — {adj.Title}. Mudança: {adj.CurrentText} → {adj.ProposedText}. Motivo: {adj.Rationale}";
        await comments.AddAsync(projectId, commentTask, new CommentRequest(Domain.Comments.CommentKind.Decision, note.Length > 3900 ? note[..3900] : note, null), user.Login, ct);

        var targetAfter = after.Tasks.FirstOrDefault(t => t.Id == commentTask);
        return new($"Ajuste aplicado: {adj.Title}.", before.Finish, after.Finish, target?.Finish, targetAfter?.Finish);
    }

    // ---- cronograma ----

    /// <summary>Extrai e valida o JSON do cronograma, tolerando texto ou cercas de código ao redor.</summary>
    public static SchedulePlan? TryParsePlan(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try
        {
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            if (!doc.RootElement.TryGetProperty("tasks", out var arr) || arr.ValueKind != JsonValueKind.Array) return null;
            var tasks = new List<SchedulePlanTask>();
            foreach (var item in arr.EnumerateArray().Take(MaxPlanTasks))
            {
                var name = Str(item, "name");
                if (string.IsNullOrWhiteSpace(name)) continue;
                var level = Math.Clamp(Int(item, "level") ?? 1, 0, 2);
                var duration = level == 0 ? 0 : Math.Clamp(Int(item, "durationDays") ?? 1, 0, 365);
                var deps = item.TryGetProperty("dependsOn", out var d) && d.ValueKind == JsonValueKind.Array
                    ? d.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)).Select(x => x.GetInt32()).Distinct().ToList() : [];
                tasks.Add(new(Clip(name, 200), duration, level, Clip(Str(item, "resources"), 200), deps, Clip(Str(item, "notes"), 2000)));
            }
            if (tasks.Count == 0) return null;
            // Dependências só apontam para tarefas anteriores da lista (e nunca para fases).
            tasks = tasks.Select((t, i) => t with { DependsOn = t.Level == 0 ? [] : (t.DependsOn ?? []).Where(p => p >= 1 && p <= i && tasks[p - 1].Level > 0).ToList() }).ToList();
            var assumptions = doc.RootElement.TryGetProperty("assumptions", out var a) && a.ValueKind == JsonValueKind.Array
                ? a.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).Take(10).ToList() : [];
            return new(tasks, Clip(Str(doc.RootElement, "summary"), 1000), assumptions);
        }
        catch (JsonException) { return null; }
    }

    private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static int? Int(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : null;
    private static string Clip(string s, int max) => s.Trim().Length > max ? s.Trim()[..max] : s.Trim();

    private static string PlanMarkdown(SchedulePlan plan)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(plan.Summary)) lines.Add(plan.Summary!);
        lines.Add($"\n**{plan.Tasks.Count(t => t.Level == 0)} fases · {plan.Tasks.Count(t => t.Level > 0)} tarefas · {plan.Tasks.Sum(t => t.DurationDays)} dias úteis de esforço (somados).**");
        if (plan.Assumptions is { Count: > 0 }) { lines.Add("\n## Premissas e riscos"); lines.AddRange(plan.Assumptions.Select(a => "- " + a)); }
        return string.Join("\n", lines);
    }

    /// <summary>Cria as tarefas da proposta no cronograma do projeto, ao final dele, com hierarquia e predecessoras.</summary>
    public async Task<ApplyPlanResponse> ApplyPlanAsync(ApplyPlanRequest request, CancellationToken ct = default)
    {
        var tasks = request.Plan.Tasks;
        if (tasks.Count is 0 or > MaxPlanTasks) throw new DomainException($"A proposta deve ter entre 1 e {MaxPlanTasks} itens.");
        if (tasks.Any(t => t.Level is < 0 or > 2 || string.IsNullOrWhiteSpace(t.Name))) throw new DomainException("A proposta contém itens inválidos.");
        var current = await schedules.GetAsync(request.ProjectId, ct); // 404 se o projeto não existe
        var known = current.Tasks.Select(t => t.Id).ToHashSet();
        var ids = new List<Guid>();
        Guid? previous = null;
        foreach (var t in tasks)
        {
            current = await schedules.AddTaskAsync(request.ProjectId, new AddTaskRequest(t.Name.Trim(), t.Level == 0 ? null : previous, Math.Max(0, t.DurationDays)), ct);
            // A tarefa recém-criada é a única que ainda não conhecíamos.
            var created = current.Tasks.Single(x => !known.Contains(x.Id));
            known.Add(created.Id);
            ids.Add(created.Id);
            for (var guard = 0; guard < 4; guard++)
            {
                var level = current.Tasks.First(x => x.Id == created.Id).Level;
                if (level == t.Level) break;
                current = level < t.Level ? await schedules.IndentAsync(request.ProjectId, created.Id, ct) : await schedules.OutdentAsync(request.ProjectId, created.Id, ct);
            }
            previous = created.Id;
        }

        var dependencies = 0;
        for (var i = 0; i < tasks.Count; i++)
        {
            var t = tasks[i];
            var deps = (t.DependsOn ?? []).Where(p => p >= 1 && p <= i && tasks[p - 1].Level > 0).Select(p => new DependencyRequest(ids[p - 1], DependencyType.FS, 0)).ToList();
            var resources = string.IsNullOrWhiteSpace(t.Resources) ? null : t.Resources.Trim();
            var notes = string.IsNullOrWhiteSpace(t.Notes) ? null : t.Notes.Trim();
            var row = current.Tasks.First(x => x.Id == ids[i]);
            if (row.IsSummary || (deps.Count == 0 && resources is null && notes is null)) continue;
            current = await schedules.UpdateTaskAsync(request.ProjectId, ids[i], new UpdateTaskRequest(row.Name, row.DurationDays, row.Start, row.PercentComplete, resources, notes, deps), ct);
            dependencies += deps.Count;
        }
        return new(ids.Count, dependencies);
    }
}

using System.Globalization;
using System.Text;
using System.Text.Json;
using Kronyx.Application.Audit;
using Kronyx.Application.Resources;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Comments;
using Kronyx.Domain.Impacts;

namespace Kronyx.Application.Ai.Assistant;

public record ProjectContext(string Text, bool Truncated);

/// <summary>Resume o projeto em texto compacto para o modelo: tarefas, impactos, diário e mudanças de prazo.</summary>
public class ProjectContextBuilder(IScheduleService schedules, IResourceService resources, ICommentRepository comments, IAuditRepository audit, TimeProvider clock)
{
    private const int MaxChars = 60_000;
    private const int MaxTasks = 300, MaxImpacts = 150, MaxComments = 80, MaxAudit = 400, MaxChangeLines = 100;

    public async Task<ProjectContext> BuildAsync(Guid projectId, CancellationToken ct = default)
    {
        var schedule = await schedules.GetAsync(projectId, ct);
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var truncated = false;
        var sb = new StringBuilder();
        var leaves = schedule.Tasks.Where(t => !t.IsSummary).ToList();
        var overdue = leaves.Where(t => t.PercentComplete < 100 && t.Finish < today).ToList();

        sb.AppendLine($"# Projeto: {schedule.ProjectName}");
        sb.AppendLine($"Hoje: {today:yyyy-MM-dd}. Período: {schedule.Start:yyyy-MM-dd} a {schedule.Finish:yyyy-MM-dd}. Progresso geral: {schedule.PercentComplete}%.");
        sb.AppendLine($"Tarefas: {leaves.Count} (concluídas {leaves.Count(t => t.PercentComplete >= 100)}, atrasadas {overdue.Count}, sem responsável {leaves.Count(t => string.IsNullOrWhiteSpace(t.ResourceNames))}).");

        sb.AppendLine("\n## Tarefas (#linha | nome | início→término | % | responsáveis | situação | predecessoras)");
        var phase = string.Empty;
        foreach (var t in schedule.Tasks.Take(MaxTasks))
        {
            if (t.IsSummary) { if (t.Level == 0) phase = t.Name; sb.AppendLine($"{new string(' ', t.Level * 2)}[FASE] #{t.RowNumber} {t.Name} ({t.PercentComplete}%)"); continue; }
            var late = t.PercentComplete < 100 && t.Finish < today ? $" ATRASADA {today.DayNumber - t.Finish.DayNumber}d" : t.PercentComplete >= 100 ? " concluída" : string.Empty;
            var preds = t.Predecessors.Count == 0 ? string.Empty : " | pred: " + string.Join(",", t.Predecessors.Select(p => $"#{p.RowNumber}"));
            var who = string.IsNullOrWhiteSpace(t.ResourceNames) ? "sem responsável" : t.ResourceNames;
            sb.AppendLine($"{new string(' ', t.Level * 2)}#{t.RowNumber} {t.Name} | {t.Start:yyyy-MM-dd}→{t.Finish:yyyy-MM-dd} | {t.PercentComplete}% | {who}{late}{preds}");
        }
        if (schedule.Tasks.Count > MaxTasks) { sb.AppendLine($"… (+{schedule.Tasks.Count - MaxTasks} tarefas omitidas)"); truncated = true; }

        var workload = leaves.Where(t => t.PercentComplete < 100)
            .SelectMany(t => (string.IsNullOrWhiteSpace(t.ResourceNames) ? "(sem responsável)" : t.ResourceNames).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(n => (Name: n, Task: t)))
            .GroupBy(x => x.Name).OrderByDescending(g => g.Count()).ToList();
        sb.AppendLine("\n## Carga por responsável (tarefas em aberto)");
        foreach (var g in workload) sb.AppendLine($"- {g.Key}: {g.Count()} em aberto, {g.Count(x => x.Task.Finish < today)} atrasadas, {g.Sum(x => x.Task.DurationDays)} dias úteis de duração somada");

        var rows = schedule.Tasks.ToDictionary(t => t.Id, t => (t.RowNumber, t.Name));
        string Ref(Guid id) => rows.TryGetValue(id, out var r) ? $"#{r.RowNumber} {r.Name}" : "tarefa excluída";

        var impacts = schedule.Tasks.SelectMany(t => t.Impacts.Select(i => (Task: t, Impact: i))).OrderBy(x => x.Impact.Resolved).ThenByDescending(x => x.Impact.CreatedAt).ToList();
        sb.AppendLine($"\n## Impactos registrados ({impacts.Count(x => !x.Impact.Resolved)} abertos, {impacts.Count(x => x.Impact.Resolved)} resolvidos)");
        if (impacts.Count == 0) sb.AppendLine("(nenhum impacto cadastrado)");
        foreach (var (task, i) in impacts.Take(MaxImpacts))
            sb.AppendLine($"- #{task.RowNumber} {task.Name} — {(i.Resolved ? "resolvido" : "ABERTO")} · {i.Category} · severidade {i.Severity} · +{i.DelayDays}d · {Clip(i.Description, 400)} ({i.CreatedAt:yyyy-MM-dd})");
        if (impacts.Count > MaxImpacts) truncated = true;

        await AppendFinancialsAsync(sb, projectId, schedule, today, ct);

        var diary = await comments.ListByProjectAsync(projectId, MaxComments + 1, ct);
        sb.AppendLine("\n## Diário do projeto (mais recentes primeiro)");
        if (diary.Count == 0) sb.AppendLine("(nenhum registro no diário)");
        foreach (var c in diary.Take(MaxComments))
            sb.AppendLine($"- {c.OccurredOn:yyyy-MM-dd} · {c.Kind} · {Ref(c.TaskId)} ({c.CreatedBy}): {Clip(c.Content, 500)}");
        if (diary.Count > MaxComments) { sb.AppendLine("… (registros mais antigos omitidos)"); truncated = true; }

        var history = await audit.ListByProjectAsync(projectId, MaxAudit, ct);
        var changes = history.Select(e => (Entry: e, Fields: ParseDateChanges(e))).Where(x => x.Fields.Count > 0).ToList();
        sb.AppendLine("\n## Mudanças de prazo, duração e % (auditoria, mais recentes primeiro)");
        if (changes.Count == 0) sb.AppendLine("(sem mudanças registradas)");
        foreach (var (e, fields) in changes.Take(MaxChangeLines))
            sb.AppendLine($"- {e.At:yyyy-MM-dd} · {e.ChangedBy} · {(e.Action == AuditAction.Recalculated ? "recálculo automático" : e.Action.ToString())} · {e.TaskName}: {string.Join("; ", fields)}");
        if (changes.Count > MaxChangeLines) truncated = true;

        var text = sb.ToString();
        if (text.Length > MaxChars) { text = text[..MaxChars] + "\n… (contexto cortado por tamanho)"; truncated = true; }
        return new(text, truncated);
    }

    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");
    private static string Money(decimal v) => v.ToString("C2", Br);
    private static string RecurrenceLabel(string r) => r switch { "Weekly" => "semanal", "Monthly" => "mensal", "Quarterly" => "trimestral", "Semiannual" => "semestral", _ => "anual" };
    private static string Pct(decimal v) => v.ToString("0.#", Br) + "%";

    /// <summary>Custos, orçamento e retorno: o modelo só enxerga números já calculados pelo sistema (não recalcula nem inventa).</summary>
    private async Task AppendFinancialsAsync(StringBuilder sb, Guid projectId, ScheduleResponse schedule, DateOnly today, CancellationToken ct)
    {
        var cost = await resources.GetProjectCostAsync(projectId, ct);
        var registered = await resources.ListAsync(projectId, ct);
        var byTask = cost.Tasks.ToDictionary(t => t.TaskId);

        sb.AppendLine("\n## Financeiro");
        sb.AppendLine("Regra do custo estimado: mão de obra + outros custos. Mão de obra: custo da tarefa = duração (dias úteis) × 8 h × valor/hora de cada recurso vinculado a ela; marcos custam 0; fases apenas somam as subtarefas. Outros custos: Capex (investimento) e Opex (operacional), fixos ou variáveis (valor unitário × quantidade), cadastrados no projeto. Executado = custo da tarefa × % concluído + outros custos já realizados.");
        sb.AppendLine($"- Valor planejado (orçamento): {(cost.PlannedValue > 0 ? Money(cost.PlannedValue) : "não informado")}");
        sb.AppendLine($"- Custo estimado total: {Money(cost.TotalCost)} = mão de obra {Money(cost.LaborCost)} ({cost.TotalHours:0.#} h) + outros custos {Money(cost.OtherCost)}");
        sb.AppendLine($"- Executado até agora: {Money(cost.ExecutedCost)}{(cost.TotalCost > 0 ? $" ({Pct(cost.ExecutedCost / cost.TotalCost * 100)} do estimado)" : "")}");
        sb.AppendLine($"- Valor de retorno esperado (ganho/economia do projeto): {(cost.ReturnValue > 0 ? Money(cost.ReturnValue) : "não informado")}");
        if (cost.PlannedValue > 0)
        {
            var variance = cost.PlannedValue - cost.TotalCost;
            sb.AppendLine($"- Orçamento: {Pct(cost.TotalCost / cost.PlannedValue * 100)} consumido pelo custo estimado; {(variance >= 0 ? $"folga de {Money(variance)}" : $"ESTOURO de {Money(-variance)}")}");
        }
        if (cost.ReturnValue > 0)
        {
            var gain = cost.ReturnValue - cost.TotalCost;
            sb.AppendLine($"- Resultado previsto: {(gain >= 0 ? "LUCRO" : "PREJUÍZO")} de {Money(Math.Abs(gain))} (retorno − custo estimado){(cost.TotalCost > 0 ? $"; ROI {Pct(gain / cost.TotalCost * 100)}; retorno de {Money(cost.ReturnValue / cost.TotalCost)} para cada R$ 1,00 de custo" : "")}");
            if (cost.PlannedValue > 0) sb.AppendLine($"- Se todo o orçamento for gasto: ganho de {Money(cost.ReturnValue - cost.PlannedValue)}");
        }

        sb.AppendLine("\n### Recursos do projeto (nome | função | R$/h | horas alocadas | custo | % do custo | executado)");
        if (registered.Count == 0) sb.AppendLine("(nenhum recurso cadastrado)");
        foreach (var r in registered.OrderByDescending(r => cost.Resources.FirstOrDefault(c => c.ResourceId == r.Id)?.Cost ?? 0).ThenBy(r => r.Name))
        {
            var c = cost.Resources.FirstOrDefault(x => x.ResourceId == r.Id);
            sb.AppendLine($"- {r.Name} | {(string.IsNullOrWhiteSpace(r.Role) ? "sem função" : r.Role)} | {(r.HourlyRate > 0 ? Money(r.HourlyRate) : "SEM VALOR/HORA")} | " +
                          (c is null ? "não alocado a tarefas" : $"{c.Hours:0.#} h | {Money(c.Cost)} | {(cost.TotalCost > 0 ? Pct(c.Cost / cost.TotalCost * 100) : "0%")} | {Money(c.ExecutedCost)}"));
        }

        sb.AppendLine("\n### Outros custos do projeto (descrição | Capex/Opex | fixo/variável | data | situação | total)");
        if (cost.Expenses.Count == 0) sb.AppendLine("(nenhum outro custo cadastrado além da mão de obra)");
        else
        {
            sb.AppendLine($"Capex {Money(cost.Capex)} · Opex {Money(cost.Opex)} · Fixos {Money(cost.FixedCost)} · Variáveis {Money(cost.VariableCost)} · Realizado {Money(cost.OtherIncurred)} · Previsto {Money(cost.OtherCost - cost.OtherIncurred)}");
            if (cost.RecurringMonthly > 0) sb.AppendLine($"Custos variáveis recorrentes: equivalem a {Money(cost.RecurringMonthly)} por mês ({Money(cost.RecurringMonthly * 12)} por ano) — o valor de cada custo abaixo é o de UMA ocorrência e NÃO foi multiplicado pelas repetições no custo estimado.");
            foreach (var e in cost.Expenses.OrderByDescending(e => e.Total).Take(25))
                sb.AppendLine($"- {e.Name} | {e.Nature} | {(e.Behavior == "Fixed" ? "fixo" : "variável")}{(e.Recurrence is { } rec ? $" recorrente ({RecurrenceLabel(rec)}, ≈ {Money(e.MonthlyEquivalent)}/mês)" : "")} | {e.Date:yyyy-MM-dd} | {(e.Incurred ? "realizado" : "previsto")} | {Money(e.Total)}");
            if (cost.Expenses.Count > 25) sb.AppendLine($"… (+{cost.Expenses.Count - 25} custos menores omitidos)");
        }

        sb.AppendLine("\n### Custo por fase");
        var phases = new List<(string Name, decimal Cost, decimal Done)>();
        foreach (var t in schedule.Tasks)
        {
            if (t.Level == 0) phases.Add((t.Name, 0, 0));
            if (!t.IsSummary && phases.Count > 0 && byTask.TryGetValue(t.Id, out var tc))
                phases[^1] = (phases[^1].Name, phases[^1].Cost + tc.Cost, phases[^1].Done + tc.ExecutedCost);
        }
        foreach (var p in phases.Where(p => p.Cost > 0).OrderByDescending(p => p.Cost))
            sb.AppendLine($"- {p.Name}: {Money(p.Cost)} ({Pct(p.Cost / cost.TotalCost * 100)} do custo), executado {Money(p.Done)}");
        if (phases.All(p => p.Cost == 0)) sb.AppendLine("(sem custo por fase: vincule recursos com valor/hora às tarefas)");

        sb.AppendLine("\n### Maiores custos por tarefa (#linha | nome | recursos | dias | custo | % concluído)");
        foreach (var t in schedule.Tasks.Where(t => !t.IsSummary && byTask.ContainsKey(t.Id)).OrderByDescending(t => byTask[t.Id].Cost).Take(15))
            sb.AppendLine($"- #{t.RowNumber} {t.Name} | {t.ResourceNames} | {t.DurationDays}d | {Money(byTask[t.Id].Cost)} | {t.PercentComplete}%{(t.PercentComplete < 100 && t.Finish < today ? " | ATRASADA" : "")}");

        var noRate = registered.Where(r => r.HourlyRate <= 0).Select(r => r.Name).ToList();
        var unassigned = schedule.Tasks.Where(t => !t.IsSummary && !t.IsMilestone && string.IsNullOrWhiteSpace(t.ResourceNames)).ToList();
        sb.AppendLine("\n### Pontos de atenção do custo");
        sb.AppendLine(noRate.Count > 0 ? $"- Recursos sem valor/hora (custo subestimado): {string.Join(", ", noRate)}" : "- Todos os recursos têm valor/hora.");
        sb.AppendLine(unassigned.Count > 0 ? $"- {unassigned.Count} tarefa(s) sem recurso, fora do custo: {string.Join(", ", unassigned.Take(10).Select(t => $"#{t.RowNumber}"))}{(unassigned.Count > 10 ? "…" : "")}" : "- Todas as tarefas têm recurso.");

        // Custo do atraso: quanto custa, por dia útil, manter a equipe das tarefas em aberto.
        var open = schedule.Tasks.Where(t => !t.IsSummary && !t.IsMilestone && t.PercentComplete < 100).ToList();
        var rates = registered.ToDictionary(r => r.Name, r => r.HourlyRate, StringComparer.OrdinalIgnoreCase);
        var teamNames = open.SelectMany(t => t.ResourceNames.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Distinct(StringComparer.OrdinalIgnoreCase);
        var dailyBurn = teamNames.Sum(n => rates.GetValueOrDefault(n)) * ResourceService.HoursPerDay;
        var openDelay = schedule.Tasks.SelectMany(t => t.Impacts).Where(i => !i.Resolved).Sum(i => i.DelayDays);
        sb.AppendLine("\n### Custo do atraso (estimativa)");
        sb.AppendLine($"- Custo de manter a equipe das tarefas em aberto por 1 dia útil: {Money(dailyBurn)} (soma do valor/hora dos recursos em tarefas abertas × 8 h)");
        sb.AppendLine($"- Impactos abertos somam +{openDelay} dia(s) de atraso registrado{(openDelay > 0 && dailyBurn > 0 ? $", ou cerca de {Money(openDelay * dailyBurn)} se todos se somarem ao prazo" : "")}");
    }

    private static readonly Dictionary<string, string> Labels = new() { ["finish"] = "término", ["start"] = "início", ["durationDays"] = "duração (d)", ["percentComplete"] = "%", ["status"] = "estado" };

    private static List<string> ParseDateChanges(TaskAuditEntry e)
    {
        if (e.Action is AuditAction.CommentAdded or AuditAction.CommentEdited or AuditAction.CommentRemoved or AuditAction.ImpactAdded or AuditAction.ImpactEdited
            or AuditAction.ImpactResolved or AuditAction.ImpactReopened or AuditAction.ImpactRemoved) return [];
        try
        {
            var list = JsonSerializer.Deserialize<List<FieldChange>>(e.Changes, new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
            return list.Where(c => Labels.ContainsKey(c.Field) && c.From is not null && c.To is not null).Select(c => $"{Labels[c.Field]} {c.From} → {c.To}").ToList();
        }
        catch (JsonException) { return []; }
    }

    private static string Clip(string text, int max)
    {
        var flat = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return flat.Length > max ? flat[..max] + "…" : flat;
    }
}

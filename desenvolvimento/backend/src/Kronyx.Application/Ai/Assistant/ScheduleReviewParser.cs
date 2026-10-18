using System.Globalization;
using System.Text.Json;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Ai.Assistant;

/// <summary>
/// Lê a resposta da IA e a confronta com o cronograma real: só sobrevivem ajustes que apontam para tarefas existentes,
/// com valores válidos e que de fato mudam alguma coisa. Nada vindo do modelo é aplicado sem passar por aqui.
/// </summary>
public static class ScheduleReviewParser
{
    public const int MaxAdjustments = 15;
    private const int MaxRisks = 12;

    public static ScheduleReview? Parse(string text, ScheduleResponse schedule)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try
        {
            using var doc = JsonDocument.Parse(text[start..(end + 1)]);
            var root = doc.RootElement;
            var byRow = schedule.Tasks.ToDictionary(t => t.RowNumber);

            var risks = new List<ScheduleRisk>();
            if (root.TryGetProperty("risks", out var rs) && rs.ValueKind == JsonValueKind.Array)
                foreach (var r in rs.EnumerateArray().Take(MaxRisks))
                {
                    var title = Str(r, "title");
                    if (title.Length == 0) continue;
                    var rows = r.TryGetProperty("rows", out var rr) && rr.ValueKind == JsonValueKind.Array
                        ? rr.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out _)).Select(x => x.GetInt32()).Where(byRow.ContainsKey).Distinct().ToList() : [];
                    risks.Add(new(Clip(title, 160), Enum.TryParse<ReviewSeverity>(Str(r, "severity"), true, out var sev) ? sev : ReviewSeverity.Medium, Clip(Str(r, "description"), 1200), NullIfEmpty(Clip(Str(r, "evidence"), 800)), rows));
                }

            var adjustments = new List<ScheduleAdjustment>();
            var discarded = 0;
            if (root.TryGetProperty("adjustments", out var adj) && adj.ValueKind == JsonValueKind.Array)
            {
                var n = 0;
                foreach (var a in adj.EnumerateArray())
                {
                    if (adjustments.Count >= MaxAdjustments) { discarded++; continue; }
                    var resolved = Resolve(a, byRow, $"adj-{++n}");
                    if (resolved is null) discarded++; else adjustments.Add(resolved);
                }
            }
            if (risks.Count == 0 && adjustments.Count == 0 && string.IsNullOrWhiteSpace(Str(root, "summary"))) return null;
            return new(Clip(Str(root, "summary"), 1500), risks, adjustments, discarded);
        }
        catch (JsonException) { return null; }
    }

    private static ScheduleAdjustment? Resolve(JsonElement a, Dictionary<int, ScheduleTaskResponse> byRow, string id)
    {
        if (!Enum.TryParse<AdjustmentType>(Str(a, "type"), true, out var type) || !Enum.IsDefined(type)) return null;
        var title = Clip(Str(a, "title"), 160);
        var why = Clip(Str(a, "rationale"), 1200);
        if (title.Length == 0) title = Describe(type);

        ScheduleTaskResponse? Task(string field) => Int(a, field) is { } row && byRow.TryGetValue(row, out var t) ? t : null;
        bool Editable(ScheduleTaskResponse? t) => t is { IsSummary: false } && t.PercentComplete < 100;

        ScheduleAdjustment Make(ScheduleTaskResponse t, string current, string proposed, string expected, int? duration = null, DateOnly? start = null, string? resources = null,
            ScheduleTaskResponse? pred = null, int? lag = null, string? newName = null, string? newNotes = null)
            => new(id, type, title, why, t.Id, t.RowNumber, t.Name, duration, start, resources, pred?.Id, pred?.RowNumber, pred?.Name, lag, newName, newNotes, current, proposed, expected);

        switch (type)
        {
            case AdjustmentType.ChangeDuration:
            {
                var t = Task("taskRow");
                var d = Int(a, "durationDays");
                if (!Editable(t) || d is null or < 0 or > 365 || d == t!.DurationDays) return null;
                return Make(t, $"{t.DurationDays} dias úteis", $"{d} dias úteis", t.DurationDays.ToString(CultureInfo.InvariantCulture), duration: d);
            }
            case AdjustmentType.ChangeStart:
            {
                var t = Task("taskRow");
                if (!Editable(t) || !DateOnly.TryParseExact(Str(a, "start"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var s) || s == t!.PlannedStart) return null;
                return Make(t, $"não antes de {t.PlannedStart:dd/MM/yyyy}", $"não antes de {s:dd/MM/yyyy}", t.PlannedStart.ToString("yyyy-MM-dd"), start: s);
            }
            case AdjustmentType.AssignResource:
            {
                var t = Task("taskRow");
                var who = Clip(Str(a, "resources"), 200);
                if (!Editable(t) || who.Length == 0 || who == t!.ResourceNames.Trim()) return null;
                return Make(t, string.IsNullOrWhiteSpace(t.ResourceNames) ? "sem responsável" : t.ResourceNames, who, t.ResourceNames.Trim(), resources: who);
            }
            case AdjustmentType.AddDependency:
            {
                var t = Task("taskRow");
                var p = Task("predecessorRow");
                var lag = Math.Clamp(Int(a, "lagDays") ?? 0, -365, 365);
                if (!Editable(t) || p is null || p.IsSummary || p.Id == t!.Id) return null;
                var existing = t.Predecessors.FirstOrDefault(x => x.TaskId == p.Id);
                if (existing is { Type: DependencyType.FS } && existing.LagDays == lag) return null;
                var current = existing is null ? "sem vínculo" : $"#{p.RowNumber} ({existing.Type}{(existing.LagDays == 0 ? "" : $" {existing.LagDays:+0;-0}d")})";
                return Make(t, current, $"depende de #{p.RowNumber} {p.Name} (FS{(lag == 0 ? "" : $" {lag:+0;-0}d")})", existing is null ? "none" : $"{existing.Type}{existing.LagDays}", pred: p, lag: lag);
            }
            case AdjustmentType.RemoveDependency:
            {
                var t = Task("taskRow");
                var p = Task("predecessorRow");
                var existing = t is null || p is null ? null : t.Predecessors.FirstOrDefault(x => x.TaskId == p.Id);
                if (!Editable(t) || p is null || existing is null) return null;
                return Make(t!, $"depende de #{p.RowNumber} {p.Name}", "sem esse vínculo", $"{existing.Type}{existing.LagDays}", pred: p);
            }
            default: // AddTask
            {
                var after = Task("afterRow");
                var name = Clip(Str(a, "name"), 200);
                var d = Int(a, "durationDays") ?? 1;
                if (after is null || name.Length == 0 || d is < 0 or > 365) return null;
                return Make(after, "—", $"nova tarefa «{name}» ({d} dias úteis) após #{after.RowNumber}", after.Id.ToString(), duration: d, newName: name, newNotes: NullIfEmpty(Clip(Str(a, "notes"), 2000)));
            }
        }
    }

    public static string Describe(AdjustmentType t) => t switch
    {
        AdjustmentType.ChangeDuration => "Ajustar duração", AdjustmentType.ChangeStart => "Ajustar data de início", AdjustmentType.AssignResource => "Definir responsável",
        AdjustmentType.AddDependency => "Criar dependência", AdjustmentType.RemoveDependency => "Remover dependência", _ => "Adicionar tarefa",
    };

    private static string Str(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";
    private static int? Int(JsonElement e, string name)
        => e.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i) ? i : v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), out var s) ? s : null : null;
    private static string Clip(string s, int max) => s.Trim().Length > max ? s.Trim()[..max] : s.Trim();
    private static string? NullIfEmpty(string s) => s.Length == 0 ? null : s;
}

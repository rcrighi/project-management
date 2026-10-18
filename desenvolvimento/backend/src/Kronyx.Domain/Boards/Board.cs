using Kronyx.Domain.Common;
using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Boards;

public record ColumnEdit(Guid? Id, string Name, string Color, BoardStatus Category, int? WipLimit);

/// <summary>Configuração do Board de um projeto: colunas ordenadas e a regra de qual coluna exibe cada tarefa.</summary>
public class Board
{
    public const int MaxColumns = 12;

    private readonly List<BoardColumn> _columns;
    private readonly List<BoardColumn> _added = [];
    private readonly List<BoardColumn> _removed = [];

    public Guid ProjectId { get; }
    public IReadOnlyList<BoardColumn> Columns => _columns;
    public IReadOnlyList<BoardColumn> Added => _added;
    public IReadOnlyList<BoardColumn> Removed => _removed;

    public Board(Guid projectId, IEnumerable<BoardColumn> columns)
    {
        ProjectId = projectId;
        _columns = columns.OrderBy(c => c.Position).ToList();
        if (_columns.Count == 0)
        {
            // Padrão do Azure DevOps.
            var defaults = new (string Name, string Color, BoardStatus Category)[]
            {
                ("New", "#b2b2b2", BoardStatus.New), ("Active", "#007acc", BoardStatus.Active),
                ("Resolved", "#ff9d00", BoardStatus.Resolved), ("Closed", "#339933", BoardStatus.Closed),
            };
            for (var i = 0; i < defaults.Length; i++)
            {
                var d = defaults[i];
                var column = BoardColumn.Create(projectId, new ColumnEdit(null, d.Name, d.Color, d.Category, null), i);
                _columns.Add(column);
                _added.Add(column);
            }
        }
    }

    /// <summary>Cópia da configuração de colunas de outro projeto (novas colunas, mesma ordem e regras).</summary>
    public static Board CopyOf(Guid projectId, Board source)
    {
        var columns = source.Columns
            .Select((c, i) => BoardColumn.Create(projectId, new ColumnEdit(null, c.Name, c.Color, c.Category, c.WipLimit), i))
            .ToList();
        var board = new Board(projectId, columns);
        board._added.AddRange(columns);
        return board;
    }

    /// <summary>Quadro novo com as colunas de um modelo (mesma ordem e regras).</summary>
    public static Board FromTemplate(Guid projectId, IEnumerable<Templates.TemplateColumn> source)
    {
        var columns = source
            .Select((c, i) => BoardColumn.Create(projectId, new ColumnEdit(null, c.Name, c.Color, c.Category, c.WipLimit), i))
            .ToList();
        var board = new Board(projectId, columns);
        board._added.AddRange(columns);
        return board;
    }

    /// <summary>
    /// Coluna em que a tarefa aparece: a escolhida, se ainda existir e ainda representar o estado da tarefa;
    /// senão a primeira coluna daquele estado (ou, na falta, a primeira "em andamento").
    /// </summary>
    public BoardColumn ColumnFor(ScheduleTask task)
        => (task.ColumnId is { } id ? _columns.FirstOrDefault(c => c.Id == id && c.Category == task.Status) : null)
           ?? _columns.FirstOrDefault(c => c.Category == task.Status)
           ?? _columns.FirstOrDefault(c => c.Category == BoardStatus.Active)
           ?? _columns[0];

    public BoardColumn? Find(Guid id) => _columns.FirstOrDefault(c => c.Id == id);

    /// <summary>Substitui a configuração: atualiza as colunas existentes (por id), cria as novas e remove as ausentes.</summary>
    public void Configure(IReadOnlyList<ColumnEdit> edits)
    {
        if (edits.Count > MaxColumns) throw new DomainException($"O board pode ter no máximo {MaxColumns} colunas.");
        foreach (var required in new[] { BoardStatus.New, BoardStatus.Active, BoardStatus.Closed })
            if (edits.All(e => e.Category != required))
                throw new DomainException($"É preciso ter ao menos uma coluna no estado \"{Label(required)}\".");

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in edits)
            if (!names.Add((e.Name ?? string.Empty).Trim()))
                throw new DomainException($"Já existe uma coluna chamada \"{e.Name?.Trim()}\".");

        var ids = new HashSet<Guid>();
        foreach (var e in edits)
        {
            if (e.Id is { } id && (_columns.All(c => c.Id != id) || !ids.Add(id)))
                throw new DomainException("Coluna não encontrada ou repetida na configuração.");
        }

        var result = new List<BoardColumn>(edits.Count);
        for (var i = 0; i < edits.Count; i++)
        {
            var e = edits[i];
            if (e.Id is { } id)
            {
                var existing = _columns.First(c => c.Id == id);
                existing.Apply(e, i);
                result.Add(existing);
            }
            else
            {
                var created = BoardColumn.Create(ProjectId, e, i);
                _added.Add(created);
                result.Add(created);
            }
        }

        _removed.AddRange(_columns.Where(c => !ids.Contains(c.Id)));
        _columns.Clear();
        _columns.AddRange(result);
    }

    public static string Label(BoardStatus status) => status switch
    {
        BoardStatus.New => "Proposto",
        BoardStatus.Active => "Em andamento",
        BoardStatus.Resolved => "Resolvido",
        _ => "Concluído",
    };
}

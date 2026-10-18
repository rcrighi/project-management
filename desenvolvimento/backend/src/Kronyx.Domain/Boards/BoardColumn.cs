using System.Text.RegularExpressions;
using Kronyx.Domain.Common;
using Kronyx.Domain.Schedules;

namespace Kronyx.Domain.Boards;

/// <summary>
/// Coluna do Board de um projeto. A <see cref="Category"/> é o estado do cronograma que ela representa e
/// define o % concluído (Closed = 100%, Resolved ≥ 90%, New = 0%).
/// </summary>
public partial class BoardColumn : Entity
{
    public const int MaxNameLength = 30;

    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Color { get; private set; } = "#b2b2b2";
    public BoardStatus Category { get; private set; }
    /// <summary>Limite de itens em andamento (WIP). Limite "suave": só sinaliza quando excedido.</summary>
    public int? WipLimit { get; private set; }
    public int Position { get; internal set; }

    private BoardColumn() { }

    internal static BoardColumn Create(Guid projectId, ColumnEdit edit, int position)
    {
        var column = new BoardColumn { ProjectId = projectId };
        column.Apply(edit, position);
        return column;
    }

    internal void Apply(ColumnEdit edit, int position)
    {
        var name = (edit.Name ?? string.Empty).Trim();
        if (name.Length == 0) throw new DomainException("O nome da coluna é obrigatório.");
        if (name.Length > MaxNameLength) throw new DomainException($"O nome da coluna deve ter no máximo {MaxNameLength} caracteres.");
        if (!HexColor().IsMatch(edit.Color ?? string.Empty)) throw new DomainException("Cor inválida. Use o formato #RRGGBB.");
        if (!Enum.IsDefined(edit.Category)) throw new DomainException("Estado do cronograma inválido.");
        if (edit.WipLimit is < 1 or > 99) throw new DomainException("O limite de itens deve estar entre 1 e 99.");

        Name = name;
        Color = edit.Color.ToLowerInvariant();
        Category = edit.Category;
        WipLimit = edit.WipLimit;
        Position = position;
    }

    [GeneratedRegex("^#[0-9a-fA-F]{6}$")]
    private static partial Regex HexColor();
}

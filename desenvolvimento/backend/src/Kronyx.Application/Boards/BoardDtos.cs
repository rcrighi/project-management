using Kronyx.Domain.Schedules;

namespace Kronyx.Application.Boards;

public record ColumnRequest(Guid? Id, string Name, string Color, BoardStatus Category, int? WipLimit);

/// <param name="Reassign">Para cada coluna removida, a coluna que receberá os seus cards.</param>
public record ConfigureBoardRequest(IReadOnlyList<ColumnRequest> Columns, IReadOnlyDictionary<Guid, Guid>? Reassign);

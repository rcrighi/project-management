using Kronyx.Application.Schedules;

namespace Kronyx.Application.Boards;

public interface IBoardService
{
    /// <summary>Salva as colunas do board (nome, cor, estado, limite, ordem) e reposiciona os cards afetados.</summary>
    Task<ScheduleResponse> ConfigureAsync(Guid projectId, ConfigureBoardRequest request, CancellationToken ct = default);
}

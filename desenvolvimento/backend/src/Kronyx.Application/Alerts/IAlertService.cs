namespace Kronyx.Application.Alerts;

public interface IAlertService
{
    /// <summary>
    /// Alertas de prazo: tarefas vencidas, tarefas que vencem em até <paramref name="dueSoonDays"/> dias e projetos em andamento
    /// sem atividade há <paramref name="staleDays"/> dias. Sem <paramref name="projectId"/>, varre todos os projetos.
    /// </summary>
    Task<AlertsResponse> GetAsync(Guid? projectId, int? dueSoonDays, int? staleDays, CancellationToken ct = default);
}

using Kronyx.Application.Notifications;

namespace Kronyx.Api;

/// <summary>
/// Verifica de tempos em tempos os projetos com o acompanhamento de atividades ligado e envia, uma vez por dia útil, o lembrete
/// das atividades sem atualização. Configuração: <c>TaskUpdates:Enabled</c>, <c>TaskUpdates:CheckMinutes</c> (10) e
/// <c>TaskUpdates:SendHourUtc</c> (11 = 08:00 em Brasília).
/// </summary>
public class TaskUpdateReminderWorker(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<TaskUpdateReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!config.GetValue("TaskUpdates:Enabled", true)) return;
        var every = TimeSpan.FromMinutes(Math.Max(1, config.GetValue("TaskUpdates:CheckMinutes", 10)));
        var hour = Math.Clamp(config.GetValue("TaskUpdates:SendHourUtc", 11), 0, 23);

        using var timer = new PeriodicTimer(every);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var sent = await scope.ServiceProvider.GetRequiredService<ITaskUpdateReminderService>().RunDueAsync(clock.GetUtcNow().UtcDateTime, hour, stoppingToken);
                    if (sent > 0) logger.LogInformation("Lembretes de atividades sem atualização enviados: {Count} projeto(s).", sent);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "Falha ao enviar os lembretes de atividades sem atualização.");
                }
            }
        }
        catch (OperationCanceledException) { /* encerrando */ }
    }
}

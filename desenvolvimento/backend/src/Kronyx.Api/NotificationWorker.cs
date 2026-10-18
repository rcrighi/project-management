using Kronyx.Application.Notifications;

namespace Kronyx.Api;

/// <summary>Envia em segundo plano as notificações enfileiradas; alterações próximas do mesmo tipo viram um único e-mail.</summary>
public class NotificationWorker(NotificationQueue queue, IServiceScopeFactory scopes, IConfiguration config, ILogger<NotificationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var window = TimeSpan.FromSeconds(Math.Max(0, config.GetValue("Notifications:BatchSeconds", 5.0)));
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                if (window > TimeSpan.Zero) await Task.Delay(window, stoppingToken); // junta o que chegar nesse intervalo
                var batch = new List<ProjectNotification>();
                while (queue.Reader.TryRead(out var item)) batch.Add(item);

                foreach (var notification in NotificationBatcher.Merge(batch))
                {
                    try
                    {
                        using var scope = scopes.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<NotificationDelivery>().DeliverAsync(notification, ct: stoppingToken);
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        logger.LogError(e, "Falha ao enviar a notificação \"{Title}\" do projeto {Project}.", notification.Title, notification.ProjectId);
                    }
                }
            }
        }
        catch (OperationCanceledException) { /* encerrando */ }
    }
}

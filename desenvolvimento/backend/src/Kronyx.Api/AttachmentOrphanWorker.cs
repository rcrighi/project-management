using Kronyx.Application.Attachments;

namespace Kronyx.Api;

/// <summary>Rede de segurança: de tempos em tempos apaga do disco os arquivos de anexos que não existem mais no banco.</summary>
public class AttachmentOrphanWorker(IServiceScopeFactory scopes, ILogger<AttachmentOrphanWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); // deixa a API subir (e as migrações rodarem) antes
            using var timer = new PeriodicTimer(TimeSpan.FromHours(6));
            do
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    var purged = await scope.ServiceProvider.GetRequiredService<AttachmentCleaner>().PurgeOrphansAsync(stoppingToken);
                    if (purged > 0) logger.LogInformation("Varredura de anexos: {Count} arquivo(s) órfão(s) apagado(s).", purged);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "Falha na varredura de arquivos órfãos de anexos.");
                }
            } while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) { /* encerrando */ }
    }
}

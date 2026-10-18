using System.Threading.Channels;
using Kronyx.Domain.Notifications;

namespace Kronyx.Application.Notifications;

/// <summary>Alteração do projeto a ser comunicada aos grupos que assinaram o tipo.</summary>
/// <param name="DirectTo">Quando informado, o aviso vai só para estas pessoas (ex.: mencionadas num comentário), ignorando os grupos.</param>
public record ProjectNotification(Guid ProjectId, NotificationCategory Category, string Title, IReadOnlyList<string> Lines, string Actor, IReadOnlyList<NotificationRecipient>? DirectTo = null)
{
    public bool IsDirect => DirectTo is { Count: > 0 };
}

public interface INotificationPublisher
{
    /// <summary>Enfileira a notificação; o envio acontece em segundo plano e nunca atrasa nem derruba a operação.</summary>
    void Publish(ProjectNotification notification);
}

/// <summary>Fila em memória entre quem altera o projeto e o envio dos e-mails.</summary>
public class NotificationQueue
{
    private readonly Channel<ProjectNotification> _channel = Channel.CreateBounded<ProjectNotification>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<ProjectNotification> Reader => _channel.Reader;
    public bool TryWrite(ProjectNotification n) => _channel.Writer.TryWrite(n);
}

public class QueueNotificationPublisher(NotificationQueue queue) : INotificationPublisher
{
    public void Publish(ProjectNotification notification) => queue.TryWrite(notification);
}

/// <summary>Agrupa avisos do mesmo projeto e tipo que chegam juntos (ex.: edição em lote), para não lotar a caixa de e-mail.</summary>
public static class NotificationBatcher
{
    public const int MaxLines = 40;

    public static IReadOnlyList<ProjectNotification> Merge(IEnumerable<ProjectNotification> items)
        => items.Where(n => n.IsDirect).Concat(Grouped(items.Where(n => !n.IsDirect))).ToList();

    private static IEnumerable<ProjectNotification> Grouped(IEnumerable<ProjectNotification> items)
        => items.GroupBy(n => (n.ProjectId, n.Category)).Select(g =>
        {
            var list = g.ToList();
            if (list.Count == 1) return list[0];
            var lines = list.SelectMany(n => n.Lines).Distinct().ToList();
            var actors = list.Select(n => n.Actor).Distinct().ToList();
            var shown = lines.Take(MaxLines).ToList();
            if (lines.Count > MaxLines) shown.Add($"… e mais {lines.Count - MaxLines} alteração(ões).");
            return new ProjectNotification(g.Key.ProjectId, g.Key.Category, $"{list.Count} alterações em {CategoryLabels.Of(g.Key.Category).ToLowerInvariant()}", shown, string.Join(", ", actors));
        });
}

public static class CategoryLabels
{
    public static string Of(NotificationCategory c) => c switch
    {
        NotificationCategory.Project => "Cadastro do projeto",
        NotificationCategory.Schedule => "Cronograma",
        NotificationCategory.Tasks => "Tarefas",
        NotificationCategory.Impacts => "Impactos",
        NotificationCategory.Comments => "Diário",
        NotificationCategory.Resources => "Recursos",
        NotificationCategory.Financial => "Financeiro",
        _ => c.ToString(),
    };
}

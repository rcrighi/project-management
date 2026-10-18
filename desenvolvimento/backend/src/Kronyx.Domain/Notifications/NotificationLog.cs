using Kronyx.Domain.Common;

namespace Kronyx.Domain.Notifications;

/// <summary>Registro de um disparo de notificação: o que foi enviado, para quantos e se houve falha.</summary>
public class NotificationLog : Entity
{
    public Guid ProjectId { get; private set; }
    public DateTime At { get; private set; }
    public NotificationCategory Category { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string Groups { get; private set; } = string.Empty;
    public int Recipients { get; private set; }
    public int Sent { get; private set; }
    public int Failed { get; private set; }
    public string Error { get; private set; } = string.Empty;
    public bool IsTest { get; private set; }

    private NotificationLog() { }

    public static NotificationLog Create(Guid projectId, DateTime at, NotificationCategory category, string title, string groups, int recipients, int sent, int failed, string? error, bool isTest)
        => new()
        {
            ProjectId = projectId, At = at, Category = category, Title = Clip(title, 200), Groups = Clip(groups, 300),
            Recipients = recipients, Sent = sent, Failed = failed, Error = Clip(error ?? string.Empty, 500), IsTest = isTest,
        };

    private static string Clip(string s, int max) => s.Length > max ? s[..max] : s;
}

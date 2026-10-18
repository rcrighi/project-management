using Kronyx.Domain.Alerts;
using Kronyx.Domain.Common;

namespace Kronyx.Domain.Notifications;

/// <summary>
/// Configuração de notificação de um projeto: pausa os e-mails do projeto, escolhe os tipos de alteração que geram aviso
/// e ajusta os limites dos alertas de prazo. Sem registro, vale o padrão (tudo ativo, limites do sistema).
/// </summary>
public class ProjectNotificationSettings : Entity
{
    public Guid ProjectId { get; private set; }
    /// <summary>Desligado, nenhum grupo de signatários do projeto recebe e-mail (menções diretas continuam sendo enviadas).</summary>
    public bool EmailEnabled { get; private set; } = true;
    /// <summary>Um bit por <see cref="NotificationCategory"/> que pode gerar aviso neste projeto.</summary>
    public int EnabledMask { get; private set; } = AllMask;
    /// <summary>Dias de antecedência para uma tarefa contar como "a vencer"; nulo usa o padrão do sistema.</summary>
    public int? DueSoonDays { get; private set; }
    /// <summary>Dias sem atualização para o projeto ser alertado como parado; nulo usa o padrão do sistema.</summary>
    public int? StaleDays { get; private set; }
    /// <summary>
    /// Dias úteis sem atualização de acompanhamento a partir dos quais uma atividade em execução entra no alerta (e no lembrete por e-mail).
    /// Nulo desliga o acompanhamento de atividades.
    /// </summary>
    public int? TaskUpdateDays { get; private set; }
    /// <summary>Último dia em que o lembrete de atividades sem atualização foi enviado (evita repetir no mesmo dia).</summary>
    public DateOnly? LastTaskUpdateReminderOn { get; private set; }
    public DateTime UpdatedAt { get; private set; } = DateTime.UtcNow;

    private ProjectNotificationSettings() { }

    public static int AllMask => Enum.GetValues<NotificationCategory>().Aggregate(0, (m, c) => m | NotificationGroup.Bit(c));

    public IReadOnlyList<NotificationCategory> EnabledCategories
        => Enum.GetValues<NotificationCategory>().Where(Enables).ToList();

    public bool Enables(NotificationCategory c) => (EnabledMask & NotificationGroup.Bit(c)) != 0;

    /// <summary>O projeto emite aviso por e-mail do tipo informado.</summary>
    public bool Emits(NotificationCategory c) => EmailEnabled && Enables(c);

    public static ProjectNotificationSettings Create(Guid projectId, bool emailEnabled, IEnumerable<NotificationCategory> categories, int? dueSoonDays, int? staleDays, DateTime now, int? taskUpdateDays = null)
    {
        var s = new ProjectNotificationSettings { ProjectId = projectId };
        s.Update(emailEnabled, categories, dueSoonDays, staleDays, now, taskUpdateDays);
        return s;
    }

    public void Update(bool emailEnabled, IEnumerable<NotificationCategory> categories, int? dueSoonDays, int? staleDays, DateTime now, int? taskUpdateDays = null)
    {
        var cats = categories.Distinct().ToList();
        if (cats.Any(c => !Enum.IsDefined(c))) throw new DomainException("Tipo de notificação inválido.");
        if (dueSoonDays is < 0 or > AlertRules.MaxDueSoonDays) throw new DomainException($"Os dias de antecedência devem estar entre 0 e {AlertRules.MaxDueSoonDays}.");
        if (staleDays is < 1 or > AlertRules.MaxStaleDays) throw new DomainException($"Os dias sem atualização devem estar entre 1 e {AlertRules.MaxStaleDays}.");

        if (taskUpdateDays is < TaskTrackingRules.MinDays or > TaskTrackingRules.MaxDays)
            throw new DomainException($"Os dias úteis sem atualização das atividades devem estar entre {TaskTrackingRules.MinDays} e {TaskTrackingRules.MaxDays}.");

        EmailEnabled = emailEnabled;
        EnabledMask = cats.Aggregate(0, (m, c) => m | NotificationGroup.Bit(c));
        DueSoonDays = dueSoonDays;
        StaleDays = staleDays;
        // Mudar a regra recomeça o controle do lembrete diário: se hoje já passou do limite novo, ele pode sair hoje.
        if (taskUpdateDays != TaskUpdateDays) LastTaskUpdateReminderOn = null;
        TaskUpdateDays = taskUpdateDays;
        UpdatedAt = now;
    }

    public void MarkReminderSent(DateOnly day) => LastTaskUpdateReminderOn = day;
}

namespace Kronyx.Domain.Alerts;

public enum AlertKind
{
    /// <summary>Tarefa não concluída cujo término já passou.</summary>
    TaskOverdue,
    /// <summary>Tarefa não concluída que termina hoje ou dentro da janela de aviso.</summary>
    TaskDueSoon,
    /// <summary>Projeto em andamento sem nenhuma atividade registrada há N dias.</summary>
    ProjectStale,
    /// <summary>Atividade em execução sem nenhuma atualização de acompanhamento há N dias úteis.</summary>
    TaskNoUpdate,
}

/// <param name="Days">Atrasado: dias de atraso. A vencer: dias restantes (0 = hoje). Sem atualização: dias parado. Atividade sem acompanhamento: dias úteis sem atualização.</param>
public record DeadlineAlert(AlertKind Kind, Guid ProjectId, string ProjectName, Guid? TaskId, string? TaskName, DateOnly? Finish, int Days);

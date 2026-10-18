namespace Kronyx.Domain.Notifications;

/// <summary>Tipos de alteração do projeto sobre os quais um grupo pode ser notificado.</summary>
public enum NotificationCategory
{
    /// <summary>Cadastro do projeto (nome, tipo, versão, situação, grupo).</summary>
    Project,
    /// <summary>Estrutura e prazos do cronograma: tarefas criadas, excluídas, movidas; datas, durações e predecessoras.</summary>
    Schedule,
    /// <summary>Edição de uma tarefa: nome, estado, % concluído, responsáveis e anotações.</summary>
    Tasks,
    /// <summary>Impactos (motivos de atraso) registrados, alterados, resolvidos ou removidos.</summary>
    Impacts,
    /// <summary>Diário das tarefas (comentários e registros).</summary>
    Comments,
    /// <summary>Recursos do projeto: cadastro, valor por hora e exclusão.</summary>
    Resources,
    /// <summary>Financeiro: custos (Capex/Opex), valor planejado, valor de retorno e valor por hora.</summary>
    Financial,
}

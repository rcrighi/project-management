using Kronyx.Domain.Common;

namespace Kronyx.Domain.Resources;

/// <summary>Pessoa ou recurso de um projeto, alocável às tarefas dele; o valor por hora alimenta o custo estimado do projeto.</summary>
public class Resource : Entity
{
    public const int MaxNameLength = 100;
    public const int MaxRoleLength = 100;
    public const decimal MaxHourlyRate = 1_000_000m;

    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Role { get; private set; } = string.Empty;
    /// <summary>Custo por hora de trabalho.</summary>
    public decimal HourlyRate { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private Resource() { }

    public static Resource Create(Guid projectId, string name, string? role, decimal hourlyRate)
    {
        var resource = new Resource { ProjectId = projectId };
        resource.Update(name, role, hourlyRate);
        return resource;
    }

    public void Update(string name, string? role, decimal hourlyRate)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("O nome do recurso é obrigatório.");
        if (name.Trim().Length > MaxNameLength)
            throw new DomainException($"O nome deve ter no máximo {MaxNameLength} caracteres.");
        if (name.Contains(',') || name.Contains(';'))
            throw new DomainException("O nome não pode conter vírgula ou ponto e vírgula (separadores de recursos na tarefa).");
        var function = (role ?? string.Empty).Trim();
        if (function.Length > MaxRoleLength)
            throw new DomainException($"A função deve ter no máximo {MaxRoleLength} caracteres.");
        if (hourlyRate < 0 || hourlyRate > MaxHourlyRate)
            throw new DomainException("O valor por hora deve estar entre 0 e 1.000.000.");

        Name = name.Trim();
        Role = function;
        HourlyRate = Math.Round(hourlyRate, 2);
    }
}

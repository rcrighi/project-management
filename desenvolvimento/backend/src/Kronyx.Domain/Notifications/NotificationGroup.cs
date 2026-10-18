using Kronyx.Domain.Common;
using Kronyx.Domain.Settings;

namespace Kronyx.Domain.Notifications;

/// <summary>Pessoa que recebe as notificações de um grupo.</summary>
public class NotificationRecipient(string name, string email)
{
    public string Name { get; private set; } = name;
    public string Email { get; private set; } = email;
}

/// <summary>Grupo de signatários de um projeto: recebe por e-mail os tipos de alteração que assinou.</summary>
public class NotificationGroup : Entity
{
    public const int MaxNameLength = 80, MaxDescriptionLength = 200, MaxMembers = 50, MaxRecipientName = 100, MaxEmailLength = 200;

    private readonly List<NotificationRecipient> _members = [];

    public Guid ProjectId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;
    public bool Active { get; private set; } = true;
    /// <summary>Um bit por <see cref="NotificationCategory"/> assinado.</summary>
    public int CategoryMask { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public IReadOnlyList<NotificationRecipient> Members => _members;

    public IReadOnlyList<NotificationCategory> Categories
        => Enum.GetValues<NotificationCategory>().Where(c => (CategoryMask & Bit(c)) != 0).ToList();

    private NotificationGroup() { }

    public static int Bit(NotificationCategory c) => 1 << (int)c;

    public bool Subscribes(NotificationCategory c) => (CategoryMask & Bit(c)) != 0;

    /// <summary>O grupo recebe a notificação quando está ativo e assinou o tipo.</summary>
    public bool Receives(NotificationCategory c) => Active && Subscribes(c);

    public static NotificationGroup Create(Guid projectId, string name, string? description, bool active, IEnumerable<NotificationCategory> categories, IEnumerable<(string? Name, string? Email)> members)
    {
        var group = new NotificationGroup { ProjectId = projectId };
        group.Update(name, description, active, categories, members);
        return group;
    }

    public void Update(string name, string? description, bool active, IEnumerable<NotificationCategory> categories, IEnumerable<(string? Name, string? Email)> members)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new DomainException("O nome do grupo é obrigatório.");
        if (name.Trim().Length > MaxNameLength) throw new DomainException($"O nome do grupo deve ter no máximo {MaxNameLength} caracteres.");
        var desc = (description ?? string.Empty).Trim();
        if (desc.Length > MaxDescriptionLength) throw new DomainException($"A descrição deve ter no máximo {MaxDescriptionLength} caracteres.");

        var cats = categories.Distinct().ToList();
        if (cats.Any(c => !Enum.IsDefined(c))) throw new DomainException("Tipo de notificação inválido.");
        if (cats.Count == 0) throw new DomainException("Escolha ao menos um tipo de notificação para o grupo.");

        var list = new List<NotificationRecipient>();
        foreach (var (rawName, rawEmail) in members)
        {
            var email = (rawEmail ?? string.Empty).Trim().ToLowerInvariant();
            var person = (rawName ?? string.Empty).Trim();
            if (email.Length == 0 || email.Length > MaxEmailLength || !SystemSettings.IsEmail(email)) throw new DomainException($"E-mail inválido: \"{(rawEmail ?? string.Empty).Trim()}\".");
            if (person.Length > MaxRecipientName) throw new DomainException($"O nome do signatário deve ter no máximo {MaxRecipientName} caracteres.");
            if (list.Any(m => m.Email == email)) continue; // ignora repetidos
            list.Add(new NotificationRecipient(person, email));
        }
        if (list.Count > MaxMembers) throw new DomainException($"Um grupo pode ter no máximo {MaxMembers} signatários.");

        Name = name.Trim();
        Description = desc;
        Active = active;
        CategoryMask = cats.Aggregate(0, (m, c) => m | Bit(c));
        _members.Clear();
        _members.AddRange(list);
    }
}

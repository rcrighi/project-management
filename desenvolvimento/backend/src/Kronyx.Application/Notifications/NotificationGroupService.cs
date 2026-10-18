using Kronyx.Application.Common;
using Kronyx.Domain.Notifications;
using Kronyx.Domain.Projects;
using Kronyx.Domain.Settings;

namespace Kronyx.Application.Notifications;

public interface INotificationGroupService
{
    Task<NotificationGroupsResponse> ListAsync(Guid projectId, CancellationToken ct = default);
    Task<NotificationGroupResponse> CreateAsync(Guid projectId, NotificationGroupRequest request, CancellationToken ct = default);
    Task<NotificationGroupResponse> UpdateAsync(Guid projectId, Guid id, NotificationGroupRequest request, CancellationToken ct = default);
    Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task<GroupTestResponse> SendTestAsync(Guid projectId, Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationLogResponse>> ListLogAsync(Guid projectId, CancellationToken ct = default);
}

public class NotificationGroupService(INotificationRepository repository, IProjectRepository projects, ISettingsRepository settings, NotificationDelivery delivery, ICurrentUser user) : INotificationGroupService
{
    public async Task<NotificationGroupsResponse> ListAsync(Guid projectId, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        var s = await settings.GetAsync(ct);
        var groups = await repository.ListGroupsAsync(projectId, ct);
        return new(groups.Select(NotificationGroupResponse.From).ToList(), s.SmtpEnabled && s.SmtpHost.Length > 0 && s.SmtpFromEmail.Length > 0);
    }

    public async Task<NotificationGroupResponse> CreateAsync(Guid projectId, NotificationGroupRequest r, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        await EnsureNameFreeAsync(projectId, r.Name, null, ct);
        var group = NotificationGroup.Create(projectId, r.Name, r.Description, r.Active, r.Categories, Members(r));
        await repository.AddGroupAsync(group, ct);
        await repository.SaveChangesAsync(ct);
        return NotificationGroupResponse.From(group);
    }

    public async Task<NotificationGroupResponse> UpdateAsync(Guid projectId, Guid id, NotificationGroupRequest r, CancellationToken ct = default)
    {
        var group = await FindAsync(projectId, id, ct);
        await EnsureNameFreeAsync(projectId, r.Name, id, ct);
        group.Update(r.Name, r.Description, r.Active, r.Categories, Members(r));
        await repository.SaveChangesAsync(ct);
        return NotificationGroupResponse.From(group);
    }

    public async Task DeleteAsync(Guid projectId, Guid id, CancellationToken ct = default)
    {
        repository.RemoveGroup(await FindAsync(projectId, id, ct));
        await repository.SaveChangesAsync(ct);
    }

    public async Task<GroupTestResponse> SendTestAsync(Guid projectId, Guid id, CancellationToken ct = default)
    {
        var group = await FindAsync(projectId, id, ct);
        var category = group.Categories[0];
        var test = new ProjectNotification(projectId, category, "Teste de notificação do grupo",
            [$"Este é um e-mail de teste para o grupo \"{group.Name}\".", $"Tipos assinados: {string.Join(", ", group.Categories.Select(CategoryLabels.Of))}."], user.Login);
        var r = await delivery.DeliverAsync(test, id, isTest: true, ct: ct);
        if (r.Skipped) return new(false, 0, 0, 0, r.SkipReason!);
        return r.Failed == 0
            ? new(true, r.Recipients, r.Delivered, 0, $"E-mail de teste enviado para {r.Delivered} signatário(s).")
            : new(r.Delivered > 0, r.Recipients, r.Delivered, r.Failed, $"{r.Delivered} enviado(s) e {r.Failed} com falha: {r.Error}");
    }

    public async Task<IReadOnlyList<NotificationLogResponse>> ListLogAsync(Guid projectId, CancellationToken ct = default)
    {
        await EnsureProjectAsync(projectId, ct);
        return (await repository.ListLogAsync(projectId, 30, ct)).Select(NotificationLogResponse.From).ToList();
    }

    private static IEnumerable<(string?, string?)> Members(NotificationGroupRequest r) => (r.Members ?? []).Select(m => (m.Name, m.Email));

    private async Task EnsureProjectAsync(Guid projectId, CancellationToken ct)
    {
        if (await projects.GetByIdAsync(projectId, ct) is null) throw new NotFoundException("Projeto não encontrado.");
    }

    private async Task EnsureNameFreeAsync(Guid projectId, string name, Guid? ownId, CancellationToken ct)
    {
        if ((await repository.ListGroupsAsync(projectId, ct)).Any(g => g.Id != ownId && string.Equals(g.Name, name?.Trim(), StringComparison.OrdinalIgnoreCase)))
            throw new ConflictException("Já existe um grupo com este nome neste projeto.");
    }

    private async Task<NotificationGroup> FindAsync(Guid projectId, Guid id, CancellationToken ct)
        => await repository.GetGroupAsync(projectId, id, ct) ?? throw new NotFoundException("Grupo não encontrado.");
}

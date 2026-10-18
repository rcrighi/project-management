using Kronyx.Application.Audit;
using Kronyx.Application.Notifications;
using Kronyx.Domain.Audit;
using Kronyx.Domain.Notifications;

namespace Kronyx.Tests.Application;

public class NotificationEventsTests
{
    private static readonly Guid P = Guid.NewGuid();
    private static TaskAuditEntry Entry(AuditAction a, string name, string changesJson = "[]")
        => TaskAuditEntry.Create(P, Guid.NewGuid(), name, a, "ana", DateTime.UtcNow, changesJson);

    [Fact]
    public void FieldEdit_SplitsScheduleFieldsFromTaskFields()
    {
        var e = Entry(AuditAction.Updated, "Modelar",
            """[{"field":"finish","from":"2026-10-20","to":"2026-10-22"},{"field":"percentComplete","from":"0","to":"50"}]""");

        var n = NotificationEvents.FromAudit(P, [e], "ana");

        Assert.Equal([NotificationCategory.Schedule, NotificationCategory.Tasks], n.Select(x => x.Category));
        Assert.Contains("término 20/10/2026 → 22/10/2026", n[0].Lines[0]);
        Assert.Contains("% concluído 0 → 50", n[1].Lines[0]);
        Assert.Equal("ana", n[0].Actor);
    }

    [Theory]
    [InlineData(AuditAction.Created, "Nova tarefa no cronograma")]
    [InlineData(AuditAction.Deleted, "Tarefa excluída do cronograma")]
    [InlineData(AuditAction.Moved, "Tarefa movida no cronograma")]
    [InlineData(AuditAction.Indented, "Hierarquia do cronograma alterada")]
    public void StructuralActions_AreScheduleNotifications(AuditAction action, string title)
    {
        var n = Assert.Single(NotificationEvents.FromAudit(P, [Entry(action, "X")], "ana"));
        Assert.Equal(NotificationCategory.Schedule, n.Category);
        Assert.Equal(title, n.Title);
    }

    [Fact]
    public void StatusChange_IsATaskNotification_AndRecalculationsAreLabeled()
    {
        var target = Entry(AuditAction.StatusChanged, "Testar", """[{"field":"status","from":"New","to":"Active"}]""");
        var cascade = Entry(AuditAction.Recalculated, "Implantar", """[{"field":"start","from":"2026-10-21","to":"2026-10-23"}]""");

        var n = NotificationEvents.FromAudit(P, [target, cascade], "ana");

        Assert.Equal("Estado da tarefa alterado: Testar", n.Single(x => x.Category == NotificationCategory.Tasks).Title);
        Assert.Contains("recálculo automático", n.Single(x => x.Category == NotificationCategory.Schedule).Lines[0]);
    }

    [Fact]
    public void NoEntries_NoNotifications() => Assert.Empty(NotificationEvents.FromAudit(P, [], "ana"));

    [Fact]
    public void Batcher_MergesSameProjectAndCategory_AndKeepsOthersApart()
    {
        var other = Guid.NewGuid();
        var list = new List<ProjectNotification>
        {
            new(P, NotificationCategory.Schedule, "a", ["l1"], "ana"),
            new(P, NotificationCategory.Schedule, "b", ["l2", "l1"], "bia"),
            new(P, NotificationCategory.Tasks, "c", ["l3"], "ana"),
            new(other, NotificationCategory.Schedule, "d", ["l4"], "ana"),
        };

        var merged = NotificationBatcher.Merge(list);

        Assert.Equal(3, merged.Count);
        var s = merged.Single(m => m.ProjectId == P && m.Category == NotificationCategory.Schedule);
        Assert.Equal(["l1", "l2"], s.Lines);
        Assert.Equal("2 alterações em cronograma", s.Title);
        Assert.Equal("ana, bia", s.Actor);
    }

    [Fact]
    public void Batcher_CapsTheNumberOfLines()
    {
        var items = Enumerable.Range(0, 60).Select(i => new ProjectNotification(P, NotificationCategory.Schedule, "t", [$"linha {i}"], "ana")).ToList();

        var merged = Assert.Single(NotificationBatcher.Merge(items));

        Assert.Equal(NotificationBatcher.MaxLines + 1, merged.Lines.Count);
        Assert.Contains("e mais 20", merged.Lines[^1]);
    }
}

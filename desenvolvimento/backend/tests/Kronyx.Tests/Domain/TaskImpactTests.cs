using Kronyx.Domain.Common;
using Kronyx.Domain.Impacts;

namespace Kronyx.Tests.Domain;

public class TaskImpactTests
{
    private static TaskImpact New(string description = "Cliente não aprovou o protótipo", int delay = 3)
        => TaskImpact.Create(Guid.NewGuid(), Guid.NewGuid(), ImpactCategory.ClientApproval, ImpactSeverity.High, description, delay, " ana ");

    [Fact]
    public void Create_TrimsTextAndStartsOpen()
    {
        var i = New("  Aguardando retorno  ");

        Assert.Equal("Aguardando retorno", i.Description);
        Assert.Equal("ana", i.CreatedBy);
        Assert.False(i.Resolved);
        Assert.Null(i.ResolvedAt);
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("   ", 1)]
    [InlineData("ok", -1)]
    [InlineData("ok", 3651)]
    public void Create_RejectsInvalidValues(string description, int delay)
        => Assert.Throws<DomainException>(() => New(description, delay));

    [Fact]
    public void Create_RejectsTooLongDescriptionAndUnknownEnums()
    {
        Assert.Throws<DomainException>(() => New(new string('x', TaskImpact.MaxDescriptionLength + 1)));
        Assert.Throws<DomainException>(() => TaskImpact.Create(Guid.NewGuid(), Guid.NewGuid(), (ImpactCategory)99, ImpactSeverity.Low, "x", 0, "a"));
        Assert.Throws<DomainException>(() => TaskImpact.Create(Guid.NewGuid(), Guid.NewGuid(), ImpactCategory.Other, (ImpactSeverity)99, "x", 0, "a"));
    }

    [Fact]
    public void Resolve_StampsDate_AndReopenClearsIt()
    {
        var i = New();
        var now = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

        i.SetResolved(true, now);
        Assert.True(i.Resolved);
        Assert.Equal(now, i.ResolvedAt);

        i.SetResolved(true, now.AddDays(1));          // já resolvido: mantém a data original
        Assert.Equal(now, i.ResolvedAt);

        i.SetResolved(false, now.AddDays(2));
        Assert.False(i.Resolved);
        Assert.Null(i.ResolvedAt);
    }
}

using Kronyx.Domain.Common;
using Kronyx.Domain.Progress;

namespace Kronyx.Tests.Domain;

public class ProgressSnapshotTests
{
    [Fact]
    public void Update_ReportsWhetherAnythingChanged()
    {
        var s = ProgressSnapshot.Create(Guid.NewGuid(), new DateOnly(2026, 10, 19), 40, 10, 3);

        Assert.False(s.Update(40, 10, 3));
        Assert.True(s.Update(50, 10, 4));
        Assert.Equal((50, 10, 4), (s.PercentComplete, s.TotalTasks, s.DoneTasks));
    }

    [Theory]
    [InlineData(-1, 5, 0)]
    [InlineData(101, 5, 0)]
    [InlineData(10, 5, 6)]
    [InlineData(10, -1, 0)]
    public void Create_RejectsInvalidValues(int percent, int total, int done)
        => Assert.Throws<DomainException>(() => ProgressSnapshot.Create(Guid.NewGuid(), new DateOnly(2026, 10, 19), percent, total, done));
}

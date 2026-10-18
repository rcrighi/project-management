using Kronyx.Domain.Common;
using Kronyx.Domain.Projects;

namespace Kronyx.Tests.Domain;

public class ProjectTests
{
    [Fact]
    public void Create_TrimsAndStoresFields()
    {
        var group = Guid.NewGuid();
        var p = Project.Create("  ERP  ", ProjectType.Web, " 1.0 ", ProjectStatus.InProgress, group);

        Assert.Equal("ERP", p.Name);
        Assert.Equal("1.0", p.Version);
        Assert.Equal(group, p.GroupId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_RequiresName(string name)
        => Assert.Throws<DomainException>(() => Project.Create(name, ProjectType.Api, null, ProjectStatus.Planned, null));

    [Fact]
    public void Create_RejectsInvalidEnumAndLongValues()
    {
        Assert.Throws<DomainException>(() => Project.Create("A", (ProjectType)99, null, ProjectStatus.Planned, null));
        Assert.Throws<DomainException>(() => Project.Create("A", ProjectType.Api, null, (ProjectStatus)99, null));
        Assert.Throws<DomainException>(() => Project.Create(new string('x', 201), ProjectType.Api, null, ProjectStatus.Planned, null));
        Assert.Throws<DomainException>(() => Project.Create("A", ProjectType.Api, new string('1', 51), ProjectStatus.Planned, null));
    }

    [Fact]
    public void Group_RequiresName()
    {
        Assert.Throws<DomainException>(() => ProjectGroup.Create(" ", null));
        Assert.Equal("Core", ProjectGroup.Create(" Core ", null).Name);
    }

    [Theory]
    [InlineData("https://github.com/acme/portal.git", RepositoryProvider.GitHub)]
    [InlineData("git@gitlab.com:acme/portal.git", RepositoryProvider.GitLab)]
    [InlineData("https://bitbucket.org/acme/portal", RepositoryProvider.Bitbucket)]
    [InlineData("https://dev.azure.com/acme/proj/_git/portal", RepositoryProvider.AzureDevOps)]
    [InlineData("ssh://git@git.interno.local/portal", RepositoryProvider.Other)]
    public void Repository_DetectsProviderFromUrl(string url, RepositoryProvider provider)
        => Assert.Equal(provider, CodeRepository.Create(null, url, null).Provider);

    [Fact]
    public void Repository_DefaultsNameFromUrl_AndTrims()
    {
        var r = CodeRepository.Create("  ", " https://github.com/acme/portal.git ", " main ");
        Assert.Equal("portal", r.Name);
        Assert.Equal("https://github.com/acme/portal.git", r.Url);
        Assert.Equal("main", r.Branch);
    }

    [Theory]
    [InlineData("")]
    [InlineData("portal")]
    [InlineData("ftp://host/x")]
    [InlineData("https://host/with space")]
    public void Repository_RejectsInvalidUrl(string url)
        => Assert.Throws<DomainException>(() => CodeRepository.Create("x", url, null));

    [Fact]
    public void Repositories_RejectDuplicates_ButHaveNoLimitOfQuantity()
    {
        Assert.Throws<DomainException>(() => CodeRepository.CreateMany([(null, "https://github.com/a/b.git", null), (null, "https://github.com/A/B/", null)]));
        var many = Enumerable.Range(0, 150).Select(i => ((string?)null, (string?)$"https://github.com/a/r{i}", (string?)null));
        Assert.Equal(150, CodeRepository.CreateMany(many).Count);
    }

    [Fact]
    public void Update_NullKeepsRepositories_ListReplacesThem()
    {
        var repo = CodeRepository.Create(null, "https://github.com/a/b", null);
        var p = Project.Create("A", ProjectType.Api, null, ProjectStatus.Planned, null, repositories: [repo]);
        p.Update("A2", ProjectType.Api, null, ProjectStatus.Planned, null);
        Assert.Single(p.Repositories);
        p.Update("A2", ProjectType.Api, null, ProjectStatus.Planned, null, repositories: []);
        Assert.Empty(p.Repositories);
    }
}

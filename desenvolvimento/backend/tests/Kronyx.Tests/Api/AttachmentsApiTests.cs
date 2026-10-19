using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kronyx.Application.Attachments;
using Kronyx.Application.Projects;
using Kronyx.Application.Schedules;
using Kronyx.Domain.Attachments;
using Kronyx.Domain.Projects;
using Microsoft.Extensions.DependencyInjection;

namespace Kronyx.Tests.Api;

public class AttachmentsApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions J = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly HttpClient _client = factory.CreateAuthenticatedClient();

    private async Task<(Guid Project, Guid Task)> NewTaskAsync(string name)
    {
        var p = await _client.PostAsJsonAsync("/api/projects", new ProjectRequest(name, ProjectType.Web, "1.0", ProjectStatus.Planned, null), J);
        var project = (await p.Content.ReadFromJsonAsync<ProjectResponse>(J))!.Id;
        var s = await _client.PostAsJsonAsync($"/api/projects/{project}/schedule/tasks", new AddTaskRequest("Tarefa", null, 3), J);
        return (project, (await s.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks[0].Id);
    }

    private static MultipartFormDataContent Form(string fileName, byte[] bytes, AttachmentKind kind, string? description, string contentType = "text/plain")
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new(contentType);
        var form = new MultipartFormDataContent { { file, "file", fileName }, { new StringContent(kind.ToString()), "kind" } };
        if (description is not null) form.Add(new StringContent(description), "description");
        return form;
    }

    private static MultipartFormDataContent Form(string fileName, string text, AttachmentKind kind, string? description) => Form(fileName, Encoding.UTF8.GetBytes(text), kind, description);

    private static async Task<List<AttachmentResponse>> ReadAsync(HttpResponseMessage r)
    {
        Assert.True(r.IsSuccessStatusCode, await r.Content.ReadAsStringAsync());
        return (await r.Content.ReadFromJsonAsync<List<AttachmentResponse>>(J))!;
    }

    [Fact]
    public async Task Endpoints_RequireToken()
    {
        var id = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/projects/{id}/schedule/tasks/{id}/attachments")).StatusCode);
    }

    [Fact]
    public async Task Add_Download_Update_Delete_Roundtrip()
    {
        var (p, t) = await NewTaskAsync("Anexos");
        var url = $"/api/projects/{p}/schedule/tasks/{t}/attachments";

        var list = await ReadAsync(await _client.PostAsync(url, Form("C:\\docs\\contrato.txt", "conteúdo", AttachmentKind.Contract, "  Versão assinada  ")));
        var a = Assert.Single(list);
        Assert.Equal("contrato.txt", a.FileName);
        Assert.Equal(AttachmentKind.Contract, a.Kind);
        Assert.Equal("Versão assinada", a.Description);
        Assert.Equal(Encoding.UTF8.GetByteCount("conteúdo"), a.SizeBytes);
        Assert.False(string.IsNullOrWhiteSpace(a.CreatedBy));
        Assert.True(a.CreatedAt > DateTime.UtcNow.AddMinutes(-5));

        var download = await _client.GetAsync($"/api/projects/{p}/attachments/{a.Id}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("conteúdo", await download.Content.ReadAsStringAsync());
        Assert.Equal("text/plain", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("contrato.txt", download.Content.Headers.ContentDisposition?.FileNameStar ?? download.Content.Headers.ContentDisposition?.FileName);

        var edited = await ReadAsync(await _client.PutAsJsonAsync($"/api/projects/{p}/attachments/{a.Id}", new AttachmentUpdateRequest(AttachmentKind.Evidence, "Evidência"), J));
        Assert.Equal(AttachmentKind.Evidence, edited[0].Kind);
        Assert.Equal("Evidência", edited[0].Description);
        Assert.Equal(a.CreatedBy, edited[0].CreatedBy);

        Assert.Empty(await ReadAsync(await _client.DeleteAsync($"/api/projects/{p}/attachments/{a.Id}")));
    }

    [Fact]
    public async Task Add_RejectsEmptyAndInvalidFiles()
    {
        var (p, t) = await NewTaskAsync("Anexos inválidos");
        var url = $"/api/projects/{p}/schedule/tasks/{t}/attachments";

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync(url, Form("a.txt", [], AttachmentKind.Other, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync(url, Form("a.txt", "x", AttachmentKind.Other, new string('x', 501)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync(url, new MultipartFormDataContent { { new StringContent("Other"), "kind" } })).StatusCode);
        Assert.Empty(await ReadAsync(await _client.GetAsync(url)));
    }

    [Fact]
    public async Task Add_AcceptsLargeFile_AndDownloadsItBack()
    {
        var (p, t) = await NewTaskAsync("Anexo grande");
        var bytes = new byte[40 * 1024 * 1024];
        new Random(7).NextBytes(bytes);

        var list = await ReadAsync(await _client.PostAsync($"/api/projects/{p}/schedule/tasks/{t}/attachments", Form("grande.bin", bytes, AttachmentKind.Evidence, null, "application/octet-stream")));
        Assert.Equal(bytes.Length, list[0].SizeBytes);

        var back = await (await _client.GetAsync($"/api/projects/{p}/attachments/{list[0].Id}/content")).Content.ReadAsByteArrayAsync();
        Assert.True(bytes.AsSpan().SequenceEqual(back));
    }

    [Fact]
    public void Limit_Is150Megabytes()
    {
        Assert.Equal(150L * 1024 * 1024, TaskAttachment.MaxFileBytes);
        TaskAttachment.Create(Guid.NewGuid(), Guid.NewGuid(), AttachmentKind.Other, "a.bin", null, null, TaskAttachment.MaxFileBytes, "u", DateTime.UtcNow);
        var ex = Assert.Throws<Kronyx.Domain.Common.DomainException>(() => TaskAttachment.Create(Guid.NewGuid(), Guid.NewGuid(), AttachmentKind.Other, "a.bin", null, null, TaskAttachment.MaxFileBytes + 1, "u", DateTime.UtcNow));
        Assert.Contains("150 MB", ex.Message);
    }

    [Fact]
    public async Task UnknownTaskOrAttachment_ReturnsNotFound()
    {
        var (p, _) = await NewTaskAsync("Anexos 404");
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{p}/schedule/tasks/{Guid.NewGuid()}/attachments")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/projects/{p}/attachments/{Guid.NewGuid()}/content")).StatusCode);
    }

    private IAttachmentStorage Storage => factory.Services.GetRequiredService<IAttachmentStorage>();
    private bool OnDisk(Guid id) => Storage.List().Any(f => f.Id == id);

    private async Task<Guid> AttachAsync(Guid project, Guid task)
    {
        var list = await ReadAsync(await _client.PostAsync($"/api/projects/{project}/schedule/tasks/{task}/attachments", Form("arquivo.txt", "dados", AttachmentKind.Document, null)));
        return list[0].Id;
    }

    [Fact]
    public async Task DeletingProject_RemovesItsFilesFromDisk()
    {
        var (p, t) = await NewTaskAsync("Excluir projeto com anexos");
        var (otherProject, otherTask) = await NewTaskAsync("Outro projeto");
        var mine = await AttachAsync(p, t);
        var other = await AttachAsync(otherProject, otherTask);
        Assert.True(OnDisk(mine));

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/projects/{p}")).StatusCode);

        Assert.False(OnDisk(mine));
        Assert.True(OnDisk(other)); // arquivos de outros projetos ficam
    }

    [Fact]
    public async Task DeletingTask_RemovesItsFilesFromDisk()
    {
        var (p, t) = await NewTaskAsync("Excluir tarefa com anexos");
        var second = await _client.PostAsJsonAsync($"/api/projects/{p}/schedule/tasks", new AddTaskRequest("Outra", null, 3), J);
        var otherTask = (await second.Content.ReadFromJsonAsync<ScheduleResponse>(J))!.Tasks.First(x => x.Id != t).Id;
        var mine = await AttachAsync(p, t);
        var kept = await AttachAsync(p, otherTask);

        Assert.True((await _client.DeleteAsync($"/api/projects/{p}/schedule/tasks/{t}")).IsSuccessStatusCode);

        Assert.False(OnDisk(mine));
        Assert.True(OnDisk(kept));
    }

    private sealed class LaterClock(TimeSpan ahead) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow + ahead;
    }

    [Fact]
    public async Task PurgeOrphans_RemovesOnlyOldFilesWithoutAttachment()
    {
        var (p, t) = await NewTaskAsync("Varredura");
        var linked = await AttachAsync(p, t);
        var orphan = Guid.NewGuid();
        await Storage.SaveAsync(orphan, new MemoryStream([1, 2, 3]), 10);

        using var scope = factory.Services.CreateScope();
        var repository = scope.ServiceProvider.GetRequiredService<Kronyx.Domain.Attachments.IAttachmentRepository>();

        // Arquivo recém-gravado pode estar no meio de um envio: não é apagado.
        Assert.Equal(0, await new AttachmentCleaner(repository, Storage, TimeProvider.System).PurgeOrphansAsync());
        Assert.True(OnDisk(orphan));

        // Passada a carência, só o que não tem anexo no banco é apagado.
        Assert.True(await new AttachmentCleaner(repository, Storage, new LaterClock(TimeSpan.FromHours(2))).PurgeOrphansAsync() >= 1);
        Assert.False(OnDisk(orphan));
        Assert.True(OnDisk(linked));
    }
}

using Kronyx.Application.Comments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Kronyx.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/projects/{projectId:guid}")]
public class CommentsController(ICommentService service) : ControllerBase
{
    [HttpGet("schedule/tasks/{taskId:guid}/comments")]
    public async Task<ActionResult<IReadOnlyList<CommentResponse>>> List(Guid projectId, Guid taskId, CancellationToken ct)
        => Ok(await service.ListAsync(projectId, taskId, ct));

    [HttpPost("schedule/tasks/{taskId:guid}/comments")]
    public async Task<ActionResult<IReadOnlyList<CommentResponse>>> Add(Guid projectId, Guid taskId, CommentRequest request, CancellationToken ct)
        => Ok(await service.AddAsync(projectId, taskId, request, User.FindFirst("login")?.Value ?? "sistema", ct));

    [HttpPut("comments/{commentId:guid}")]
    public async Task<ActionResult<IReadOnlyList<CommentResponse>>> Update(Guid projectId, Guid commentId, CommentRequest request, CancellationToken ct)
        => Ok(await service.UpdateAsync(projectId, commentId, request, ct));

    [HttpDelete("comments/{commentId:guid}")]
    public async Task<ActionResult<IReadOnlyList<CommentResponse>>> Delete(Guid projectId, Guid commentId, CancellationToken ct)
        => Ok(await service.DeleteAsync(projectId, commentId, ct));
}

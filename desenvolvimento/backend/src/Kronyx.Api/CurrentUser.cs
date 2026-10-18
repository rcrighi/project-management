using Kronyx.Application.Common;

namespace Kronyx.Api;

public class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    public string Login => accessor.HttpContext?.User.FindFirst("login")?.Value ?? "sistema";
}

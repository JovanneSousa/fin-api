using System.Security.Claims;

namespace Fin.API.Extensions;

public interface IUser
{
    string Name { get; }
    string GetUserId();
    string GetUserEmail();
    string GetUserName();
    bool IsAuthenticated();
    IEnumerable<Claim> GetClaimsIdentity();
}

public sealed class AspNetUser : IUser
{
    private readonly IHttpContextAccessor _accessor;

    public AspNetUser(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    public string Name => GetUserName();

    public string GetUserId()
    {
        if (!IsAuthenticated())
            return string.Empty;

        var principal = _accessor.HttpContext?.User;
        return principal?.FindFirstValue("sub")
               ?? principal?.FindFirstValue(ClaimTypes.NameIdentifier)
               ?? string.Empty;
    }

    public string GetUserEmail()
    {
        if (!IsAuthenticated())
            return string.Empty;

        var principal = _accessor.HttpContext?.User;
        return principal?.FindFirstValue("email")
               ?? principal?.FindFirstValue(ClaimTypes.Email)
               ?? string.Empty;
    }

    public string GetUserName()
    {
        if (!IsAuthenticated())
            return string.Empty;

        var principal = _accessor.HttpContext?.User;
        return principal?.FindFirstValue("name")
               ?? principal?.FindFirstValue("preferred_username")
               ?? principal?.Identity?.Name
               ?? string.Empty;
    }

    public bool IsAuthenticated() =>
        _accessor.HttpContext?.User?.Identity?.IsAuthenticated == true;

    public IEnumerable<Claim> GetClaimsIdentity() =>
        _accessor.HttpContext?.User?.Claims ?? Enumerable.Empty<Claim>();
}

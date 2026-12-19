using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Fin.API.Extensions;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class ClaimsAuthorizeAttribute : TypeFilterAttribute
{
    public ClaimsAuthorizeAttribute(string claimValue, string claimType = "permission")
        : base(typeof(RequisitoClaimFilter))
    {
        Arguments = [new Claim(claimType, claimValue)];
    }
}

public sealed class RequisitoClaimFilter : IAuthorizationFilter
{
    private readonly Claim _claim;

    public RequisitoClaimFilter(Claim claim)
    {
        _claim = claim;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user?.Identity?.IsAuthenticated != true)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        var hasClaim = user.Claims.Any(c =>
            string.Equals(c.Type, _claim.Type, StringComparison.OrdinalIgnoreCase) &&
            c.Value
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Contains(_claim.Value, StringComparer.OrdinalIgnoreCase));

        if (!hasClaim)
        {
            context.Result = new ForbidResult();
        }
    }
}

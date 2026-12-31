using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Fin.API.Extensions;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class DeprecatedEndpointAttribute : ActionFilterAttribute
{
    public const string DeprecationHeader = "Deprecation";
    public const string LinkHeader = "Link";

    public string SuccessorRoute { get; }

    public DeprecatedEndpointAttribute(string successorRoute)
    {
        SuccessorRoute = successorRoute;
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var httpContext = context.HttpContext;
        httpContext.Response.Headers[DeprecationHeader] = "true";
        httpContext.Response.Headers.Append(LinkHeader, $"<{SuccessorRoute}>; rel=\"successor-version\"");

        var logger = httpContext.RequestServices?
            .GetService<ILogger<DeprecatedEndpointAttribute>>();
        var userId = httpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? httpContext.User?.FindFirstValue("sub")
                     ?? "anonymous";

        logger?.LogWarning(
            "Endpoint legado utilizado: {LegacyMethod} {LegacyRoute} -> {SuccessorRoute} (LegacyEndpoint={LegacyEndpoint}, UserId={UserId}, TraceId={TraceId})",
            httpContext.Request.Method,
            httpContext.Request.Path.Value ?? string.Empty,
            SuccessorRoute,
            true,
            userId,
            httpContext.TraceIdentifier);

        base.OnActionExecuting(context);
    }
}

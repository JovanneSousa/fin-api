using System.Security.Claims;
using Fin.Api.Configuration;
using Fin.Api.Configuration.Swagger;
using Fin.API.Configuration;
using Fin.API.Handlers;
using Fin.API.Middlewares;
using Fin.Application.Mapper;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

var configuration = builder.Configuration;

builder.AddSecurityConfig();

builder.Services
    .AddApiConfig()
    .AddDiConfig()
    .AddSwaggerConfig()
    .AddDbContextConfig(configuration, builder.Environment)
    .AddCorsConfig(configuration)
    .AddOidcAuthConfig(configuration, builder.Environment)
    .AddSerilogConfig(builder.Host, configuration, builder.Environment)
    .AddAutoMapper(cfg =>
    {
        cfg.AddMaps(typeof(ApplicationAssemblyMarker).Assembly);
    });
builder.Services
    .AddProblemDetails()
    .AddExceptionHandler<GlobalExceptionHandler>();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseSecurityHeaders();
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} respondeu {StatusCode} em {Elapsed:0.0000} ms";
    options.GetLevel = (httpContext, elapsed, ex) =>
    {
        if (ex != null || httpContext.Response.StatusCode >= 500)
            return LogEventLevel.Error;

        if (httpContext.Response.StatusCode >= 400)
            return LogEventLevel.Warning;

        if (httpContext.Request.Path.StartsWithSegments("/swagger"))
            return LogEventLevel.Debug;

        return LogEventLevel.Information;
    };
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("TraceId", httpContext.TraceIdentifier);
        diagnosticContext.Set("RequestHost", httpContext.Request.Host.Value);

        var userId = httpContext.User?.FindFirstValue(ClaimTypes.NameIdentifier)
                     ?? httpContext.User?.FindFirstValue("sub");
        if (!string.IsNullOrWhiteSpace(userId))
            diagnosticContext.Set("UserId", userId);
    };
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.UseExceptionHandler();

app.UseRouting();

app.UseCors("Production");

// app.UseHttpsRedirection();

app.UseAuthentication();
app.UseMiddleware<UserLogContextMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<UserJitProvisioningMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "healthy" }))
    .AllowAnonymous();

app.MapControllers();

try
{
    Log.Information("Iniciando Fin-API no ambiente {Environment}", app.Environment.EnvironmentName);
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Fin-API encerrada inesperadamente durante a inicialização/execução");
    throw;
}
finally
{
    Log.CloseAndFlush();
}

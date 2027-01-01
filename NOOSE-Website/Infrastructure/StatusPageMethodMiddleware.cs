using Microsoft.AspNetCore.Diagnostics;

namespace NOOSE_Website.Infrastructure;

/// <summary>Renders a re-executed status or error page as GET, a refused form stays refused.</summary>
public sealed class StatusPageMethodMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var reExecuted = context.Features.Get<IStatusCodeReExecuteFeature>() is not null
            || context.Features.Get<IExceptionHandlerFeature>() is not null;
        if (reExecuted && HttpMethods.IsPost(context.Request.Method))
        {
            context.Request.Method = HttpMethods.Get;
        }
        return next(context);
    }
}

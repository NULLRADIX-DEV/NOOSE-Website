using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Diagnostics;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Usage;
using NOOSE_Website.Services.Usage;

namespace NOOSE_Website.Infrastructure.Errors;

/// <summary>Where an error happened, as a route template; never the address.</summary>
public static class ErrorPage
{
    public const string Background = "Hintergrund";

    private const string FrameworkCategories = "Microsoft.AspNetCore";
    private const string CircuitRoute = "/_blazor";

    /// <summary>Template of the circuit's page or the request's route; null when neither is known.</summary>
    public static string? Current(CircuitServicesAccessor circuit, IHttpContextAccessor http, string category)
    {
        try
        {
            if (circuit.Services is { } services)
            {
                return OfCircuit(services);
            }
            if (http.HttpContext is { } context)
            {
                return OfRequest(context);
            }
        }
        catch
        {
            // page is optional
            return null;
        }
        return category.StartsWith(FrameworkCategories, StringComparison.Ordinal) ? null : Background;
    }

    private static string? OfCircuit(IServiceProvider services)
    {
        var pageType = services.GetService<LoadTimeMeter>()?.PageType;
        var nav = services.GetService<NavigationManager>();
        return pageType is null || nav is null
            ? null
            : LoadTimeKeys.Template(pageType, nav.ToBaseRelativePath(nav.Uri));
    }

    private static string? OfRequest(HttpContext context)
    {
        // endpoint is /Error now
        var handled = context.Features.Get<IExceptionHandlerFeature>();
        var endpoint = handled is null ? context.GetEndpoint() : handled.Endpoint;
        if ((endpoint as RouteEndpoint)?.RoutePattern.RawText is not { } raw)
        {
            return null;
        }
        var template = LoadTimeKeys.Normalize(raw);
        return template == CircuitRoute || template.StartsWith(CircuitRoute + "/", StringComparison.Ordinal)
            ? null
            : template;
    }
}

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.WebUtilities;

namespace NOOSE_Website.Components.Account;

/// <summary>Sends a failed Discord login back to the login page, ready for a second try.</summary>
public static class DiscordLoginFailure
{
    public const string ExpiredText = "Die Anmeldung ist nicht mehr gültig. Bitte noch einmal anmelden.";
    public const string CancelledText = "Die Anmeldung wurde bei Discord abgebrochen.";
    public const string FailedText = "Die Anmeldung über Discord hat nicht geklappt. Bitte noch einmal versuchen.";

    private const string LoginPage = "/Account/Login";

    // framework wording
    private const string CorrelationMessage = "Correlation failed.";
    private const string StateMessage = "The oauth state was missing or invalid.";

    private static readonly string[] KeptParameters = ["returnUrl", "source", "inviteToken"];

    public static Task HandleAsync(RemoteFailureContext context)
    {
        var text = TextFor(context.Failure);
        if (text == FailedText)
        {
            context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("NOOSE.ExternalLogin")
                .LogError(context.Failure, "Discord-Anmeldung fehlgeschlagen.");
        }

        context.Response.Redirect(RetryUrl(text, context.Properties?.RedirectUri));
        context.HandleResponse();
        return Task.CompletedTask;
    }

    private static string TextFor(Exception? failure) => failure switch
    {
        { Message: CorrelationMessage or StateMessage } => ExpiredText,
        not null when failure.Data["error"]?.ToString() == "access_denied" => CancelledText,
        _ => FailedText,
    };

    private static string RetryUrl(string text, string? callback)
    {
        var url = QueryHelpers.AddQueryString(LoginPage, "fehler", text);
        var queryStart = callback?.IndexOf('?') ?? -1;
        if (queryStart < 0)
        {
            return url;
        }

        var query = QueryHelpers.ParseQuery(callback![queryStart..]);
        foreach (var name in KeptParameters)
        {
            if (query.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value))
            {
                url = QueryHelpers.AddQueryString(url, name, value.ToString());
            }
        }
        return url;
    }
}

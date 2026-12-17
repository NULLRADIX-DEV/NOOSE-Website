using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using NOOSE_Website.Authorization;

namespace NOOSE_Website.Components.Account;

/// <summary>Carries auth state into interactive components and revalidates it (kill-switch). Never revalidates a demo principal away.</summary>
/// <remarks>
/// Registered only on instances that are not the demo (Program.cs). It used to present anonymous circuits as the
/// demo agent when the database flag DemoModusAktiv was on, which on production would have opened the real data to
/// every visitor. The demo instance has its own provider, see <see cref="NOOSE_Website.Infrastructure.DemoInstance"/>.
/// </remarks>
internal sealed class DemoAwareAuthenticationStateProvider(
    ILoggerFactory loggerFactory,
    IAgentSessionCheck sessionCheck)
    : RevalidatingServerAuthenticationStateProvider(loggerFactory)
{
    protected override TimeSpan RevalidationInterval => AuthTimings.CircuitValidation;

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        // No SetAuthenticationState here on purpose (would re-notify mid-resolution).
        AuthenticationState? state = null;
        try
        {
            state = await base.GetAuthenticationStateAsync();
        }
        catch
        {
            /* circuit without a seeded auth state: stays anonymous */
        }

        return state ?? new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
    }

    protected override async Task<bool> ValidateAuthenticationStateAsync(
        AuthenticationState authenticationState, CancellationToken cancellationToken)
    {
        return await sessionCheck.IsValidAsync(authenticationState.User, cancellationToken);
    }
}

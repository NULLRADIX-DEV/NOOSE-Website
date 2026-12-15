namespace NOOSE_Website.Services;

/// <summary>Viewer property behind shared figures.</summary>
public readonly record struct DashboardAudience(bool IsLeadership)
{
    public static DashboardAudience From(ViewerScope scope) => new(scope.IsLeadership);
}

using NOOSE_Website.Models.Statistics;
using NOOSE_Website.Navigation;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Models.Analysis;

/// <summary>The sibling pages of the statistics and of the evidence log; the guards stay in <see cref="SectionPolicies"/>.</summary>
public static class AnalysisPages
{
    public const string Statistics = "/statistik";
    public const string Evidence = "/nachweis";
    public const string Leads = "/ermittlungshinweise";

    public const string Overview = "ueberblick";
    public const string Inventory = "bestand";
    public const string Activity = "aktivitaet";
    public const string Threat = "bedrohung";
    public const string Abductions = "entfuehrungen";
    public const string Network = "netzwerk";
    public const string Routes = "routen";
    public const string Cash = "kasse";
    public const string Financing = "finanzierung";
    public const string Food = "verpflegung";
    public const string Office = "dienststelle";
    public const string Usage = "nutzung";
    public const string LoadTimes = "ladezeiten";
    public const string Reports = "lageberichte";

    public const string Chronicle = "chronik";
    public const string Changes = "aenderungen";
    public const string Accesses = "zugriffe";
    public const string Situation = "lagebild";
    public const string Profile = "agenten-profil";
    public const string Flags = "auffaelligkeiten";
    public const string Rules = "regeln";

    private const string Protocol = "Protokoll";
    private const string CounterIntel = "Gegenaufklärung";

    private static readonly Dictionary<string, (string Tab, string Label, string? Group)[]> All = new(StringComparer.Ordinal)
    {
        [Statistics] =
        [
            (Overview, "Überblick", null), (Inventory, "Bestand", null), (Activity, "Aktivität", null), (Threat, "Bedrohungslage", null),
            (Abductions, "Entführungen", null), (Network, "Netzwerk", null), (Routes, "Routen", null), (Cash, "Kasse", null),
            (Financing, "Finanzierungen", null), (Food, "Verpflegung", null), (Office, "Dienststelle", null), (Usage, "Nutzung", null),
            (LoadTimes, "Ladezeiten", null), (Reports, "Lageberichte", null),
        ],
        [Evidence] =
        [
            (Chronicle, "Chronik", null), (Changes, "Änderungen", Protocol), (Accesses, "Zugriffe", Protocol),
            (Situation, "Lagebild", CounterIntel), (Profile, "Agenten-Profil", CounterIntel), (Flags, "Auffälligkeiten", CounterIntel),
            (Rules, "Regeln", CounterIntel),
        ],
    };

    public static IReadOnlyList<string> Tabs(string route) => All[route].Select(p => p.Tab).ToList();

    public static string Label(string route, string tab) => All[route].First(p => p.Tab == tab).Label;

    /// <summary>The pages a viewer gets; <paramref name="allows"/> answers for a policy.</summary>
    public static async Task<IReadOnlySet<string>> OpenAsync(string route, Func<string, Task<bool>> allows)
    {
        var answers = new Dictionary<string, bool>(StringComparer.Ordinal);
        var open = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (tab, _, _) in All[route])
        {
            if (SectionPolicies.For(route, tab) is { } policy)
            {
                if (!answers.TryGetValue(policy, out var allowed))
                {
                    answers[policy] = allowed = await allows(policy);
                }
                if (!allowed)
                {
                    continue;
                }
            }
            open.Add(tab);
        }
        return open;
    }

    /// <summary>The page of a <c>?tab=</c> value; unknown or forbidden ones give the first.</summary>
    public static string Known(string route, string? tab, IReadOnlySet<string> open)
        => tab is not null && open.Contains(tab) ? tab : All[route][0].Tab;

    public static string Address(string route, string tab, params (string Name, string? Value)[] more)
    {
        var values = more.Where(m => !string.IsNullOrEmpty(m.Value)).Select(m => $"{m.Name}={Uri.EscapeDataString(m.Value!)}");
        var query = string.Join('&', (tab == All[route][0].Tab ? Array.Empty<string>() : [$"tab={tab}"]).Concat(values));
        return query.Length == 0 ? route : $"{route}?{query}";
    }

    /// <summary>The side list, the pages under their groups.</summary>
    public static IReadOnlyList<SideBlock> Blocks(string route, string current, IReadOnlySet<string> open, params (string Name, string? Value)[] more)
        => All[route].Where(p => open.Contains(p.Tab))
            .GroupBy(p => p.Group)
            .Select(g => new SideBlock(g.Key, g.Select(p => new SideLink(p.Label, Address(route, p.Tab, more), null, p.Tab == current, p.Tab)).ToList()))
            .ToList();

    /// <summary>Period and switch as the address keeps them; the defaults are left out.</summary>
    public static (string Name, string? Value)[] Slice(StatisticsRange range, bool includeRestricted)
        => [("range", range == StatisticsRange.Months12 ? null : StatisticsRangeDisplay.Token(range)), ("vs", includeRestricted ? null : "0")];
}

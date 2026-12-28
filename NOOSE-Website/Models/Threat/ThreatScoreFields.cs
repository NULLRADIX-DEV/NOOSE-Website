using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Threat;

/// <summary>One number of the threat score as the settings show it.</summary>
/// <param name="Sum">True where it counts towards a sum that has to add up.</param>
public sealed record ThreatScoreField(string Name, Func<ThreatScoreConfiguration, double> Get, Action<ThreatScoreConfiguration, double> Set,
    decimal Min = 0, decimal? Max = null, decimal Step = 1, bool Sum = false, bool Whole = false);

/// <summary>Numbers that belong together.</summary>
/// <param name="Must">The sum the marked numbers have to reach; null where nothing adds up.</param>
public sealed record ThreatScorePart(string Key, string Name, IReadOnlyList<ThreatScoreField> Fields, Func<ThreatScoreConfiguration, double>? Must = null, string? Note = null)
{
    public double Reached(ThreatScoreConfiguration k) => Fields.Where(f => f.Sum).Sum(f => f.Get(k));

    public bool Fits(ThreatScoreConfiguration k) => Must is null || Math.Abs(Reached(k) - Must(k)) < 1e-6;
}

/// <summary>Every number of the threat score, in the parts the settings show.</summary>
public static class ThreatScoreFields
{
    public static IReadOnlyList<ThreatScorePart> Shared { get; } =
    [
        new("zeit", "Zeit und Schwellen",
        [
            new("Halbwertszeit in Tagen", k => k.HalfLifeDays, (k, v) => k.HalfLifeDays = v, 1, null, 5),
            new("Frisch bis Tag", k => k.ConfidenceFreshDays, (k, v) => k.ConfidenceFreshDays = (int)v, 1, Whole: true),
            new("Triage ab Score", k => k.TriageThreshold, (k, v) => k.TriageThreshold = (int)v, 0, 100, Whole: true),
            new("Alarm ab Anstieg um", k => k.AlarmDeltaThreshold, (k, v) => k.AlarmDeltaThreshold = v),
            new("Alarm erst ab Score", k => k.AlarmMinScore, (k, v) => k.AlarmMinScore = (int)v, 0, 100, Whole: true),
        ], Note: "Steigt ein Score zwischen zwei Berechnungen so stark und erreicht er den zweiten Wert, bekommt die Führung eine Meldung."),
        new("schwere", "Schwere der Doks",
        [
            new("Schwere Art", k => k.KindWeightHeavy, (k, v) => k.KindWeightHeavy = v, 1, null, 0.5m),
            new("Mittlere Art", k => k.KindWeightMedium, (k, v) => k.KindWeightMedium = v, 1, null, 0.5m),
            new("Leichte Art", k => k.KindWeightLight, (k, v) => k.KindWeightLight = v, 1, null, 0.5m),
            new("Ausgang: Erschossen", k => k.OutcomeShot, (k, v) => k.OutcomeShot = v, 0, null, 0.5m),
            new("Ausgang: Spritze", k => k.OutcomeInjection, (k, v) => k.OutcomeInjection = v, 0, null, 0.5m),
            new("Ausgang: läuft noch", k => k.OutcomeRunningStill, (k, v) => k.OutcomeRunningStill = v, 0, null, 0.5m),
            new("Ausgang: entlassen", k => k.OutcomeReleased, (k, v) => k.OutcomeReleased = v, 0, null, 0.5m),
        ]),
    ];

    public static IReadOnlyList<ThreatScorePart> Faction { get; } =
    [
        new("f-anteile", "Anteile am Score",
        [
            new("Heat", k => k.CapS1, (k, v) => k.CapS1 = v, Sum: true),
            new("Organisation", k => k.CapS2, (k, v) => k.CapS2 = v, Sum: true),
            new("Konflikt", k => k.CapS3, (k, v) => k.CapS3 = v, Sum: true),
            new("Netzwerk", k => k.CapS4, (k, v) => k.CapS4 = v, Sum: true),
        ], _ => 100),
        new("f-organisation", "Organisation im Einzelnen",
        [
            new("Größe", k => k.CapSize, (k, v) => k.CapSize = v, Sum: true),
            new("Ränge, höchstens", k => k.RanksMaxPoints, (k, v) => k.RanksMaxPoints = (int)v, Sum: true, Whole: true),
            new("Leitung besetzt", k => k.LeadPoints, (k, v) => k.LeadPoints = v, Step: 0.5m, Sum: true),
            new("Anwesen", k => k.EstatePoints, (k, v) => k.EstatePoints = v, Step: 0.5m, Sum: true),
            new("Waffen", k => k.CapWeapons, (k, v) => k.CapWeapons = v, Step: 0.5m, Sum: true),
            new("Infrastruktur", k => k.CapInfra, (k, v) => k.CapInfra = v, Step: 0.5m, Sum: true),
        ], k => k.CapS2),
        new("f-gewichte", "Gewichte und Nenner",
        [
            new("Heat-Nenner", k => k.S1Denominator, (k, v) => k.S1Denominator = v, 0.1m, null, 0.5m),
            new("Gewicht der Doks", k => k.DocHeatWeight, (k, v) => k.DocHeatWeight = v, Step: 0.1m),
            new("Doks je Mitglied, höchstens", k => k.PerMemberDocCap, (k, v) => k.PerMemberDocCap = v),
            new("Größen-Nenner", k => k.SizeDenominator, (k, v) => k.SizeDenominator = v, 0.1m),
            new("Waffen-Nenner", k => k.WeaponsDenominator, (k, v) => k.WeaponsDenominator = v, 0.1m),
            new("Infrastruktur-Nenner", k => k.InfraDenominator, (k, v) => k.InfraDenominator = v, 0.1m),
            new("Gewicht der Routen", k => k.DrugRouteWeight, (k, v) => k.DrugRouteWeight = v, Step: 0.5m),
            new("Konflikt-Nenner", k => k.S3Denominator, (k, v) => k.S3Denominator = v, 0.1m),
            new("Gewicht der Konflikte", k => k.ConflictWeight, (k, v) => k.ConflictWeight = v, Step: 0.5m),
            new("Gewicht der Bündnisse", k => k.AllianceWeight, (k, v) => k.AllianceWeight = v, Step: 0.5m),
            new("Netzwerk-Nenner", k => k.S4Denominator, (k, v) => k.S4Denominator = v, 0.1m),
        ]),
    ];

    public static IReadOnlyList<ThreatScorePart> Person { get; } =
    [
        new("p-anteile", "Anteile am Score",
        [
            new("Heat", k => k.CapP1, (k, v) => k.CapP1 = v, Sum: true),
            new("Bewaffnung", k => k.CapP2, (k, v) => k.CapP2 = v, Sum: true),
            new("Observationen", k => k.CapP3, (k, v) => k.CapP3 = v, Sum: true),
            new("Soziale Gefahr", k => k.CapP4, (k, v) => k.CapP4 = v, Sum: true),
            new("Netzwerk", k => k.CapP5, (k, v) => k.CapP5 = v, Sum: true),
        ], _ => 100),
        new("p-bewaffnung", "Bewaffnung im Einzelnen",
        [
            new("Waffen", k => k.PersonCapWeapons, (k, v) => k.PersonCapWeapons = v, Sum: true),
            new("Flüchtig", k => k.FugitivePoints, (k, v) => k.FugitivePoints = v, Step: 0.5m, Sum: true),
        ], k => k.CapP2),
        new("p-gewichte", "Gewichte und Nenner",
        [
            new("Heat-Nenner", k => k.P1Denominator, (k, v) => k.P1Denominator = v, 0.1m),
            new("Waffen-Nenner", k => k.PersonWeaponsDenominator, (k, v) => k.PersonWeaponsDenominator = v, 0.1m),
            new("Observations-Nenner", k => k.P3Denominator, (k, v) => k.P3Denominator = v, 0.1m),
            new("Gewicht abgeschlossener Observationen", k => k.ObservationCompletedWeight, (k, v) => k.ObservationCompletedWeight = v, Step: 0.1m),
            new("Nenner der sozialen Gefahr", k => k.P4Denominator, (k, v) => k.P4Denominator = v, 0.1m),
            new("Gewicht: Feind", k => k.EnemyWeight, (k, v) => k.EnemyWeight = v, Step: 0.5m),
            new("Gewicht: Verbündeter", k => k.AllyWeight, (k, v) => k.AllyWeight = v, Step: 0.5m),
            new("Gewicht: Geschäftspartner", k => k.GpWeight, (k, v) => k.GpWeight = v, Step: 0.5m),
            new("Gewicht: Leitungsrolle", k => k.LeadWeight, (k, v) => k.LeadWeight = v, Step: 0.5m),
            new("Netzwerk-Nenner", k => k.P5Denominator, (k, v) => k.P5Denominator = v, 0.1m),
        ]),
    ];

    /// <summary>The parts whose sums do not add up.</summary>
    public static IReadOnlyList<ThreatScorePart> Off(ThreatScoreConfiguration k) => Faction.Concat(Person).Where(p => !p.Fits(k)).ToList();
}

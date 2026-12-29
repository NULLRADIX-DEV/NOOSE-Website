using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Components;

/// <summary>Module writes leave the typed probation days alone.</summary>
public sealed class TrainingModulesScanTests
{
    private static string Panel([CallerFilePath] string here = "")
        => File.ReadAllText(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "NOOSE-Website", "Components", "Pages",
            "Admin", "Shared", "TrainingModulesPanel.razor")));

    [Fact]
    public void A_look_at_the_modules_keeps_the_typed_days()
    {
        var panel = Panel();

        Assert.Contains("<SettingsTopics Topics=\"Topics\" Keep=\"true\"", panel, StringComparison.Ordinal);
        // only days reload
        Assert.DoesNotContain("LoadAsync()", panel, StringComparison.Ordinal);
        Assert.DoesNotContain("RunAsync(() => ModuleService.", panel, StringComparison.Ordinal);
    }
}

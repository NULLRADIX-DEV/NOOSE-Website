using NOOSE_Website.Services;
using NSubstitute;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>A recruiting automation config with the oral application switch set as the test needs.</summary>
public static class FakeRecruitingAutomation
{
    public static IRecruitingAutomationService With(bool oralEnabled = true, string? oralTemplateId = null)
    {
        var automation = Substitute.For<IRecruitingAutomationService>();
        automation.GetAsync(Arg.Any<CancellationToken>())
            .Returns(new RecruitingAutomationConfig(true, "tpl-written", oralEnabled, oralTemplateId));
        return automation;
    }
}

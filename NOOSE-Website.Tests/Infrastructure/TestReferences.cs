using NOOSE_Website.Models.Recruiting;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Valid reference for unrelated submit tests.</summary>
public static class TestReferences
{
    public static List<ApplicationReference> One()
        => [new ApplicationReference { Name = "Lisa Meyer", Phone = "555-1234" }];
}

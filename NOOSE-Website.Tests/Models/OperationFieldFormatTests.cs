using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Operations;

namespace NOOSE_Website.Tests.Models;

/// <summary>Canonical field values and rebasing the edit form after a conflict.</summary>
public class OperationFieldFormatTests
{
    [Fact]
    public void Rebase_TakesForeignValueForUntouchedField_KeepsOwnEdit()
    {
        var loaded = new OperationInput { Title = "T", Remarks = "alt", Result = "alt" };
        var input = new OperationInput { Title = "T", Remarks = "alt", Result = "meins" };
        var fresh = new OperationInput { Title = "T", Remarks = "vom Kollegen", Result = "auch fremd", Status = OperationStatus.Completed };

        OperationFieldFormat.Rebase(input, loaded, fresh);

        Assert.Equal("vom Kollegen", input.Remarks);
        Assert.Equal("meins", input.Result);
        Assert.Equal(OperationStatus.Completed, input.Status);
    }

    [Fact]
    public void Of_LocalInputAndUtcRecordOfSameInstant_AreEqual()
    {
        var utc = new DateTime(2026, 12, 14, 23, 30, 0, DateTimeKind.Utc);
        var record = new NOOSE_Website.Data.Entities.Operations.Operation { Start = DateTime.SpecifyKind(utc, DateTimeKind.Unspecified) };

        Assert.Equal(OperationFieldFormat.Of(OperationField.Start, record),
            OperationFieldFormat.Of(OperationField.Start, OperationInput.From(record)));
    }
}

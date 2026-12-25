using System.Security.Claims;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Evidence;
using NOOSE_Website.Models.Operations;
using NOOSE_Website.Services;
using NOOSE_Website.Tests.Infrastructure;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace NOOSE_Website.Tests.Services;

/// <summary>What the protocol dialog keeps, takes from a read and does when a save goes wrong.</summary>
public sealed class EvidenceProtocolFormTests
{
    private static readonly DateTime Now = new(2026, 1, 10, 18, 30, 42, DateTimeKind.Local);
    private static readonly ClaimsPrincipal Actor = ClaimsPrincipalBuilder.Agent("author").WithRank(Rank.SpecialAgent).Build();

    private readonly IOperationEvidenceService _service = Substitute.For<IOperationEvidenceService>();

    public EvidenceProtocolFormTests()
    {
        _service.CreateAsync(default!, default!, default!, default).ReturnsForAnyArgs("p1");
        var photos = 0;
        _service.AddPhotoAsync(default!, default!, default!, default!, default, default!, default)
            .ReturnsForAnyArgs(_ => $"photo{++photos}");
    }

    private static EvidenceProtocolForm Fresh() => EvidenceProtocolForm.New("op", "author", Now);

    private static ScannedInventory Read(string? title = "Kofferraum (LSV 4711)", long cash = 0, long blackMoney = 0,
        params (string Name, int Quantity)[] items)
        => new(title, InventoryScanRules.PlateFrom(title), items.Select(i => new ScannedItem(i.Name, null, i.Quantity)).ToList(),
            null, null, 0, cash, blackMoney, 0, []);

    private static EvidenceProtocolView View(bool personHidden = false, string? personId = null, string? person = null, string? entryId = null,
        params EvidenceProtocolPhotoView[] photos)
        => new("p1", 3, EvidenceOrigin.Vehicle, "LSV 4711", null, personId, person, null, personHidden,
            new DateTime(2026, 1, 10, 17, 30, 42, 7, DateTimeKind.Utc), "Wolf", "Notiz", 50, 0,
            [new ScannedItem("Onigiri", "onigiri", 5)], photos, entryId, entryId is null ? null : "FIB-ASS-2026-0042", true, true, "wolf");

    private static string AddPicture(EvidenceProtocolForm form, string name)
    {
        Assert.True(form.AddPicture(name, "image/png", [1, 2, 3], "data:preview"));
        return form.Pictures[^1].Key;
    }

    private static (string, int)[] ItemsOf(EvidenceProtocolForm form) => form.Lines.Select(l => (l.ItemName, l.Quantity)).ToArray();

    // ---- opening and closing ----

    [Fact]
    public void ANewProtocol_StartsNowWithTheAgent_AndMayBeClosed()
    {
        var form = Fresh();

        Assert.Equal("author", form.SecuredById);
        Assert.Equal(new DateTime(2026, 1, 10, 18, 30, 0, DateTimeKind.Local).ToUniversalTime(), form.ToInput().SecuredAt);
        Assert.False(form.HasChanges);
    }

    [Fact]
    public void AStoredProtocol_ComesBackUnchanged()
    {
        var stored = View(personId: "open", person: "John Doe (FIB-P-2025-0123)");

        var form = EvidenceProtocolForm.From("op", stored);
        var input = form.ToInput();

        Assert.False(form.HasChanges);
        Assert.Equal(stored.SecuredAt, input.SecuredAt);
        Assert.Equal(("open", "wolf", 50L), (input.PersonId, input.SecuredById, input.Cash));
        Assert.Null(input.PersonName);
        Assert.Equal("onigiri", input.Lines.Single().ItemId);
        Assert.Equal(new (string, int)[] { ("Onigiri", 5) }, ItemsOf(form));
    }

    [Fact]
    public void AFreeName_ComesBackAsName()
    {
        var input = EvidenceProtocolForm.From("op", View(person: "Unbekannter")).ToInput();

        Assert.Null(input.PersonId);
        Assert.Equal("Unbekannter", input.PersonName);
    }

    [Fact]
    public void AHiddenPerson_IsSentEmpty_AndNeverSuggested()
    {
        var form = EvidenceProtocolForm.From("op", View(personHidden: true, person: OperationEvidenceRules.HiddenPerson));

        var input = form.ToInput();

        Assert.Null(input.PersonId);
        Assert.Null(input.PersonName);
        Assert.Null(form.OpenPlate);
    }

    public static TheoryData<Action<EvidenceProtocolForm>> Changes => new()
    {
        f => f.LicensePlate = "LSV 1",
        f => f.Notes = "neu",
        f => f.Lines[0].Quantity = 6,
        f => f.Lines.Clear(),
        f => f.ChooseOrigin(EvidenceOrigin.Person),
        f => f.Time = TimeSpan.Zero,
        f => f.AddPicture("a.png", "image/png", [1], null),
        f => f.RemovePicture(f.Pictures[0]),
    };

    [Theory]
    [MemberData(nameof(Changes))]
    public void AnyChange_IsAskedAbout(Action<EvidenceProtocolForm> change)
    {
        var form = EvidenceProtocolForm.From("op", View(photos: [new EvidenceProtocolPhotoView("old", "alt.png", false)]));

        change(form);

        Assert.True(form.HasChanges);
    }

    [Fact]
    public void AnEmptyRow_IsNoChange()
    {
        var form = Fresh();

        form.Lines.Add(new EvidenceLineInput());

        Assert.False(form.HasChanges);
        Assert.False(form.HasItems);
    }

    // ---- scan ----

    [Fact]
    public void ARead_FillsAnUntouchedForm()
    {
        var form = Fresh();
        var key = AddPicture(form, "a.png");

        var hint = form.Apply([Read(cash: 1200, blackMoney: 50, items: [("Onigiri", 127), ("Ramune", 125)])], false, [key]);

        Assert.Null(hint);
        Assert.Equal(("LSV 4711", EvidenceOrigin.Vehicle, 1200L, 50L), (form.LicensePlate, form.Origin, form.Cash, form.BlackMoney));
        Assert.Equal(new (string, int)[] { ("Onigiri", 127), ("Ramune", 125) }, ItemsOf(form));
        Assert.True(form.Pictures[0].WasRead);
    }

    [Fact]
    public void ARead_OfPockets_MeansAPerson()
    {
        var form = Fresh();

        form.Apply([Read("Inventar", items: [("Dietrich", 1)])], false, []);

        Assert.Equal(EvidenceOrigin.Person, form.Origin);
        Assert.Null(form.LicensePlate);
    }

    [Fact]
    public void ARead_KeepsWhatTheAgentEntered()
    {
        var typed = Fresh();
        typed.LicensePlate = "ABC 1";
        typed.Apply([Read("Inventar", items: [("Dietrich", 1)])], false, []);
        typed.Apply([Read(items: [("Dietrich", 1)])], true, []);
        Assert.Equal((EvidenceOrigin.Vehicle, "ABC 1"), (typed.Origin, typed.LicensePlate));

        var chosen = Fresh();
        chosen.ChooseOrigin(EvidenceOrigin.Person);
        chosen.Apply([Read(items: [("Dietrich", 1)])], false, []);
        Assert.Equal(EvidenceOrigin.Person, chosen.Origin);
        Assert.Null(chosen.LicensePlate);
    }

    [Theory]
    [InlineData(0, 300, false, 300, false)]
    [InlineData(100, 300, false, 100, true)]
    [InlineData(100, 300, true, 300, false)]
    [InlineData(100, 0, true, 100, false)]
    [InlineData(300, 300, false, 300, false)]
    public void Money_IsTakenOnlyIntoAnEmptyField_OrWhenReplacing(long before, long read, bool replace, long after, bool told)
    {
        var form = Fresh();
        form.Cash = before;

        var hint = form.Apply([Read(cash: read, items: [("Onigiri", 1)])], replace, []);

        Assert.Equal(after, form.Cash);
        Assert.Equal(told, hint is not null);
    }

    [Fact]
    public void AddingAndReplacing_FollowTheChoice()
    {
        var form = Fresh();
        form.Apply([Read(items: [("Onigiri", 5)])], false, []);

        form.Apply([Read(items: [("onigiri", 2), ("Dango", 1)])], false, []);
        Assert.Equal(new (string, int)[] { ("Onigiri", 7), ("Dango", 1) }, ItemsOf(form));

        form.Apply([Read(items: [("Dango", 4)])], true, []);
        Assert.Equal(new (string, int)[] { ("Dango", 4) }, ItemsOf(form));
    }

    [Fact]
    public void MoneyAlone_LeavesTheListAlone_AndSaysSo()
    {
        var form = Fresh();
        form.Lines.Add(new EvidenceLineInput { ItemName = "Onigiri", Quantity = 5 });

        var hint = form.Apply([Read(cash: 10)], true, []);

        Assert.Equal("Es waren keine Gegenstände dabei, die Liste bleibt unverändert.", hint);
        Assert.Equal(5, form.Lines.Single().Quantity);
        Assert.Equal(10, form.Cash);
    }

    [Fact]
    public void ARefusedRead_ChangesNothing()
    {
        var form = Fresh();
        form.Lines.Add(new EvidenceLineInput { ItemName = "Onigiri", Quantity = int.MaxValue });
        var key = AddPicture(form, "a.png");

        Assert.Throws<InvalidOperationException>(() => form.Apply([Read(cash: 10, items: [("Onigiri", 1)])], false, [key]));

        Assert.Equal((int.MaxValue, 0L, false), (form.Lines.Single().Quantity, form.Cash, form.Pictures[0].WasRead));
        Assert.Null(form.LicensePlate);
    }

    [Fact]
    public void AStoredProtocolInTheRoom_TakesNoRead()
    {
        var form = EvidenceProtocolForm.From("op", View(entryId: "e1"));

        Assert.True(form.Locked);
        Assert.Throws<InvalidOperationException>(() => form.Apply([Read(items: [("Onigiri", 1)])], false, []));
        Assert.False(form.HasChanges);
    }

    // ---- holder ----

    [Fact]
    public void AHolder_IsLookedUpOnlyWhileNoneIsSet()
    {
        var form = Fresh();
        Assert.Null(form.OpenPlate);

        form.LicensePlate = " - ";
        Assert.Null(form.OpenPlate);

        form.LicensePlate = "LSV 4711";
        Assert.Equal("LSV 4711", form.OpenPlate);

        form.FreeName = true;
        Assert.Equal("LSV 4711", form.OpenPlate);
        form.PersonName = "Unbekannter";
        Assert.Null(form.OpenPlate);

        form.TakeHolder(new PlateHolder("open", "John Doe", "FIB-P-2025-0123"));
        Assert.Null(form.OpenPlate);
        Assert.Equal("open", form.ToInput().PersonId);
        Assert.Null(form.ToInput().PersonName);

        form.Person = null;
        form.ChooseOrigin(EvidenceOrigin.Person);
        Assert.Null(form.OpenPlate);
    }

    [Fact]
    public void RenamingALine_LetsGoOfItsItem()
    {
        var line = new EvidenceLineInput { ItemId = "onigiri", ItemName = "Onigiri" };

        EvidenceProtocolForm.Rename(line, " onigiri ");
        Assert.Equal("onigiri", line.ItemId);

        EvidenceProtocolForm.Rename(line, "Ramune");
        Assert.Null(line.ItemId);
        Assert.Equal("Ramune", line.ItemName);
    }

    // ---- saving ----

    [Fact]
    public async Task Pictures_GoUpAfterTheProtocol_AndReadOnesAreMarked()
    {
        var form = Fresh();
        var read = AddPicture(form, "gelesen.png");
        AddPicture(form, "tatort.png");
        form.Apply([Read(items: [("Onigiri", 1)])], false, [read]);

        var failures = await form.SaveAsync(_service, Actor);

        Assert.Empty(failures!);
        Assert.False(form.HasChanges);
        Received.InOrder(() =>
        {
            _service.CreateAsync("op", Arg.Any<EvidenceProtocolInput>(), Actor);
            _service.AddPhotoAsync("p1", Arg.Any<Stream>(), "gelesen.png", "image/png", 3, Actor);
            _service.AddPhotoAsync("p1", Arg.Any<Stream>(), "tatort.png", "image/png", 3, Actor);
            _service.MarkReadAsync(Arg.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(new[] { "photo1" })), Actor);
        });
        // content is freed
        Assert.All(form.Pictures, p => Assert.Null(p.Bytes));
        Assert.Equal("/dateien/operationen/beweis/photo1", form.Pictures[0].FullUrl);
        Assert.Equal(read, form.Pictures[0].Key);
    }

    [Fact]
    public async Task AFailedUpload_KeepsTheProtocol_AndTheNextSaveCreatesNoSecond()
    {
        var form = Fresh();
        AddPicture(form, "gut.png");
        var bad = AddPicture(form, "kaputt.png");
        form.Apply([Read(items: [("Onigiri", 1)])], false, [bad]);
        var broken = true;
        _service.AddPhotoAsync("p1", Arg.Any<Stream>(), "kaputt.png", "image/png", 3, Actor)
            .Returns(_ => broken ? throw new IOException(@"C:\geheim") : "late");

        var first = await form.SaveAsync(_service, Actor);

        var failure = Assert.Single(first!);
        Assert.Equal("kaputt.png: ließ sich nicht hochladen.", failure.Text);
        Assert.IsType<IOException>(failure.Unexpected);
        Assert.Equal("p1", form.Id);
        Assert.True(form.HasChanges);
        await _service.DidNotReceiveWithAnyArgs().MarkReadAsync(default!, default!, default);

        broken = false;
        Assert.Empty((await form.SaveAsync(_service, Actor))!);

        await _service.ReceivedWithAnyArgs(1).CreateAsync(default!, default!, default!, default);
        await _service.Received(1).UpdateAsync("p1", Arg.Any<EvidenceProtocolInput>(), Actor);
        await _service.Received(1).AddPhotoAsync("p1", Arg.Any<Stream>(), "gut.png", "image/png", 3, Actor);
        await _service.Received(1).MarkReadAsync(Arg.Is<IReadOnlyCollection<string>>(ids => ids.SequenceEqual(new[] { "late" })), Actor);
        Assert.False(form.HasChanges);
    }

    [Fact]
    public async Task ARefusedPicture_NamesTheReason()
    {
        var form = Fresh();
        AddPicture(form, "a.png");
        _service.AddPhotoAsync(default!, default!, default!, default!, default, default!, default)
            .ThrowsAsyncForAnyArgs(new InvalidOperationException("Das Bild ist zu groß (höchstens 10 MB)."));

        var failure = Assert.Single((await form.SaveAsync(_service, Actor))!);

        Assert.Equal("a.png: Das Bild ist zu groß (höchstens 10 MB).", failure.Text);
        Assert.Null(failure.Unexpected);
    }

    [Fact]
    public async Task ARefusedSave_UploadsNothing_AndStaysOpen()
    {
        var form = Fresh();
        AddPicture(form, "a.png");
        _service.CreateAsync(default!, default!, default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("nein"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => form.SaveAsync(_service, Actor));

        Assert.Null(form.Id);
        Assert.True(form.HasChanges);
        await _service.DidNotReceiveWithAnyArgs().AddPhotoAsync(default!, default!, default!, default!, default, default!, default);
        // next try works
        await Assert.ThrowsAsync<InvalidOperationException>(() => form.SaveAsync(_service, Actor));
    }

    [Fact]
    public async Task ASecondClick_WhileSaving_DoesNothing()
    {
        var form = Fresh();
        var running = new TaskCompletionSource<string>();
        _service.CreateAsync(default!, default!, default!, default).ReturnsForAnyArgs(running.Task);

        var first = form.SaveAsync(_service, Actor);
        Assert.Null(await form.SaveAsync(_service, Actor));
        running.SetResult("p1");

        Assert.Empty((await first)!);
        await _service.ReceivedWithAnyArgs(1).CreateAsync(default!, default!, default!, default);
        await _service.DidNotReceiveWithAnyArgs().UpdateAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task ARemovedPicture_GoesWithTheSave_EvenWhenSomeoneWasFaster()
    {
        var form = EvidenceProtocolForm.From("op", View(photos:
            [new EvidenceProtocolPhotoView("old", "alt.png", false), new EvidenceProtocolPhotoView("gone", "weg.png", true)]));
        AddPicture(form, "neu.png");
        form.RemovePicture(form.Pictures[2]);
        form.RemovePicture(form.Pictures[1]);
        form.RemovePicture(form.Pictures[0]);
        _service.RemovePhotoAsync("gone", Actor).ThrowsAsync(new InvalidOperationException("Dieses Bild gibt es nicht mehr."));
        await _service.DidNotReceiveWithAnyArgs().RemovePhotoAsync(default!, default!, default);

        Assert.Empty((await form.SaveAsync(_service, Actor))!);

        await _service.Received(1).RemovePhotoAsync("old", Actor);
        await _service.DidNotReceiveWithAnyArgs().AddPhotoAsync(default!, default!, default!, default!, default, default!, default);
        Assert.False(form.HasChanges);
    }

    [Fact]
    public void TheEleventhPicture_IsNotTaken()
    {
        var form = Fresh();
        for (var i = 0; i < IOperationEvidenceService.MaxPhotos; i++)
        {
            AddPicture(form, $"{i}.png");
        }

        Assert.False(form.HasRoom);
        Assert.False(form.AddPicture("zu viel.png", "image/png", [1], null));
        Assert.Equal(IOperationEvidenceService.MaxPhotos, form.Pictures.Count);
    }
}

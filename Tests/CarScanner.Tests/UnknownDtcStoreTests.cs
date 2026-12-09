using CarScanner.Api.Services;
using Microsoft.Data.Sqlite;

namespace CarScanner.Tests;

/// <summary>
/// The owner's list of trouble codes the catalog does not know. It keeps the code, the make, the model and how many
/// different phones met it. It never keeps a VIN, a name or a meaning, and nothing here touches the catalog.
/// </summary>
public sealed class UnknownDtcStoreTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), "gcar-unk-" + Guid.NewGuid().ToString("N") + ".db");
    private readonly UnknownDtcStore _store;

    private const string DeviceA = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string DeviceB = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private const string DeviceC = "cccccccccccccccccccccccccccccccc";

    public UnknownDtcStoreTests()
    {
        _store = new UnknownDtcStore($"Data Source={_file}");
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try { File.Delete(_file); } catch { }
    }

    private static UnknownDtcBatch Batch(params (string? Code, string? Make, string? Model)[] items) =>
        new("1.0", items.Select(i => new UnknownDtcItem(i.Code, i.Make, i.Model)).ToList());

    [Theory]
    [InlineData("P1E00", "P1E00")]
    [InlineData(" p169d ", "P169D")]
    [InlineData("u0100", "U0100")]
    [InlineData("P4000", null)]
    [InlineData("X0100", null)]
    [InlineData("P1E0", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void OnlyWellFormedCodes_AreKept(string? raw, string? expected)
    {
        Assert.Equal(expected, UnknownDtcStore.NormalizeCode(raw));
    }

    [Fact]
    public async Task ACodeWithMakeAndModel_IsStored_UpperCased()
    {
        var (accepted, rejected) = await _store.AddAsync(Batch(("p1e00", "Toyota", "Prius")), DeviceA, default);
        Assert.Equal((1, 0), (accepted, rejected));

        var row = Assert.Single(await _store.TopAsync(10, default));
        Assert.Equal("P1E00", row.Code);
        Assert.Equal("TOYOTA", row.Make);
        Assert.Equal("PRIUS", row.Model);
        Assert.Equal(1, row.Phones);
    }

    [Fact]
    public async Task OnePhoneSendingTheSameCodeTwice_StillCountsAsOnePhone()
    {
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius")), DeviceA, default);
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius")), DeviceA, default);

        Assert.Equal(1, Assert.Single(await _store.TopAsync(10, default)).Phones);
    }

    [Fact]
    public async Task DifferentPhones_AreCountedSeparately_AndTheMostMetCodeComesFirst()
    {
        await _store.AddAsync(Batch(("P169D", "Toyota", "Prius")), DeviceA, default);
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius"), ("P169D", "Toyota", "Prius")), DeviceB, default);
        await _store.AddAsync(Batch(("P169D", "Toyota", "Prius")), DeviceC, default);

        var rows = await _store.TopAsync(10, default);

        Assert.Equal(2, rows.Count);
        Assert.Equal("P169D", rows[0].Code);
        Assert.Equal(3, rows[0].Phones);
        Assert.Equal("P1E00", rows[1].Code);
        Assert.Equal(1, rows[1].Phones);
    }

    [Fact]
    public async Task TheSameCodeOnDifferentCars_IsKeptAsSeparateLines()
    {
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius"), ("P1E00", "Lexus", "CT200h")), DeviceA, default);

        Assert.Equal(2, (await _store.TopAsync(10, default)).Count);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Unknown")]
    [InlineData("WVWZZZ1JZXW000001")]
    public async Task ACodeWithoutAUsableMake_IsRejected(string? make)
    {
        var (accepted, rejected) = await _store.AddAsync(Batch(("P1E00", make, "Prius")), DeviceA, default);

        Assert.Equal((0, 1), (accepted, rejected));
        Assert.Empty(await _store.TopAsync(10, default));
    }

    [Fact]
    public async Task AModelThatLooksLikeAVin_IsRejected_SoNoVinIsEverKept()
    {
        var (accepted, rejected) = await _store.AddAsync(Batch(("P1E00", "Toyota", "WVWZZZ1JZXW000001")), DeviceA, default);

        Assert.Equal((0, 1), (accepted, rejected));
        Assert.Empty(await _store.TopAsync(10, default));
    }

    [Fact]
    public async Task AnUnknownModel_IsStoredAsNoModel()
    {
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Unknown")), DeviceA, default);

        Assert.Equal(string.Empty, Assert.Single(await _store.TopAsync(10, default)).Model);
    }

    [Fact]
    public async Task MalformedCodes_AreRejected_AndTheGoodOnesInTheSameBatchAreKept()
    {
        var (accepted, rejected) = await _store.AddAsync(
            Batch(("P1E00", "Toyota", "Prius"), ("hello", "Toyota", "Prius"), (null, "Toyota", "Prius"), ("P4000", "Toyota", "Prius")),
            DeviceA, default);

        Assert.Equal((1, 3), (accepted, rejected));
    }

    [Fact]
    public async Task AWithdrawnConsent_RemovesEverythingThatPhoneSent_AndOnlyThat()
    {
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius"), ("P169D", "Toyota", "Prius")), DeviceA, default);
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius")), DeviceB, default);

        Assert.Equal(2, await _store.DeleteBySourceAsync(DeviceA, default));

        var row = Assert.Single(await _store.TopAsync(10, default));
        Assert.Equal("P1E00", row.Code);
        Assert.Equal(1, row.Phones);
    }

    [Fact]
    public async Task TheOwnerCanDropAWholeLine_AfterAddingTheCodeToTheCatalog()
    {
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius"), ("P169D", "Toyota", "Prius")), DeviceA, default);
        await _store.AddAsync(Batch(("P1E00", "Toyota", "Prius")), DeviceB, default);

        Assert.Equal(2, await _store.DeleteLineAsync("p1e00", "toyota", "prius", default));

        Assert.Equal("P169D", Assert.Single(await _store.TopAsync(10, default)).Code);
    }

    [Fact]
    public async Task ABatchLongerThanTheLimit_IsOnlyAcceptedUpToTheLimit()
    {
        var items = Enumerable.Range(0, UnknownDtcStore.MaxCodesPerBatch + 10)
            .Select(i => ($"P1{i:X3}", (string?)"Toyota", (string?)"Prius")).ToArray();

        var (accepted, rejected) = await _store.AddAsync(Batch(items), DeviceA, default);

        Assert.Equal(UnknownDtcStore.MaxCodesPerBatch, accepted);
        Assert.Equal(10, rejected);
    }

    [Fact]
    public void TheDeviceHash_IsStable_ButNotTheEcuStoreHash()
    {
        Assert.Equal(UnknownDtcStore.SourceHash(DeviceA), UnknownDtcStore.SourceHash(DeviceA));
        Assert.NotEqual(UnknownDtcStore.SourceHash(DeviceA), UnknownDtcStore.SourceHash(DeviceB));
        Assert.NotEqual(EcuObservationStore.SourceHash(DeviceA), UnknownDtcStore.SourceHash(DeviceA));
        Assert.DoesNotContain(DeviceA, UnknownDtcStore.SourceHash(DeviceA));
    }
}

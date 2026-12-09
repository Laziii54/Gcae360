using CarScanner.Services.DataCollection;

namespace CarScanner.Tests;

/// <summary>
/// What the phone may tell the server about a code the catalog does not know: the code, the make and the model. These
/// tests pin the first line of defence: nothing doubtful (no VIN, no make-less code, no malformed code) leaves the phone.
/// </summary>
public sealed class UnknownCodePayloadTests
{
    [Theory]
    [InlineData("P1E00", "P1E00")]
    [InlineData(" p169d ", "P169D")]
    [InlineData("u0100", "U0100")]
    [InlineData("B3FFF", "B3FFF")]
    [InlineData("C0300", "C0300")]
    public void WellFormedCodes_AreNormalised(string raw, string expected)
    {
        Assert.Equal(expected, UnknownCodePayload.NormalizeCode(raw));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("P4000")]         // second digit is 0-3 in SAE J2012
    [InlineData("X0100")]         // not a system letter
    [InlineData("P01")]           // too short
    [InlineData("P01000")]        // too long
    [InlineData("P0G00")]         // not hex
    [InlineData("WVWZZZ1JZXW000001")]
    [InlineData("Hello world")]
    public void AnythingElse_IsNotACode(string? raw)
    {
        Assert.Null(UnknownCodePayload.NormalizeCode(raw));
    }

    [Fact]
    public void TheLine_CarriesCodeMakeAndModelOnly()
    {
        var items = UnknownCodePayload.Build(new[] { "P1E00" }, "Toyota", "Prius");

        var item = Assert.Single(items);
        Assert.Equal(new UnknownCodeItem("P1E00", "Toyota", "Prius"), item);
        Assert.Equal(3, typeof(UnknownCodeItem).GetProperties().Length);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Unknown")]
    [InlineData("N/A")]
    [InlineData("WVWZZZ1JZXW000001")]
    public void ACarWithoutAUsableMake_SendsNothing(string? make)
    {
        Assert.Empty(UnknownCodePayload.Build(new[] { "P1E00", "P169D" }, make, "Prius"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Unknown")]
    [InlineData("WVWZZZ1JZXW000001")]
    public void AModelThatIsMissingOrLooksLikeAVin_IsSentAsEmpty(string? model)
    {
        var item = Assert.Single(UnknownCodePayload.Build(new[] { "P1E00" }, "Toyota", model));

        Assert.Equal(string.Empty, item.Model);
    }

    [Fact]
    public void MalformedCodes_AreDropped_AndTheRestStillGoes()
    {
        var items = UnknownCodePayload.Build(new[] { "P1E00", "oops", null, "P4000", "u0100" }, "Toyota", "Prius");

        Assert.Equal(new[] { "P1E00", "U0100" }, items.Select(i => i.Code).ToArray());
    }

    [Fact]
    public void AScan_IsReportedOnce_NotAgainOnTheNextScan()
    {
        var sent = new HashSet<string>();

        Assert.Single(UnknownCodePayload.Build(new[] { "P1E00" }, "Toyota", "Prius", sent));
        Assert.Empty(UnknownCodePayload.Build(new[] { "P1E00" }, "toyota", "PRIUS", sent));

        // A different car with the same code is a different line.
        Assert.Single(UnknownCodePayload.Build(new[] { "P1E00" }, "Lexus", "CT200h", sent));
    }

    [Fact]
    public void ABatch_IsCapped()
    {
        var codes = Enumerable.Range(0, 100).Select(i => $"P1{i:X3}").ToList();

        var items = UnknownCodePayload.Build(codes, "Toyota", "Prius");

        Assert.Equal(UnknownCodePayload.MaxPerBatch, items.Count);
    }
}

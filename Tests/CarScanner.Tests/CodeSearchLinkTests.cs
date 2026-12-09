using CarScanner.Services;

namespace CarScanner.Tests;

/// <summary>
/// The magnifier chip on a code the catalog does not know opens a web search. The search is built from what the scan
/// read from the car, and a value the car did not report is never searched for ("Unknown" is not a car make).
/// </summary>
public sealed class CodeSearchLinkTests
{
    private const string Base = "https://www.google.com/search?q=";

    [Fact]
    public void MakeModelAndCode_AreSearchedTogether()
    {
        Assert.Equal(Base + "Toyota%20Prius%20P1E00%20DTC", CodeSearchLink.Build("Toyota", "Prius", "P1E00"));
    }

    [Fact]
    public void TheCode_IsUpperCased_AndTrimmed()
    {
        Assert.Equal(Base + "Toyota%20P169D%20DTC", CodeSearchLink.Build("Toyota", null, " p169d "));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Unknown")]
    [InlineData("unknown")]
    [InlineData("N/A")]
    public void AMakeTheCarDidNotReport_IsLeftOut(string? make)
    {
        Assert.Equal(Base + "Prius%20P1E00%20DTC", CodeSearchLink.Build(make, "Prius", "P1E00"));
    }

    [Fact]
    public void AModelThatAlreadyStartsWithTheMake_DoesNotRepeatIt()
    {
        Assert.Equal(Base + "Toyota%20Prius%20P1E00%20DTC", CodeSearchLink.Build("Toyota", "Toyota Prius", "P1E00"));
    }

    [Fact]
    public void WithNoMakeAndNoModel_OnlyTheCodeIsSearched()
    {
        Assert.Equal(Base + "U0100%20DTC", CodeSearchLink.Build("Unknown", "Unknown", "U0100"));
    }

    [Fact]
    public void SpecialCharacters_AreEscaped_SoTheyCannotBreakOutOfTheQuery()
    {
        var url = CodeSearchLink.Build("A&B", "x=y#z", "P0000");

        Assert.StartsWith(Base, url);
        var query = url[Base.Length..];
        Assert.DoesNotContain('&', query);
        Assert.DoesNotContain('#', query);
        Assert.DoesNotContain('=', query);
        Assert.DoesNotContain(' ', query);
    }
}

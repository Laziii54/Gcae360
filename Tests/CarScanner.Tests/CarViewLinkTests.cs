using CarScanner.Services;

namespace CarScanner.Tests;

/// <summary>
/// The app hands a DTC to the 3D viewer; the fuel type must travel with it or a
/// diesel owner sees a petrol engine bay. These tests pin the mapping and the
/// "unknown stays unknown" rule (the page then says type not specified).
/// </summary>
public sealed class CarViewLinkTests
{
    [Theory]
    [InlineData("Diesel", "diesel")]
    [InlineData("diesel", "diesel")]
    [InlineData("Electric", "ev")]
    [InlineData("EV", "ev")]
    [InlineData("Plug-in Hybrid", "phev")]
    [InlineData("Plug-in hybrid electric", "phev")]
    [InlineData("Hybrid", "hybrid")]
    [InlineData("Petrol", "petrol")]
    [InlineData("Gasoline", "petrol")]
    [InlineData("CNG", "cng")]
    [InlineData("Natural Gas", "cng")]
    [InlineData("LPG", "lpg")]
    [InlineData("Autogas", "lpg")]
    [InlineData("Unknown", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void FuelType_MapsToTheViewerCode(string? fuel, string? expected)
    {
        Assert.Equal(expected, CarViewLink.MapFuel(fuel));
    }

    [Fact]
    public void Link_CarriesTheCodeAndTheFuel()
    {
        var url = CarViewLink.Build("P0171", "Diesel");

        Assert.Equal("https://obd360.ge/carview-next/?code=P0171&fuel=diesel", url);
    }

    [Fact]
    public void AnUnknownFuel_IsLeftOut_InsteadOfGuessing()
    {
        var url = CarViewLink.Build("P0171", "Unknown");

        Assert.Equal("https://obd360.ge/carview-next/?code=P0171", url);
    }

    [Fact]
    public void TheCodeIsUrlEncoded()
    {
        var url = CarViewLink.Build("P 0171", "petrol");

        Assert.Contains("code=P%200171", url);
    }

    [Fact]
    public void ABodyType_IsPassedLowerCased()
    {
        var url = CarViewLink.Build("P0171", "Diesel", "SUV");

        Assert.Contains("body=suv", url);
    }
}

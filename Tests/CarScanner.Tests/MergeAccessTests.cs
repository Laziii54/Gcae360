using CarScanner.Api.Services;

namespace CarScanner.Tests;

/// <summary>How two owners' access (an OBD360 account and an accountless App Store purchase) is combined.</summary>
public sealed class MergeAccessTests
{
    [Fact]
    public void AnOpenEndedPlan_StaysOpenEnded_WhenTheOtherOwnerHasADatedOne()
    {
        var openEnded = new AccessInfo(true, false, "obd", null, null);
        var dated = new AccessInfo(true, false, "obd", DateTimeOffset.UtcNow.AddDays(10), null);

        Assert.Null(EntitlementStore.MergeAccess(openEnded, dated).ObdExpiresAt);
        Assert.Null(EntitlementStore.MergeAccess(dated, openEnded).ObdExpiresAt);
    }

    [Fact]
    public void AnOwnerWithoutThePlan_DoesNotChangeTheOtherOwnersEndDate()
    {
        var end = DateTimeOffset.UtcNow.AddDays(10);
        var has = new AccessInfo(true, false, "obd", end, null);

        var merged = EntitlementStore.MergeAccess(AccessInfo.None, has);

        Assert.True(merged.HasObd);
        Assert.False(merged.HasVin);
        Assert.Equal("obd", merged.Tier);
        Assert.Equal(end, merged.ObdExpiresAt);
        Assert.Null(merged.VinExpiresAt);
    }

    [Fact]
    public void TwoDatedPlans_TakeTheLaterEnd()
    {
        var sooner = DateTimeOffset.UtcNow.AddDays(3);
        var later = DateTimeOffset.UtcNow.AddDays(30);

        var merged = EntitlementStore.MergeAccess(
            new AccessInfo(false, true, "vin", null, sooner),
            new AccessInfo(false, true, "vin", null, later));

        Assert.Equal(later, merged.VinExpiresAt);
        Assert.Equal("vin", merged.Tier);
    }
}

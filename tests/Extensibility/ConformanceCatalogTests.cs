namespace ArturRios.Billing.Testing.Tests.Extensibility;

[Trait("Category", "Unit")]
public class ConformanceCatalogTests
{
    [Fact]
    public void GivenTheDefaultCatalog_WhenItsCodesAreRead_ThenTheyAreTheKitCodes()
    {
        // When
        var catalog = ConformanceCatalog.Default;

        // Then
        Assert.Equal("kit-plan", catalog.PlanCode);
        Assert.Equal("kit-product", catalog.ProductCode);
        Assert.Equal("kit-coupon", catalog.CouponCode);
    }

    [Fact]
    public void GivenTheDefaultCatalog_WhenThePlansCyclesAreRead_ThenItHasAMonthlyAndAYearlyCycle()
    {
        // When
        var cycles = ConformanceCatalog.Default.PlanCycles;

        // Then
        Assert.Equal([BillingCycles.Monthly, BillingCycles.Yearly], cycles);
    }

    [Fact]
    public void GivenTheDefaultCatalog_WhenItsCodesAreRead_ThenEachIsAlreadyInTheLowercaseFormTheCoreMapsUse()
    {
        // When
        var catalog = ConformanceCatalog.Default;

        // Then
        foreach (var code in new[] { catalog.PlanCode, catalog.ProductCode, catalog.CouponCode })
        {
            Assert.Equal(code.ToLowerInvariant(), code);
        }
    }

    [Fact]
    public void GivenTheDefaultCatalog_WhenItIsReadTwice_ThenItIsTheSameCatalog()
    {
        // When / Then
        Assert.Same(ConformanceCatalog.Default, ConformanceCatalog.Default);
    }
}

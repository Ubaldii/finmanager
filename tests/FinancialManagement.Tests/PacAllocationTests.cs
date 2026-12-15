using FinancialManagement.Services;

namespace FinancialManagement.Tests;

public class PacAllocationTests
{
    [Fact]
    public void EmptyPortfolio_FollowsTargets()
    {
        var weights = PacAllocation.Weights([0m, 0m], [0.7m, 0.3m], tranche: 100m);

        Assert.Equal([70m, 30m], weights);
    }

    [Fact]
    public void OverweightEtf_GetsNothing()
    {
        // Portafoglio 1000: A 800 (obiettivo 50%), B 200 (obiettivo 50%). Dopo 200 € il totale è 1200:
        // ad A non manca niente, a B mancano 400 → tutta la tranche a B.
        var weights = PacAllocation.Weights([800m, 200m], [0.5m, 0.5m], tranche: 200m);

        Assert.Equal([0m, 100m], weights);
    }

    [Fact]
    public void Weights_AreProportionalToGap()
    {
        // Totale dopo il versamento 1000: a A mancano 300 (obiettivo 500), a B 100 (obiettivo 500).
        var weights = PacAllocation.Weights([200m, 400m], [0.5m, 0.5m], tranche: 400m);

        Assert.Equal([75m, 25m], weights);
    }

    [Fact]
    public void Weights_AlwaysSumTo100_EvenWithRounding()
    {
        var weights = PacAllocation.Weights([0m, 0m, 0m], [1m / 3, 1m / 3, 1m / 3], tranche: 100m);

        Assert.Equal(100m, weights.Sum());
        Assert.All(weights, w => Assert.InRange(w, 33.3m, 33.4m));
    }

    [Fact]
    public void NothingMissing_GivesAllZeros()
    {
        var weights = PacAllocation.Weights([500m, 500m], [0.5m, 0.5m], tranche: 0m);

        Assert.All(weights, w => Assert.Equal(0m, w));
    }
}

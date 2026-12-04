namespace QueueSimulator.Tests;

/// <summary>Gamma with a decimal k: simulated with a whole k and θ changed so the mean k × θ stays the same.</summary>
public class GammaDecimalShapeTests
{
    [Theory]
    [InlineData(3.21, 0.63, 3, 0.6741)]   // 3.21 × 0.63 = 2.0223 = 3 × 0.6741
    [InlineData(2.5, 2.0, 3, 5.0 / 3)]    // 2.5 rounds up to 3
    [InlineData(0.3, 1.0, 1, 0.3)]        // k never goes below 1
    [InlineData(4.0, 1.5, 4, 1.5)]        // a whole k is unchanged
    public void DecimalKeepsTheMean(double k, double theta, int wholeK, double newTheta)
    {
        var gamma = SimulationEngine.GammaForSimulation(k, theta);
        Assert.Equal(wholeK, gamma.K);
        Assert.Equal(newTheta, gamma.Theta, 10);
        Assert.Equal(k * theta, gamma.K * gamma.Theta, 10);
    }

    private static SimulationRequest Mg3(double k, double theta)
    {
        return new SimulationRequest
        {
            Model = QueueModel.MG1, Servers = 3, CustomerMode = CustomerCountMode.Fixed, Customers = 1000, RoundTimes = false, RandomSeed = 4,
            Arrival = new SimulationProcessDto { Distribution = DistributionKind.Exponential, Mean = 1 },
            Service = new SimulationProcessDto { Distribution = DistributionKind.Gamma, Shape = k, Scale = theta }
        };
    }

    [Fact]
    public void SimulatorUsesWholeKAndNewTheta()
    {
        SimulationResponse r = new SimulationEngine().Run(Mg3(3.21, 0.63));
        Assert.Empty(r.Issues);

        // Every service time is −0.6741 × ln(R₁ × R₂ × R₃): three random numbers each.
        foreach (SimulationRow row in r.Rows)
        {
            Assert.Equal(3, row.ServiceR.Count);
            double product = row.ServiceR[0] * row.ServiceR[1] * row.ServiceR[2];
            Assert.Equal(-0.6741 * Math.Log(product), row.Service, 9);
        }

        // The average service time is close to the mean 2.0223.
        Assert.InRange(r.Summary!.AverageService, 2.0223 * 0.93, 2.0223 * 1.07);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(60)]
    public void ShapeOutOfRangeIsReported(double k)
    {
        SimulationResponse r = new SimulationEngine().Run(Mg3(k, 0.63));
        Assert.Contains(r.Issues, issue => issue.Path == "service.shape");
    }
}

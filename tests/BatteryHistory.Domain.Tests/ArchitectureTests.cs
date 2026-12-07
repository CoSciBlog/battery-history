using System.Reflection;

namespace BatteryHistory.Domain.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void DomainDoesNotReferenceOtherProjectModules()
    {
        var domain = Assembly.Load("BatteryHistory.Domain");
        Assert.DoesNotContain(domain.GetReferencedAssemblies(), reference =>
            reference.Name?.StartsWith("BatteryHistory.", StringComparison.Ordinal) == true);
    }
}

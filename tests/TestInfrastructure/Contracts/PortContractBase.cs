using Xunit;

namespace TestInfrastructure.Contracts;

/// Base class for Port contract test suites. A contract test suite is an abstract
/// xUnit class whose `[Fact]` methods are inherited by every adapter that implements
/// the port — both the production adapter (EF / Redis / MinIO …) and the in-memory
/// fake. xUnit discovers the inherited facts on each concrete subclass, so both
/// implementations run through the SAME assertions.
///
/// The win: if `InMemoryOrderRepository` quietly drifts from `EfOrderRepository`
/// behaviour (e.g. one persists Money currency, the other drops it), the contract
/// catches it. Tests passing on the fake but not on the real adapter is the
/// canonical "tests are green but prod is on fire" failure mode.
///
/// Concrete subclasses opt into Docker-only execution by overriding
/// `RequiresDocker` and `Reason`. Each `[Fact]` calls `EnsureRunnable()` first
/// so subclasses can declaratively skip without re-decorating every test.
public abstract class PortContractBase
{
    protected virtual bool RequiresDocker => false;

    protected void EnsureRunnable()
    {
        if (RequiresDocker && !Docker.DockerProbe.IsAvailable)
            Assert.Skip(Docker.DockerProbe.SkipReason);
    }
}

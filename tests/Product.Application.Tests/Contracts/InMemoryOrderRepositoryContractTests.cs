using Product.Domain.Ports.Outbound;
using TestInfrastructure.Contracts;
using TestInfrastructure.Fakes.Products;

namespace Product.Application.Tests.Contracts;

/// Runs the IOrderWriteRepository consumer contract against the in-memory fake.
/// The same suite runs against EfOrderRepository in Product.Infrastructure.Tests —
/// if InMemoryOrderRepository's behaviour drifts from the EF adapter, one of
/// the suites goes red.
public sealed class InMemoryOrderRepositoryContractTests : OrderWriteRepositoryContract
{
    protected override Task<IOrderWriteRepository> CreateRepositoryAsync()
        => Task.FromResult<IOrderWriteRepository>(new InMemoryOrderRepository());
}

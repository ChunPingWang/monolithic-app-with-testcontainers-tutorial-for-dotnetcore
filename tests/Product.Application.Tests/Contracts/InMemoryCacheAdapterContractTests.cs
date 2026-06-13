using Product.Domain.Ports.Outbound;
using TestInfrastructure.Contracts;
using TestInfrastructure.Fakes.Products;

namespace Product.Application.Tests.Contracts;

/// Runs the ICachePort consumer contract against the in-memory fake.
public sealed class InMemoryCacheAdapterContractTests : CachePortContract
{
    protected override Task<ICachePort> CreateCacheAsync()
        => Task.FromResult<ICachePort>(new InMemoryCacheAdapter());
}

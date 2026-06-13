using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

public class SharedKernelTests
{
    [Fact]
    public void SharedKernel_Domain_must_not_reference_EFCore_MediatR_AspNetCore()
    {
        var result = Types.InAssembly(ModuleAssemblies.SharedKernelDomain)
            .Should()
            .NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "SharedKernel.Domain must remain pure. Offending: "
            + (result.FailingTypeNames is null ? "(none)" : string.Join(", ", result.FailingTypeNames)));
    }

    [Fact]
    public void SharedKernel_Contracts_may_reference_MediatR_but_not_EFCore_AspNetCore()
    {
        var result = Types.InAssembly(ModuleAssemblies.SharedKernelContracts)
            .Should()
            .NotHaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "Microsoft.AspNetCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(
            "SharedKernel.Contracts must not depend on EF Core or ASP.NET Core. Offending: "
            + (result.FailingTypeNames is null ? "(none)" : string.Join(", ", result.FailingTypeNames)));
    }
}

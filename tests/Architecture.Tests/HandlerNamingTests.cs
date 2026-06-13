using FluentAssertions;
using NetArchTest.Rules;

namespace Architecture.Tests;

/// All concrete MediatR handlers in the Application layer must follow naming conventions
/// so test, log, and BDD reports stay grep-able.
public class HandlerNamingTests
{
    [Theory]
    [InlineData("Product")]
    [InlineData("Payment")]
    [InlineData("Inventory")]
    public void Classes_implementing_IRequestHandler_must_end_with_Handler(string module)
    {
        var application = module switch
        {
            "Product" => ModuleAssemblies.ProductApplication,
            "Payment" => ModuleAssemblies.PaymentApplication,
            "Inventory" => ModuleAssemblies.InventoryApplication,
            _ => throw new ArgumentOutOfRangeException(nameof(module)),
        };

        var handlers = application.GetTypes()
            .Where(t => t.IsClass && !t.IsAbstract && t.GetInterfaces()
                .Any(i => i.IsGenericType &&
                          (i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<,>) ||
                           i.GetGenericTypeDefinition() == typeof(MediatR.IRequestHandler<>) ||
                           i.GetGenericTypeDefinition() == typeof(MediatR.INotificationHandler<>))))
            .ToList();

        handlers.Should().NotBeEmpty($"{module}.Application must declare at least one handler.");

        foreach (var handler in handlers)
            handler.Name.Should().EndWith("Handler",
                $"{handler.FullName} implements a MediatR handler but is not named *Handler.");
    }
}

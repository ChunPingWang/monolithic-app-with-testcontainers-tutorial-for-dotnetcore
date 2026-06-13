using ECommerce.WebApi.Endpoints;
using FluentValidation;
using Infrastructure.Web.Auth;
using Inventory.Module;
using MediatR;
using Payment.Module;
using Product.Module;
using SharedKernel.Contracts.Behaviors;

var builder = WebApplication.CreateBuilder(args);

// ────── Module registration ───────────────────────────────
builder.Services.AddProductModule(builder.Configuration);
builder.Services.AddPaymentModule(builder.Configuration);
builder.Services.AddInventoryModule(builder.Configuration);

// ────── MediatR pipeline (scans all module Application assemblies) ──
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssemblies(
        Product.Application.AssemblyMarker.Assembly,
        Payment.Application.AssemblyMarker.Assembly,
        Inventory.Application.AssemblyMarker.Assembly);

    cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
    cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
});

// ────── Auth ──────────────────────────────────────────────
builder.Services.AddKeycloakAuth(builder.Configuration);

// ────── Web infrastructure ────────────────────────────────
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/", () => Results.Ok(new
{
    name = "ECommerceMonolith",
    modules = new[] { "Product", "Payment", "Inventory" },
}));

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapProductEndpoints();
app.MapOrderEndpoints();

app.Run();

public partial class Program;

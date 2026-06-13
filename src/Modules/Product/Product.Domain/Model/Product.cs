using SharedKernel.Domain.Exceptions;
using SharedKernel.Domain.ValueObjects;

namespace Product.Domain.Model;

public sealed class Product
{
    public ProductId Id { get; private set; }
    public string Sku { get; private set; } = null!;
    public string Name { get; private set; } = null!;
    public string Description { get; private set; } = string.Empty;
    public Money Price { get; private set; } = null!;
    public string? ImageObjectKey { get; private set; }

    private Product() { }

    public static Product Create(string sku, string name, string description, Money price)
    {
        if (string.IsNullOrWhiteSpace(sku))
            throw new DomainException("SKU is required.");
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("Name is required.");
        if (price.Amount <= 0)
            throw new DomainException("Price must be positive.");

        return new Product
        {
            Id = ProductId.New(),
            Sku = sku,
            Name = name,
            Description = description ?? string.Empty,
            Price = price,
        };
    }

    public void AttachImage(string objectKey)
    {
        if (string.IsNullOrWhiteSpace(objectKey))
            throw new DomainException("Image object key cannot be empty.");
        ImageObjectKey = objectKey;
    }

    public void Reprice(Money newPrice)
    {
        if (newPrice.Amount <= 0)
            throw new DomainException("Price must be positive.");
        Price = newPrice;
    }
}

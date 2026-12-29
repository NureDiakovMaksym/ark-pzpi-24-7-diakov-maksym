namespace CodeConventions.PresentationExamples;

public sealed class Order
{
    public decimal Subtotal { get; init; }
    public bool IsPaid { get; init; }
}

public sealed class Customer
{
    public string Name { get; init; } = "";
}

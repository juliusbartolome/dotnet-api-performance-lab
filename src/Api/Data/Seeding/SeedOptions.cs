namespace DotNetApiPerformanceLab.Api.Data.Seeding;

public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public bool Enabled { get; init; }
    public int Customers { get; init; } = 50000;
    public int Orders { get; init; } = 200000;
    public int OrderItemsPerOrder { get; init; } = 4;
}

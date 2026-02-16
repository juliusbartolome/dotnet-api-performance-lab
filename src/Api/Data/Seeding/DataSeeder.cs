using DotNetApiPerformanceLab.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace DotNetApiPerformanceLab.Api.Data.Seeding;

public sealed class DataSeeder(
    AppDbContext dbContext,
    IOptions<SeedOptions> options,
    ILogger<DataSeeder> logger)
{
    public async Task SeedIfEmptyAsync(CancellationToken cancellationToken)
    {
        if (await dbContext.Customers.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Seed skipped: data already exists.");
            return;
        }

        await SeedAsync(options.Value, cancellationToken);
    }

    public async Task SeedAsync(SeedOptions seedOptions, CancellationToken cancellationToken)
    {
        var customers = Math.Max(1, seedOptions.Customers);
        var orders = Math.Max(1, seedOptions.Orders);
        var orderItemsPerOrder = Math.Clamp(seedOptions.OrderItemsPerOrder, 1, 20);

        logger.LogInformation(
            "Starting deterministic seed Customers={Customers}, Orders={Orders}, OrderItemsPerOrder={OrderItemsPerOrder}",
            customers,
            orders,
            orderItemsPerOrder);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync("DELETE FROM [OrderItems]", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("DELETE FROM [Orders]", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("DELETE FROM [Customers]", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('[OrderItems]', RESEED, 0)", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('[Orders]', RESEED, 0)", cancellationToken);
        await dbContext.Database.ExecuteSqlRawAsync("DBCC CHECKIDENT ('[Customers]', RESEED, 0)", cancellationToken);

        var customersSql = $"""
            ;WITH nums AS (
                SELECT TOP ({customers}) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
                FROM sys.all_objects a CROSS JOIN sys.all_objects b
            )
            INSERT INTO [Customers] ([Name], [Email], [Region])
            SELECT
                CONCAT('Customer ', RIGHT('000000' + CAST(n AS VARCHAR(6)), 6)),
                CONCAT('customer', n, '@example.com'),
                CHOOSE(((n - 1) % 5) + 1, 'NA', 'EU', 'APAC', 'LATAM', 'MEA')
            FROM nums;
            """;
        await dbContext.Database.ExecuteSqlRawAsync(customersSql, cancellationToken);

        var ordersSql = $"""
            ;WITH nums AS (
                SELECT TOP ({orders}) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
                FROM sys.all_objects a CROSS JOIN sys.all_objects b
            )
            INSERT INTO [Orders] ([CustomerId], [Status], [CreatedAt], [TotalAmount])
            SELECT
                ((n - 1) % {customers}) + 1,
                CHOOSE(((n - 1) % 5) + 1, 'Pending', 'Processing', 'Paid', 'Shipped', 'Cancelled'),
                DATEADD(MINUTE, n, '2024-01-01T00:00:00Z'),
                CAST(0 AS DECIMAL(18,2))
            FROM nums;
            """;
        await dbContext.Database.ExecuteSqlRawAsync(ordersSql, cancellationToken);

        var orderItemsSql = $"""
            INSERT INTO [OrderItems] ([OrderId], [ProductSku], [Quantity], [UnitPrice])
            SELECT
                o.[Id],
                CONCAT('SKU-', RIGHT('00000' + CAST(v.[n] AS VARCHAR(5)), 5), '-', RIGHT('0000' + CAST((o.[Id] + v.[n]) % 1000 AS VARCHAR(4)), 4)),
                ((o.[Id] + v.[n]) % 5) + 1,
                CAST((((o.[Id] + v.[n]) % 30) + 1) * 1.70 AS DECIMAL(18,2))
            FROM [Orders] o
            CROSS APPLY (
                SELECT TOP ({orderItemsPerOrder}) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS [n]
                FROM sys.all_objects
            ) v;
            """;
        await dbContext.Database.ExecuteSqlRawAsync(orderItemsSql, cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            """
            UPDATE o
            SET o.[TotalAmount] = totals.[TotalAmount]
            FROM [Orders] o
            INNER JOIN (
                SELECT [OrderId], SUM([Quantity] * [UnitPrice]) AS [TotalAmount]
                FROM [OrderItems]
                GROUP BY [OrderId]
            ) totals ON totals.[OrderId] = o.[Id];
            """,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Seed completed. Customers={Customers}, Orders={Orders}, OrderItems={OrderItems}",
            customers,
            orders,
            orders * orderItemsPerOrder);
    }
}

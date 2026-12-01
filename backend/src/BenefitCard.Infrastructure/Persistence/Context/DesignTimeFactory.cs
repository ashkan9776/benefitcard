using BenefitCard.Infrastructure.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BenefitCard.Infrastructure.Persistence.Context;

/// <summary>Used only by `dotnet ef` tooling. The connection string is irrelevant for generating migrations.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer(Environment.GetEnvironmentVariable("ConnectionStrings__Default") ?? "Server=localhost;Database=BenefitCard;Trusted_Connection=True;TrustServerCertificate=True")
            .Options;
        return new AppDbContext(options, new DataScope(), TimeProvider.System);
    }
}

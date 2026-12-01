using System.Security.Cryptography;
using BenefitCard.Application.Interfaces;
using BenefitCard.Domain.Enums;

namespace BenefitCard.Infrastructure.ExternalServices;

public sealed class IntegrationOptions
{
    public const string Section = "Integrations";
    /// <summary>"None" (default) or "Simulated" (development only). Real adapters: see docs/INTEGRATIONS.md.</summary>
    public string TransactionProvider { get; set; } = "None";
    public string BalanceProvider { get; set; } = "None";
    public string CardIssuer { get; set; } = "None";
}

public sealed class NoTransactionProvider : ITransactionProvider
{
    public string Name => "none";
    public bool IsConfigured => false;
    public bool IsSimulated => false;
    public Task<IReadOnlyList<ExternalTransaction>> FetchSinceAsync(DateTimeOffset since, IReadOnlyCollection<string> activeSerials, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ExternalTransaction>>([]);
}

public sealed class NoBalanceProvider : IBalanceProvider
{
    public string Name => "none";
    public bool IsConfigured => false;
    public bool IsSimulated => false;
    public Task<IReadOnlyList<ExternalBalance>> GetBalancesAsync(IReadOnlyCollection<string> serials, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ExternalBalance>>([]);
}

public sealed class NoCardIssuer : ICardIssuerProvider
{
    public string Name => "none";
    public bool IsConfigured => false;
    public Task<IssuedCardNumber?> IssueAsync(string serial, CancellationToken ct = default) => Task.FromResult<IssuedCardNumber?>(null);
}

/// <summary>
/// DEVELOPMENT ONLY. Generates random purchases/balances flagged IsSimulated=true and Source="simulated", which the UI
/// labels as non-real. Startup refuses these adapters in Production.
/// </summary>
public sealed class SimulatedTransactionProvider(TimeProvider clock) : ITransactionProvider
{
    private static readonly string[] Merchants = ["فروشگاه افق کوروش", "هایپرمی", "شهروند", "رفاه", "داروخانه شبانه‌روزی", "جانبو"];
    public string Name => "simulated";
    public bool IsConfigured => true;
    public bool IsSimulated => true;

    public Task<IReadOnlyList<ExternalTransaction>> FetchSinceAsync(DateTimeOffset since, IReadOnlyCollection<string> activeSerials, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var list = activeSerials.Where(_ => RandomNumberGenerator.GetInt32(0, 4) == 0).Select(serial => new ExternalTransaction(
            serial, $"SIM-{Guid.NewGuid():N}"[..20], RandomNumberGenerator.GetInt32(5, 300) * 10_000m, TransactionType.Purchase, TransactionStatus.Completed,
            now.AddMinutes(-RandomNumberGenerator.GetInt32(1, 60)), Merchants[RandomNumberGenerator.GetInt32(0, Merchants.Length)])).ToList();
        return Task.FromResult<IReadOnlyList<ExternalTransaction>>(list);
    }
}

public sealed class SimulatedBalanceProvider(TimeProvider clock) : IBalanceProvider
{
    public string Name => "simulated";
    public bool IsConfigured => true;
    public bool IsSimulated => true;
    public Task<IReadOnlyList<ExternalBalance>> GetBalancesAsync(IReadOnlyCollection<string> serials, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<ExternalBalance>>(serials.Select(s => new ExternalBalance(s, RandomNumberGenerator.GetInt32(0, 500) * 100_000m, clock.GetUtcNow())).ToList());
}

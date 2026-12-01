using BenefitCard.Domain.Enums;

namespace BenefitCard.Application.Interfaces;

public interface IAuditLogger
{
    /// <summary>Adds an audit row to the current unit of work — committed atomically with the business change.</summary>
    void Add(string action, string? entityType = null, object? entityId = null, Guid? companyId = null,
        object? oldValues = null, object? newValues = null, AuditResult result = AuditResult.Success, string? details = null);

    /// <summary>Writes immediately in an independent unit of work (failures, denials, login attempts) so it survives rollbacks.</summary>
    Task WriteNowAsync(string action, string? entityType = null, object? entityId = null, Guid? companyId = null,
        object? oldValues = null, object? newValues = null, AuditResult result = AuditResult.Success, string? details = null,
        Guid? actorUserIdOverride = null, CancellationToken ct = default);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);
public sealed record IssuedRefreshToken(string RawToken, string Hash, DateTimeOffset ExpiresAt);

public interface ITokenService
{
    AccessToken CreateAccessToken(Guid userId, Guid sessionId);
    IssuedRefreshToken CreateRefreshToken();
    string HashRefreshToken(string rawToken);
    TimeSpan SessionLifetime { get; }
}

/// <summary>Keyed HMAC for secrets that must be compared but never stored (OTP codes, issuer PANs).</summary>
public interface ISecretHasher
{
    string Hash(string value);
    bool Verify(string value, string hash);
}

public sealed record SmsSendResult(bool Accepted, string? ProviderMessageId, string? Error);
public sealed record SmsDeliveryStatus(string ProviderMessageId, SmsStatus Status, DateTimeOffset? DeliveredAt);

/// <summary>SMS gateway port. Implementations: Mock (dev), and a production provider configured per deployment.</summary>
public interface ISmsProvider
{
    string Name { get; }
    bool IsMock { get; }
    Task<SmsSendResult> SendAsync(string mobile, string text, CancellationToken ct = default);
    Task<IReadOnlyList<SmsDeliveryStatus>> GetDeliveryStatusAsync(IReadOnlyList<string> providerMessageIds, CancellationToken ct = default);
}

public sealed record ExternalTransaction(
    string CardSerial, string ReferenceNumber, decimal Amount, TransactionType Type, TransactionStatus Status,
    DateTimeOffset TransactionDate, string? MerchantName);

/// <summary>Source of card transactions owned by an external card/payment system.</summary>
public interface ITransactionProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    bool IsSimulated { get; }
    Task<IReadOnlyList<ExternalTransaction>> FetchSinceAsync(DateTimeOffset since, IReadOnlyCollection<string> activeSerials, CancellationToken ct = default);
}

public sealed record ExternalBalance(string CardSerial, decimal Balance, DateTimeOffset AsOf);

/// <summary>Source of card balances when balances are owned by an external system.</summary>
public interface IBalanceProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    bool IsSimulated { get; }
    Task<IReadOnlyList<ExternalBalance>> GetBalancesAsync(IReadOnlyCollection<string> serials, CancellationToken ct = default);
}

public sealed record IssuedCardNumber(string Masked, string Pan);

/// <summary>Physical/virtual card issuance (PAN binding). No production adapter exists yet — see docs/INTEGRATIONS.md.</summary>
public interface ICardIssuerProvider
{
    string Name { get; }
    bool IsConfigured { get; }
    Task<IssuedCardNumber?> IssueAsync(string serial, CancellationToken ct = default);
}

public interface IBackgroundJobScheduler
{
    void Enqueue<TJob>(System.Linq.Expressions.Expression<Func<TJob, Task>> call) where TJob : class;
}

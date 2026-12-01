using BenefitCard.Domain.Enums;

namespace BenefitCard.Contracts.Transactions;

public class TransactionListQuery : PageQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public Guid? CompanyId { get; set; }
    public Guid? UserId { get; set; }
    public Guid? CardId { get; set; }
    public TransactionType? Type { get; set; }
    public TransactionStatus? Status { get; set; }
    public decimal? MinAmount { get; set; }
    public decimal? MaxAmount { get; set; }
}

public sealed record TransactionDto(
    Guid Id, Guid CardId, string CardSerialMasked, Guid? CompanyId, string? CompanyName, Guid? UserId, string? UserFullName,
    decimal Amount, TransactionType TransactionType, TransactionStatus Status, DateTimeOffset TransactionDate,
    string? MerchantName, string ReferenceNumber, string Source, bool IsSimulated, Guid? CorrectsTransactionId, DateTimeOffset CreatedAt);

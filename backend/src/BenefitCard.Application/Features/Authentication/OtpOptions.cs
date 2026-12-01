namespace BenefitCard.Application.Features.Authentication;

public sealed class OtpOptions
{
    public const string Section = "Otp";
    public int CodeLength { get; set; } = 6;
    public int ExpirySeconds { get; set; } = 120;
    public int ResendCooldownSeconds { get; set; } = 60;
    public int MaxAttempts { get; set; } = 5;
    public int MaxPerMobilePerHour { get; set; } = 5;
    public int MaxPerIpPerHour { get; set; } = 30;
    /// <summary>Failed verifications per mobile per hour (across OTPs) before verification is blocked.</summary>
    public int MaxFailedVerificationsPerHour { get; set; } = 10;
}

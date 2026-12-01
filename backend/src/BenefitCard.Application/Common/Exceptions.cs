using BenefitCard.Contracts;

namespace BenefitCard.Application.Common;

/// <summary>Base for expected, client-facing errors. Message is safe to show to end users (Persian).</summary>
public abstract class AppException(int statusCode, string code, string message, IReadOnlyList<ApiErrorDetail>? details = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public string Code { get; } = code;
    public IReadOnlyList<ApiErrorDetail> Details { get; } = details ?? [];
}

public sealed class NotFoundException(string entity, object? id = null)
    : AppException(404, "NOT_FOUND", "مورد درخواستی یافت نشد.", id is null ? null : [new ApiErrorDetail(entity, "not found")]);

public sealed class ForbiddenException(string message = "شما به این بخش دسترسی ندارید.") : AppException(403, "FORBIDDEN", message);

public sealed class UnauthorizedAppException(string code = "UNAUTHORIZED", string message = "لطفاً دوباره وارد شوید.") : AppException(401, code, message);

public sealed class ConflictException(string code, string message, IReadOnlyList<ApiErrorDetail>? details = null) : AppException(409, code, message, details);

public sealed class AppValidationException(IReadOnlyList<ApiErrorDetail> details, string message = "اطلاعات ارسال‌شده معتبر نیست.")
    : AppException(400, "VALIDATION_ERROR", message, details)
{
    public AppValidationException(string field, string message) : this([new ApiErrorDetail(field, message)], message) { }
}

public sealed class RateLimitedException(int retryAfterSeconds, string message = "تعداد درخواست‌ها بیش از حد مجاز است. لطفاً کمی بعد تلاش کنید.")
    : AppException(429, "RATE_LIMITED", message)
{
    public int RetryAfterSeconds { get; } = retryAfterSeconds;
}

/// <summary>OTP / login failures. Deliberately generic to avoid account enumeration.</summary>
public sealed class AuthFailedException(string code = "INVALID_OTP", string message = "کد تأیید نامعتبر یا منقضی شده است.") : AppException(400, code, message);

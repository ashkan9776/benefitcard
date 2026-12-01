using BenefitCard.Application.Common;
using BenefitCard.Contracts;
using BenefitCard.Domain.Exceptions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BenefitCard.Api.Middleware;

/// <summary>Maps every exception to the standard error envelope. Internal details are never returned outside Development.</summary>
public sealed class ErrorHandlingMiddleware(RequestDelegate next, ILogger<ErrorHandlingMiddleware> logger, IHostEnvironment env)
{
    public async Task InvokeAsync(HttpContext http)
    {
        try
        {
            await next(http);
        }
        catch (Exception ex) when (!http.Response.HasStarted)
        {
            var (status, body) = Map(ex, http);
            if (status >= 500) logger.LogError(ex, "Unhandled exception for {Method} {Path}", http.Request.Method, http.Request.Path);
            else logger.LogInformation("Request failed {Status} {Code}: {Message}", status, body.Error.Code, body.Error.Message);

            http.Response.Clear();
            http.Response.StatusCode = status;
            if (ex is RateLimitedException rl) http.Response.Headers.RetryAfter = rl.RetryAfterSeconds.ToString();
            await http.Response.WriteAsJsonAsync(body, ApiJson.Options);
        }
    }

    private (int, ApiErrorResponse) Map(Exception ex, HttpContext http)
    {
        var rid = http.TraceIdentifier;
        return ex switch
        {
            AppException a => (a.StatusCode, new(new(a.Code, a.Message, a.Details), rid)),
            ValidationException v => (400, new(new("VALIDATION_ERROR", "اطلاعات ارسال‌شده معتبر نیست.",
                v.Errors.Select(e => new ApiErrorDetail(Camel(e.PropertyName), e.ErrorMessage)).ToList()), rid)),
            DomainException d => (409, new(new(d.Code, d.Message, []), rid)),
            DbUpdateConcurrencyException => (409, new(new("CONCURRENCY_CONFLICT", "این رکورد توسط کاربر دیگری تغییر کرده است. صفحه را بازخوانی کنید.", []), rid)),
            DbUpdateException db when db.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 } =>
                (409, new(new("DUPLICATE", "رکورد تکراری است.", []), rid)),
            BadHttpRequestException b => (b.StatusCode, new(new("BAD_REQUEST", "درخواست نامعتبر است.", []), rid)),
            OperationCanceledException when http.RequestAborted.IsCancellationRequested => (499, new(new("CANCELLED", "درخواست لغو شد.", []), rid)),
            _ => (500, new(new("SERVER_ERROR", "خطای داخلی سرور. لطفاً بعداً تلاش کنید.",
                env.IsDevelopment() ? [new ApiErrorDetail("exception", ex.GetType().Name + ": " + ex.Message)] : []), rid)),
        };
    }

    private static string Camel(string s) => string.Join('.', s.Split('.').Select(p => p.Length == 0 ? p : char.ToLowerInvariant(p[0]) + p[1..]));
}

public static class ApiJson
{
    public static readonly System.Text.Json.JsonSerializerOptions Options = new(System.Text.Json.JsonSerializerDefaults.Web)
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // readable Persian; responses are JSON, never HTML
    };
}

using BenefitCard.Api.Middleware;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Domain.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.Extensions.Options;

namespace BenefitCard.Api.Filters;

public static class Policies
{
    public const string PermissionPrefix = "perm:";
    /// <summary>Caller holds at least one system role. Required on every /admin controller.</summary>
    public const string SystemAccess = "system-access";
    /// <summary>Caller has a validated company context (active membership in an active company). Required on /company.</summary>
    public const string CompanyContext = "company-context";
}

/// <summary>Requires a specific permission code. Permissions are resolved server-side per request.</summary>
public sealed class HasPermissionAttribute(string permission) : AuthorizeAttribute(Policies.PermissionPrefix + permission);

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;
public sealed class SystemAccessRequirement : IAuthorizationRequirement;
public sealed class CompanyContextRequirement : IAuthorizationRequirement;

public sealed class AppAuthorizationHandler(IRequestContext ctx) : IAuthorizationHandler
{
    public Task HandleAsync(AuthorizationHandlerContext context)
    {
        if (!ctx.IsAuthenticated) return Task.CompletedTask;
        foreach (var req in context.PendingRequirements.ToList())
        {
            var ok = req switch
            {
                PermissionRequirement p => ctx.HasPermission(p.Permission),
                SystemAccessRequirement => ctx.SystemRoles.Count > 0,
                CompanyContextRequirement => ctx.CompanyId is not null,
                _ => false,
            };
            if (ok) context.Succeed(req);
        }
        return Task.CompletedTask;
    }
}

/// <summary>Builds "perm:xyz" policies on demand; everything else falls back to the default provider.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(Policies.PermissionPrefix, StringComparison.Ordinal))
            return new AuthorizationPolicyBuilder().RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(policyName[Policies.PermissionPrefix.Length..])).Build();
        return await base.GetPolicyAsync(policyName);
    }
}

/// <summary>Uniform JSON 401/403 bodies; every 403 is audited (permission failures are security events).</summary>
public sealed class AuthorizationResultHandler(IAuditLogger audit) : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext http, AuthorizationPolicy policy, PolicyAuthorizationResult result)
    {
        if (result.Challenged)
        {
            http.Response.StatusCode = 401;
            await http.Response.WriteAsJsonAsync(new ApiErrorResponse(new("UNAUTHORIZED", "لطفاً وارد شوید.", []), http.TraceIdentifier), ApiJson.Options);
            return;
        }
        if (result.Forbidden)
        {
            var required = string.Join(",", policy.Requirements.Select(r => r switch
            {
                PermissionRequirement p => p.Permission,
                SystemAccessRequirement => "system-access",
                CompanyContextRequirement => "company-context",
                _ => r.GetType().Name,
            }));
            var endpoint = $"{http.Request.Method} {http.Request.Path}";
            if (endpoint.Length > 64) endpoint = endpoint[..64];
            await audit.WriteNowAsync("authorization.denied", "Endpoint", endpoint, result: AuditResult.Denied, details: required, ct: http.RequestAborted);
            http.Response.StatusCode = 403;
            var noCompany = policy.Requirements.Any(r => r is CompanyContextRequirement);
            await http.Response.WriteAsJsonAsync(new ApiErrorResponse(new(noCompany ? "COMPANY_CONTEXT_REQUIRED" : "FORBIDDEN",
                noCompany ? "دسترسی به پنل این شرکت ندارید یا شرکتی انتخاب نشده است." : "شما به این بخش دسترسی ندارید.", []), http.TraceIdentifier), ApiJson.Options);
            return;
        }
        await _default.HandleAsync(next, http, policy, result);
    }
}

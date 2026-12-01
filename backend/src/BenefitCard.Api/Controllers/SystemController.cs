using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Infrastructure.Persistence.Seeding;
using BenefitCard.Infrastructure.Sms;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BenefitCard.Api.Controllers;

[Route("api/v1/system")]
[AllowAnonymous]
public sealed class SystemController(ISmsProvider sms, ITransactionProvider tx, IBalanceProvider balance, IOptions<DemoOptions> demo, IHostEnvironment env) : ApiControllerBase
{
    /// <summary>Public, non-sensitive flags the UI needs (demo banner, simulated-data labels).</summary>
    [HttpGet("info")]
    public ActionResult<ApiResponse<SystemInfoDto>> Info() => OkData(new SystemInfoDto(
        "سامانه مدیریت کارت رفاهی",
        typeof(SystemController).Assembly.GetName().Version?.ToString(3) ?? "1.0.0",
        demo.Value.Enabled && !env.IsProduction(),
        sms.IsMock,
        balance.IsConfigured ? (balance.IsSimulated ? "simulated" : "external") : "none",
        tx.IsConfigured ? (tx.IsSimulated ? "simulated" : "external") : "none"));
}

/// <summary>DEVELOPMENT ONLY — mapped only when the environment is Development and the mock SMS provider is active.</summary>
[Route("api/v1/dev")]
[AllowAnonymous]
[ApiExplorerSettings(IgnoreApi = true)]
public sealed class DevController(ISmsProvider sms, IHostEnvironment env) : ApiControllerBase
{
    [HttpGet("sms-outbox")]
    public IActionResult Outbox([FromQuery] string? mobile)
    {
        if (!env.IsDevelopment() || !sms.IsMock) return NotFound();
        var items = MockSmsProvider.Recent(30);
        if (!string.IsNullOrWhiteSpace(mobile) && Domain.ValueObjects.MobileNumber.TryNormalize(mobile, out var m)) items = items.Where(i => i.Mobile == m).ToList();
        return OkData(items);
    }
}

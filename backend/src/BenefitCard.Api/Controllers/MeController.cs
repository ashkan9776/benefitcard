using BenefitCard.Api.Filters;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Dashboards;
using BenefitCard.Application.Features.Transactions;
using BenefitCard.Application.Features.Users;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Cards;
using BenefitCard.Contracts.Dashboards;
using BenefitCard.Contracts.Settings;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Domain.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BenefitCard.Api.Controllers;

/// <summary>Personal panel. The user is always the authenticated caller; no endpoint accepts a user id.</summary>
[Route("api/v1/me")]
public sealed class MeController(DashboardService dashboards, CardQueries cards, TransactionQueries transactions, ProfileService profile) : PersonalControllerBase
{
    /// <summary>Personal dashboard: own cards, this/last month spending, balances (null = unknown), 6-month spending trend, recent transactions.</summary>
    [HttpGet("dashboard"), HasPermission(Permissions.MeDashboardRead)]
    public async Task<ActionResult<ApiResponse<MeDashboardDto>>> Dashboard(CancellationToken ct) => OkData(await dashboards.PersonalAsync(ct));

    /// <summary>Own cards (masked serials).</summary>
    [HttpGet("cards"), HasPermission(Permissions.MeCardsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<CardListItemDto>>>> Cards([FromQuery] CardListQuery q, CancellationToken ct) => OkData(await cards.ListAsync(CardArea.Personal, q, ct));

    /// <summary>One of the caller's own cards; 404 otherwise.</summary>
    [HttpGet("cards/{id:guid}"), HasPermission(Permissions.MeCardsRead)]
    public async Task<ActionResult<ApiResponse<CardDetailDto>>> Card(Guid id, CancellationToken ct) => OkData(await cards.GetAsync(CardArea.Personal, id, ct));

    /// <summary>Own transactions (paged). userId filters are ignored.</summary>
    [HttpGet("transactions"), HasPermission(Permissions.MeTransactionsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<TransactionDto>>>> Transactions([FromQuery] TransactionListQuery q, CancellationToken ct) => OkData(await transactions.ListAsync(CardArea.Personal, q, ct));

    /// <summary>One of the caller's own transactions.</summary>
    [HttpGet("transactions/{id:guid}"), HasPermission(Permissions.MeTransactionsRead)]
    public async Task<ActionResult<ApiResponse<TransactionDto>>> Transaction(Guid id, CancellationToken ct) => OkData(await transactions.GetAsync(CardArea.Personal, id, ct));

    /// <summary>Own card balances with source and timestamp; null balance means no balance source.</summary>
    [HttpGet("balance"), HasPermission(Permissions.MeCardsRead)]
    public async Task<ActionResult<ApiResponse<MeBalanceDto>>> Balance(CancellationToken ct) => OkData(await dashboards.PersonalBalanceAsync(ct));

    /// <summary>Own spending report for a date range (default last 6 months, max 2 years): totals by type and per Jalali month.</summary>
    [HttpGet("reports/transactions"), HasPermission(Permissions.MeTransactionsRead)]
    public async Task<ActionResult<ApiResponse<PersonalTransactionReportDto>>> TransactionReport([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        OkData(await dashboards.PersonalReportAsync(from, to, ct));

    /// <summary>Own profile.</summary>
    [HttpGet("profile")]
    public async Task<ActionResult<ApiResponse<ProfileDto>>> Profile(CancellationToken ct) => OkData(await profile.GetAsync(ct));

    /// <summary>Updates own full name and email (mobile can only be changed by an administrator).</summary>
    [HttpPut("profile"), HasPermission(Permissions.MeProfileUpdate)]
    public async Task<ActionResult<ApiResponse<ProfileDto>>> UpdateProfile(UpdateProfileRequest req, CancellationToken ct) => OkData(await profile.UpdateAsync(req, ct));
}

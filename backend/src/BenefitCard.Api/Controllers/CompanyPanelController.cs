using BenefitCard.Api.Configuration;
using BenefitCard.Api.Filters;
using BenefitCard.Application.Features.Cards;
using BenefitCard.Application.Features.Dashboards;
using BenefitCard.Application.Features.Memberships;
using BenefitCard.Application.Features.Reports;
using BenefitCard.Application.Features.Transactions;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using BenefitCard.Contracts.Cards;
using BenefitCard.Contracts.Dashboards;
using BenefitCard.Contracts.Memberships;
using BenefitCard.Contracts.Reports;
using BenefitCard.Contracts.Transactions;
using BenefitCard.Domain.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BenefitCard.Api.Controllers;

/// <summary>
/// Company panel. There is deliberately no companyId in any route or body: the company is the session's
/// server-validated context. Any companyId query parameter is ignored by the services in this area.
/// </summary>
[Route("api/v1/company")]
public sealed class CompanyPanelController(
    IRequestContext ctx, DashboardService dashboards, CardQueries cards, TransactionQueries transactions,
    MembershipService memberships, ReportService reports) : CompanyControllerBase
{
    private Guid CompanyId => ctx.RequireCompanyId();

    /// <summary>Dashboard of the caller's company (company comes from the session, never from the request).</summary>
    [HttpGet("dashboard"), HasPermission(Permissions.CompanyDashboardRead)]
    public async Task<ActionResult<ApiResponse<CompanyDashboardDto>>> Dashboard(CancellationToken ct) => OkData(await dashboards.CompanyAsync(ct));

    /// <summary>Paged cards of the caller's company (masked serials). Search by holder, mobile, label or the last 4 serial digits. companyId filters are ignored.</summary>
    [HttpGet("cards"), HasPermission(Permissions.CompanyCardsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<CardListItemDto>>>> Cards([FromQuery] CardListQuery q, CancellationToken ct) => OkData(await cards.ListAsync(CardArea.Company, q, ct));

    /// <summary>One card of the caller's company; 404 for cards of other companies.</summary>
    [HttpGet("cards/{id:guid}"), HasPermission(Permissions.CompanyCardsRead)]
    public async Task<ActionResult<ApiResponse<CardDetailDto>>> Card(Guid id, CancellationToken ct) => OkData(await cards.GetAsync(CardArea.Company, id, ct));

    /// <summary>Paged transactions of one card of the caller's company.</summary>
    [HttpGet("cards/{id:guid}/transactions"), HasPermission(Permissions.CompanyTransactionsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<TransactionDto>>>> CardTransactions(Guid id, [FromQuery] TransactionListQuery q, CancellationToken ct)
    {
        await cards.GetAsync(CardArea.Company, id, ct); // 404 unless the card belongs to this company
        q.CardId = id;
        return OkData(await transactions.ListAsync(CardArea.Company, q, ct));
    }

    /// <summary>Paged employees/members of the caller's company.</summary>
    [HttpGet("members"), HasPermission(Permissions.CompanyMembersRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<MembershipDto>>>> Members([FromQuery] MemberListQuery q, CancellationToken ct) => OkData(await memberships.ListAsync(CompanyId, q, ct));

    /// <summary>One membership of the caller's company.</summary>
    [HttpGet("members/{id:guid}"), HasPermission(Permissions.CompanyMembersRead)]
    public async Task<ActionResult<ApiResponse<MembershipDto>>> Member(Guid id, CancellationToken ct) => OkData(await memberships.GetAsync(CompanyId, id, ct));

    /// <summary>Paged transactions of the caller's company.</summary>
    [HttpGet("transactions"), HasPermission(Permissions.CompanyTransactionsRead)]
    public async Task<ActionResult<ApiResponse<PagedResult<TransactionDto>>>> Transactions([FromQuery] TransactionListQuery q, CancellationToken ct) => OkData(await transactions.ListAsync(CardArea.Company, q, ct));

    /// <summary>One transaction of the caller's company.</summary>
    [HttpGet("transactions/{id:guid}"), HasPermission(Permissions.CompanyTransactionsRead)]
    public async Task<ActionResult<ApiResponse<TransactionDto>>> Transaction(Guid id, CancellationToken ct) => OkData(await transactions.GetAsync(CardArea.Company, id, ct));

    /// <summary>Reports available in the company panel.</summary>
    [HttpGet("reports"), HasPermission(Permissions.CompanyReportsRead)]
    public ActionResult<ApiResponse<IReadOnlyList<ReportDefinitionDto>>> ReportDefinitions() => OkData(reports.Definitions(CardArea.Company));

    /// <summary>Company summary report (key metrics).</summary>
    [HttpGet("reports/summary"), HasPermission(Permissions.CompanyReportsRead)]
    public Task<ActionResult<ApiResponse<ReportResultDto>>> Summary([FromQuery] ReportQuery q, CancellationToken ct) => Run("summary", q, ct);

    /// <summary>Company card report (one page).</summary>
    [HttpGet("reports/cards"), HasPermission(Permissions.CompanyReportsRead)]
    public Task<ActionResult<ApiResponse<ReportResultDto>>> CardReport([FromQuery] ReportQuery q, CancellationToken ct) => Run("cards", q, ct);

    /// <summary>Company transaction report (one page).</summary>
    [HttpGet("reports/transactions"), HasPermission(Permissions.CompanyReportsRead)]
    public Task<ActionResult<ApiResponse<ReportResultDto>>> TransactionReport([FromQuery] ReportQuery q, CancellationToken ct) => Run("transactions", q, ct);

    /// <summary>Runs any company report by code (summary, cards, assignments, transactions, balances, expired-cards, suspended-cards, members).</summary>
    [HttpGet("reports/{code}"), HasPermission(Permissions.CompanyReportsRead)]
    public async Task<ActionResult<ApiResponse<ReportResultDto>>> Run(string code, [FromQuery] ReportQuery q, CancellationToken ct) => OkData(await reports.RunAsync(CardArea.Company, code, q, ct));

    /// <summary>Exports a company report as xlsx or pdf. Always limited to the caller's company.</summary>
    [HttpPost("reports/export"), HasPermission(Permissions.CompanyReportsExport), ProducesFile("xlsx", "pdf")]
    public async Task<IActionResult> Export(ExportReportRequest req, CancellationToken ct) => FileResult(await reports.ExportAsync(CardArea.Company, req, ct));
}

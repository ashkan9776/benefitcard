using BenefitCard.Api.Filters;
using BenefitCard.Application.Interfaces;
using BenefitCard.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BenefitCard.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected OkObjectResult OkData<T>(T data) => Ok(new ApiResponse<T>(data, HttpContext.TraceIdentifier));

    protected FileContentResult FileResult(RenderedFile f) => File(f.Content, f.ContentType, f.FileName);
}

/// <summary>/api/v1/admin/* — requires a system role; every action additionally requires its own permission.</summary>
[Authorize(Policy = Policies.SystemAccess)]
[AreaScope(ApiArea.System)]
public abstract class AdminControllerBase : ApiControllerBase;

/// <summary>/api/v1/company/* — company is taken ONLY from the server-validated session context.</summary>
[Authorize(Policy = Policies.CompanyContext)]
[AreaScope(ApiArea.Company)]
public abstract class CompanyControllerBase : ApiControllerBase;

/// <summary>/api/v1/me/* — identity comes only from the authenticated session; no user id is accepted.</summary>
[Authorize]
[AreaScope(ApiArea.Personal)]
public abstract class PersonalControllerBase : ApiControllerBase;

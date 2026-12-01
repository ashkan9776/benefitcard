using BenefitCard.Application.Interfaces;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace BenefitCard.Api.Filters;

/// <summary>Area of a controller. Sets the EF tenant scope after authorization succeeded.</summary>
public enum ApiArea { System, Company, Personal }

[AttributeUsage(AttributeTargets.Class)]
public sealed class AreaScopeAttribute(ApiArea area) : Attribute, IAsyncActionFilter
{
    public ApiArea Area { get; } = area;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var sp = context.HttpContext.RequestServices;
        var ctx = sp.GetRequiredService<IRequestContext>();
        var scope = sp.GetRequiredService<IDataScope>();
        switch (Area)
        {
            case ApiArea.System:
                if (ctx.SystemRoles.Count == 0) throw new Application.Common.ForbiddenException();
                scope.UseSystem();
                break;
            case ApiArea.Company:
                scope.UseCompany(ctx.CompanyId ?? throw new Application.Common.ForbiddenException("ابتدا شرکت مورد نظر را انتخاب کنید."));
                break;
            case ApiArea.Personal:
                scope.UsePersonal(ctx.UserId ?? throw new Application.Common.UnauthorizedAppException());
                break;
        }
        await next();
    }
}

/// <summary>Runs registered FluentValidation validators for every action argument before the action executes.</summary>
public sealed class ValidationFilter(IServiceProvider services) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var arg in context.ActionArguments.Values)
        {
            if (arg is null) continue;
            var validatorType = typeof(IValidator<>).MakeGenericType(arg.GetType());
            if (services.GetService(validatorType) is IValidator validator)
            {
                var result = await validator.ValidateAsync(new ValidationContext<object>(arg), context.HttpContext.RequestAborted);
                if (!result.IsValid) throw new ValidationException(result.Errors);
            }
        }
        await next();
    }
}

using System.Reflection;
using System.Text.Json.Nodes;
using BenefitCard.Api.Filters;
using BenefitCard.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace BenefitCard.Api.Configuration;

/// <summary>Marks an action that returns a file instead of the JSON envelope. Formats: "xlsx", "pdf".</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ProducesFileAttribute(params string[] formats) : Attribute
{
    public IReadOnlyList<string> Formats { get; } = formats;
}

/// <summary>OpenAPI document: tags, security schemes, standard error responses, permissions and file responses.</summary>
public static class SwaggerSetup
{
    public const string CookieScheme = "cookieAuth";
    public const string CsrfScheme = "csrfHeader";
    public const string BearerScheme = "bearerAuth";

    /// <summary>Tag per controller, in display order.</summary>
    private static readonly (string Controller, string Tag, string Description)[] Tags =
    [
        ("Auth", "Authentication", "Mobile + OTP login, session refresh/logout, current user and company context selection."),
        ("System", "System", "Public, non-sensitive system information (demo mode, data sources)."),
        ("AdminDashboard", "Admin · Dashboard", "System-wide KPIs and trends. Requires a system role."),
        ("AdminCompanies", "Admin · Companies", "Company onboarding and lifecycle (individual / legal entities)."),
        ("AdminMembers", "Admin · Memberships", "Users' roles inside companies, extra company permissions."),
        ("AdminUsers", "Admin · Users", "Users, system roles, activity and Excel import."),
        ("AdminCards", "Admin · Cards", "Serial generation, assignment, lifecycle, batches."),
        ("AdminTransactions", "Admin · Transactions", "Immutable card transactions across all companies."),
        ("AdminReports", "Admin · Reports", "Report center: preview and Excel/PDF export."),
        ("AdminSms", "Admin · SMS", "Single/bulk SMS, templates, history and delivery status."),
        ("AdminAudit", "Admin · Audit log", "Append-only audit trail."),
        ("AdminSettings", "Admin · Settings", "Whitelisted business settings."),
        ("AdminLookups", "Admin · Lookups", "Small lists for pickers and filters."),
        ("CompanyPanel", "Company panel", "Data of the caller's company only. The company is taken from the session (POST /auth/select-context), never from the request."),
        ("Me", "Personal panel", "The caller's own cards, transactions, balances and profile."),
    ];

    private const string ApiDescription = """
        REST API of the Benefit Card Management System (سامانه مدیریت کارت رفاهی).

        ### Authentication
        1. `POST /api/v1/auth/request-otp` `{ "mobile": "09…" }` — always the same response (no account enumeration). In Development the code is also visible at `GET /api/v1/dev/sms-outbox?mobile=…`.
        2. `POST /api/v1/auth/verify-otp` `{ "mobile", "code" }` — sets **HttpOnly** cookies `bc_at` (access), `bc_rt` (refresh, path `/api/v1/auth`) and the readable `bc_csrf`.
        3. Optional: `POST /api/v1/auth/select-context` `{ "companyId" }` to open the company panel.

        In this Swagger UI the cookies are sent automatically after step 2, and the `X-CSRF-Token` header is added for you from the `bc_csrf` cookie.
        Non-browser clients may instead send `Authorization: Bearer <access token>` (no CSRF header needed).

        ### Conventions
        * Success: `{ "success": true, "data": …, "requestId": "…" }` · Error: `{ "success": false, "error": { "code", "message", "details": [{ "field", "message" }] }, "requestId" }`
        * Lists: `page` (1-based), `pageSize` (≤100), `search`, `sort` (whitelisted key), `order` (`asc`|`desc`) → `{ items, page, pageSize, totalCount, totalPages }`
        * Dates `yyyy-MM-dd` (Gregorian), timestamps ISO-8601. Enums are strings. Money in Rial.
        * Updates carry `rowVersion` (base64) from the last read; a stale value → `409 CONCURRENCY_CONFLICT`.
        * Ids of other tenants return `404` (existence is not disclosed). Send `X-Request-Id` to correlate logs.
        """;

    public static IServiceCollection AddBenefitCardSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Benefit Card Management API",
                Version = "v1",
                Description = ApiDescription,
            });

            foreach (var xml in new[] { "BenefitCard.Api.xml", "BenefitCard.Contracts.xml" })
            {
                var path = Path.Combine(AppContext.BaseDirectory, xml);
                if (File.Exists(path)) o.IncludeXmlComments(path, includeControllerXmlComments: true);
            }

            o.CustomSchemaIds(SchemaId);
            o.CustomOperationIds(api => api.ActionDescriptor.RouteValues.TryGetValue("controller", out var c) && api.ActionDescriptor.RouteValues.TryGetValue("action", out var a)
                ? $"{c}_{a}" : null);
            o.TagActionsBy(api => [TagFor(ControllerOf(api))]);
            o.OrderActionsBy(api => $"{Array.FindIndex(Tags, t => t.Controller == ControllerOf(api)):00}_{api.RelativePath}_{api.HttpMethod}");

            o.AddSecurityDefinition(CookieScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Cookie, Name = AuthCookies.Access,
                Description = "Session cookie set by POST /api/v1/auth/verify-otp (HttpOnly; the browser sends it automatically).",
            });
            o.AddSecurityDefinition(CsrfScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey, In = ParameterLocation.Header, Name = AuthCookies.CsrfHeader,
                Description = "Double-submit CSRF token: the value of the readable `bc_csrf` cookie. Required on POST/PUT/PATCH/DELETE when authenticating with cookies (added automatically in this UI).",
            });
            o.AddSecurityDefinition(BearerScheme, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
                Description = "Alternative for non-browser clients: the access token as `Authorization: Bearer …` (no CSRF header needed).",
            });

            o.OperationFilter<StandardOperationFilter>();
            o.DocumentFilter<TagsDocumentFilter>();
            o.SupportNonNullableReferenceTypes();
        });
        return services;
    }

    public static void ConfigureUi(SwaggerUIOptions o)
    {
        o.DocumentTitle = "Benefit Card API";
        o.SwaggerEndpoint("/swagger/v1/swagger.json", "Benefit Card API v1");
        o.DocExpansion(DocExpansion.None);
        o.DefaultModelsExpandDepth(0);
        o.DisplayRequestDuration();
        o.EnableFilter();
        o.EnableDeepLinking();
        o.EnableTryItOutByDefault();
        o.ShowExtensions();
        // Sends cookies and the CSRF double-submit header so "Try it out" works right after verify-otp.
        o.UseRequestInterceptor("(req) => { req.credentials = 'include'; const m = document.cookie.match(/(?:^|; )bc_csrf=([^;]+)/); if (m && !['GET','HEAD','OPTIONS'].includes((req.method||'GET').toUpperCase())) req.headers['X-CSRF-Token'] = decodeURIComponent(m[1]); return req; }");
    }

    private static string ControllerOf(Microsoft.AspNetCore.Mvc.ApiExplorer.ApiDescription api) =>
        api.ActionDescriptor.RouteValues.TryGetValue("controller", out var c) && c is not null ? c : "Other";

    internal static string TagFor(string controller) =>
        Tags.FirstOrDefault(t => t.Controller == controller).Tag ?? controller;

    internal static IEnumerable<(string Tag, string Description)> TagDefinitions => Tags.Select(t => (t.Tag, t.Description));

    /// <summary>Short, collision-free schema names: ApiResponseOfCardDetailDto, PagedResultOfCompanyListItemDto, CardStatus…</summary>
    private static string SchemaId(Type t)
    {
        if (t.IsArray) return SchemaId(t.GetElementType()!) + "Array";
        if (t.IsGenericType)
        {
            var baseName = t.Name[..t.Name.IndexOf('`')];
            if (t.GetGenericTypeDefinition() == typeof(Nullable<>)) return SchemaId(t.GetGenericArguments()[0]);
            if (baseName is "IReadOnlyList" or "List" or "IEnumerable" or "ICollection" or "IList") return SchemaId(t.GetGenericArguments()[0]) + "List";
            if (baseName is "IReadOnlyDictionary" or "Dictionary" or "IDictionary") return "MapOf" + string.Join("To", t.GetGenericArguments().Select(SchemaId));
            return baseName + "Of" + string.Join("And", t.GetGenericArguments().Select(SchemaId));
        }
        return t.IsNested ? SchemaId(t.DeclaringType!) + t.Name : t.Name;
    }
}

/// <summary>Adds security, permission notes, standard error responses and file content types to every operation.</summary>
public sealed class StandardOperationFilter : IOperationFilter
{
    private const string Xlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static readonly Dictionary<string, (string Description, string Code, string Message)> Errors = new()
    {
        ["400"] = ("Validation failed (field-level details in `error.details`).", "VALIDATION_ERROR", "اطلاعات ارسال‌شده معتبر نیست."),
        ["401"] = ("Not signed in, session revoked, or access token expired (call POST /api/v1/auth/refresh).", "UNAUTHORIZED", "لطفاً دوباره وارد شوید."),
        ["403"] = ("Missing permission, no company context (`COMPANY_CONTEXT_REQUIRED`) or missing CSRF header (`CSRF_FAILED`). Always audited.", "FORBIDDEN", "شما به این بخش دسترسی ندارید."),
        ["404"] = ("Not found — also returned for resources outside the caller's scope.", "NOT_FOUND", "مورد درخواستی یافت نشد."),
        ["409"] = ("Business rule or concurrency conflict (e.g. `CONCURRENCY_CONFLICT`, `DUPLICATE_*`, `INVALID_STATUS_TRANSITION`, `NOT_A_MEMBER`).", "CONCURRENCY_CONFLICT", "این رکورد توسط کاربر دیگری تغییر کرده است. صفحه را بازخوانی کنید."),
        ["429"] = ("Rate limited. See the `Retry-After` header.", "RATE_LIMITED", "تعداد درخواست‌ها بیش از حد مجاز است. لطفاً کمی بعد تلاش کنید."),
        ["500"] = ("Unexpected error. Internal details are never returned outside Development; use `requestId` to find the log entry.", "SERVER_ERROR", "خطای داخلی سرور. لطفاً بعداً تلاش کنید."),
    };

    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
        var anonymous = metadata.OfType<IAllowAnonymous>().Any();
        var method = context.ApiDescription.HttpMethod?.ToUpperInvariant() ?? "GET";
        var unsafeMethod = method is not ("GET" or "HEAD" or "OPTIONS");
        var path = context.ApiDescription.RelativePath ?? "";
        operation.Responses ??= new OpenApiResponses();

        // ---- authorization notes + security requirement ----
        var notes = new List<string>();
        if (anonymous) notes.Add("🔓 **Anonymous** — no sign-in required.");
        else
        {
            var policies = metadata.OfType<IAuthorizeData>().Select(a => a.Policy).Where(p => p is not null).Distinct().ToList();
            var permissions = policies.Where(p => p!.StartsWith(Policies.PermissionPrefix)).Select(p => p![Policies.PermissionPrefix.Length..]).ToList();
            if (policies.Contains(Policies.SystemAccess)) notes.Add("🛡️ **System area** — caller must hold a system role (e.g. SYSTEM_ADMIN).");
            if (policies.Contains(Policies.CompanyContext)) notes.Add("🏢 **Company area** — caller must have selected a company with an active membership (POST /api/v1/auth/select-context).");
            if (path.StartsWith("api/v1/me")) notes.Add("👤 **Personal area** — always the signed-in user's own data.");
            notes.Add(permissions.Count > 0 ? $"🔑 Requires permission: {string.Join(", ", permissions.Select(p => $"`{p}`"))}" : "🔑 Requires a signed-in user.");
            if (unsafeMethod) notes.Add("🧾 Cookie clients must send `X-CSRF-Token` (added automatically in this UI).");

            var doc = context.Document;
            var cookie = new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SwaggerSetup.CookieScheme, doc)] = [] };
            if (unsafeMethod) cookie[new OpenApiSecuritySchemeReference(SwaggerSetup.CsrfScheme, doc)] = [];
            operation.Security = [cookie, new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(SwaggerSetup.BearerScheme, doc)] = [] }];
        }
        operation.Description = string.Join("\n\n", new[] { operation.Description, string.Join("<br/>", notes) }.Where(s => !string.IsNullOrWhiteSpace(s)));

        // ---- file downloads ----
        var file = context.MethodInfo.GetCustomAttribute<ProducesFileAttribute>();
        if (file is not null)
        {
            var content = new Dictionary<string, OpenApiMediaType>();
            foreach (var f in file.Formats)
                content[f == "pdf" ? "application/pdf" : Xlsx] = new OpenApiMediaType { Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "binary" } };
            operation.Responses["200"] = new OpenApiResponse
            {
                Description = $"File download ({string.Join(" / ", file.Formats.Select(f => f.ToUpperInvariant()))}); the file name is in `Content-Disposition`.",
                Content = content,
            };
        }
        else if (operation.Responses.TryGetValue("200", out var ok) && ok is OpenApiResponse okResponse)
            okResponse.Description = "Success — the result is in `data`.";
        if (operation.Responses.TryGetValue("204", out var nc) && nc is OpenApiResponse ncResponse) ncResponse.Description = "Done (no content).";

        // ---- standard errors ----
        var errorSchema = context.SchemaGenerator.GenerateSchema(typeof(ApiErrorResponse), context.SchemaRepository);
        var hasInput = context.ApiDescription.ParameterDescriptions.Any(p => p.Source.Id is "Body" or "Query" or "Form" or "FormFile");
        var codes = new List<string>();
        if (hasInput) codes.Add("400");
        if (!anonymous) codes.AddRange(["401", "403"]);
        if (path.Contains('{')) codes.Add("404");
        if (unsafeMethod && !path.StartsWith("api/v1/auth")) codes.Add("409");
        codes.AddRange(["429", "500"]);

        foreach (var code in codes)
        {
            var (description, errorCode, message) = Errors[code];
            operation.Responses[code] = new OpenApiResponse
            {
                Description = description,
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new()
                    {
                        Schema = errorSchema,
                        Example = new JsonObject
                        {
                            ["success"] = false,
                            ["error"] = new JsonObject
                            {
                                ["code"] = errorCode,
                                ["message"] = message,
                                ["details"] = code == "400"
                                    ? new JsonArray(new JsonObject { ["field"] = "mobile", ["message"] = "شماره موبایل معتبر نیست." })
                                    : new JsonArray(),
                            },
                            ["requestId"] = "0HNQE4DRLRH0K:00000001",
                        },
                    },
                },
            };
        }
    }
}

/// <summary>Declares tags with descriptions in a fixed, readable order.</summary>
public sealed class TagsDocumentFilter : IDocumentFilter
{
    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        swaggerDoc.Tags = new HashSet<OpenApiTag>(SwaggerSetup.TagDefinitions.Select(t => new OpenApiTag { Name = t.Tag, Description = t.Description }));
    }
}

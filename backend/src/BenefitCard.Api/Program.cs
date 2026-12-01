using System.Net;
using System.Threading.RateLimiting;
using BenefitCard.Api;
using BenefitCard.Api.Configuration;
using BenefitCard.Api.Controllers;
using BenefitCard.Api.Filters;
using BenefitCard.Api.Middleware;
using BenefitCard.Application;
using BenefitCard.Application.Features.Authentication;
using BenefitCard.Contracts;
using BenefitCard.Infrastructure;
using BenefitCard.Infrastructure.Authentication;
using BenefitCard.Infrastructure.BackgroundJobs;
using BenefitCard.Infrastructure.Persistence.Context;
using BenefitCard.Infrastructure.Persistence.Seeding;
using Hangfire;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Serilog;

Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog((ctx, services, cfg) => cfg
        .ReadFrom.Configuration(ctx.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "BenefitCard.Api"));

    builder.Services.AddBenefitCardApi(builder.Configuration, builder.Environment);

    var app = builder.Build();

    // ---- one-shot CLI commands (used by the migrator container / CI) ----
    if (args.Contains("--migrate"))
    {
        await app.MigrateAndSeedAsync(seedDemo: args.Contains("--seed-demo"));
        return 0;
    }

    var startup = app.Configuration.GetSection("Database");
    if (startup.GetValue<bool>("MigrateOnStartup"))
        await app.MigrateAndSeedAsync(seedDemo: app.Services.GetRequiredService<IOptions<DemoOptions>>().Value.Enabled && !app.Environment.IsProduction());

    app.UseBenefitCardPipeline();
    app.Run();
    return 0;
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
    return 1;
}
finally
{
    await Log.CloseAndFlushAsync();
}

namespace BenefitCard.Api
{
    public static class ApiSetup
    {
        public static IServiceCollection AddBenefitCardApi(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
        {
            services.AddApplication(config);
            services.AddInfrastructure(config, env);
            services.Configure<AuthCookieOptions>(config.GetSection(AuthCookieOptions.Section));

            var jwt = config.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
            jwt.Validate();

            services.AddControllers(o =>
                {
                    o.Filters.Add<ValidationFilter>();
                    // Default deny: every endpoint requires an authenticated user unless marked [AllowAnonymous].
                    o.Filters.Add(new Microsoft.AspNetCore.Mvc.Authorization.AuthorizeFilter());
                })
                .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()))
                .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
                {
                    var details = ctx.ModelState.Where(kv => kv.Value?.Errors.Count > 0)
                        .SelectMany(kv => kv.Value!.Errors.Select(e => new ApiErrorDetail(kv.Key.TrimStart('$', '.'), string.IsNullOrWhiteSpace(e.ErrorMessage) ? "مقدار نامعتبر است." : e.ErrorMessage)))
                        .ToList();
                    return new Microsoft.AspNetCore.Mvc.BadRequestObjectResult(new ApiErrorResponse(new("VALIDATION_ERROR", "اطلاعات ارسال‌شده معتبر نیست.", details), ctx.HttpContext.TraceIdentifier));
                });

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(o =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = jwt.Key(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = AppClaims.Subject,
                };
                o.Events = new JwtBearerEvents
                {
                    // Browser clients send the HttpOnly cookie; API clients may use the Authorization header.
                    OnMessageReceived = ctx =>
                    {
                        if (string.IsNullOrEmpty(ctx.Request.Headers.Authorization) && ctx.Request.Cookies.TryGetValue(AuthCookies.Access, out var token))
                            ctx.Token = token;
                        return Task.CompletedTask;
                    },
                    // Every request re-validates the session, user status and company membership against the database.
                    OnTokenValidated = async ctx =>
                    {
                        var sub = ctx.Principal?.FindFirst(AppClaims.Subject)?.Value;
                        var sid = ctx.Principal?.FindFirst(AppClaims.Session)?.Value;
                        if (!Guid.TryParse(sub, out var userId) || !Guid.TryParse(sid, out var sessionId)) { ctx.Fail("malformed token"); return; }

                        var resolver = ctx.HttpContext.RequestServices.GetRequiredService<PrincipalResolver>();
                        var principal = await resolver.ResolveAsync(userId, sessionId, ctx.HttpContext.RequestAborted);
                        if (principal is null) { ctx.Fail("session revoked or user inactive"); return; }

                        ctx.HttpContext.RequestServices.GetRequiredService<RequestContext>().SetPrincipal(principal);
                        ctx.HttpContext.Items[AuthController.AccessExpiryItem] = new DateTimeOffset(ctx.SecurityToken.ValidTo, TimeSpan.Zero);
                    },
                    OnChallenge = ctx =>
                    {
                        ctx.HandleResponse();
                        ctx.Response.StatusCode = 401;
                        var code = ctx.AuthenticateFailure is SecurityTokenExpiredException ? "TOKEN_EXPIRED" : "UNAUTHORIZED";
                        return ctx.Response.WriteAsJsonAsync(new ApiErrorResponse(new(code, "لطفاً دوباره وارد شوید.", []), ctx.HttpContext.TraceIdentifier), ApiJson.Options);
                    },
                };
            });

            services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
            services.AddScoped<IAuthorizationHandler, AppAuthorizationHandler>();
            services.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, AuthorizationResultHandler>();
            services.AddAuthorizationBuilder()
                .AddPolicy(Policies.SystemAccess, p => p.RequireAuthenticatedUser().AddRequirements(new SystemAccessRequirement()))
                .AddPolicy(Policies.CompanyContext, p => p.RequireAuthenticatedUser().AddRequirements(new CompanyContextRequirement()));

            // ---- Rate limiting (per client IP). OTP also has durable per-mobile/per-IP limits in the database. ----
            var limits = config.GetSection("RateLimits");
            services.AddRateLimiter(o =>
            {
                o.RejectionStatusCode = 429;
                o.OnRejected = async (ctx, ct) =>
                {
                    ctx.HttpContext.Response.Headers.RetryAfter = "60";
                    await ctx.HttpContext.Response.WriteAsJsonAsync(new ApiErrorResponse(new("RATE_LIMITED", "تعداد درخواست‌ها بیش از حد مجاز است. لطفاً کمی بعد تلاش کنید.", []), ctx.HttpContext.TraceIdentifier), ApiJson.Options, ct);
                };
                o.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = limits.GetValue("AuthPerMinute", 20), Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
                o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http => RateLimitPartition.GetSlidingWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new SlidingWindowRateLimiterOptions { PermitLimit = limits.GetValue("GlobalPerMinute", 600), Window = TimeSpan.FromMinutes(1), SegmentsPerWindow = 6, QueueLimit = 0 }));
            });

            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                o.KnownIPNetworks.Clear();
                o.KnownProxies.Clear();
                foreach (var net in config.GetSection("ReverseProxy:KnownNetworks").Get<string[]>() ?? [])
                    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(net));
            });

            var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
            services.AddCors(o => o.AddDefaultPolicy(p =>
            {
                if (origins.Length > 0) p.WithOrigins(origins).AllowCredentials().AllowAnyHeader().WithMethods("GET", "POST", "PUT", "PATCH", "DELETE");
            }));

            services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => o.MultipartBodyLengthLimit = 6 * 1024 * 1024);
            services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(o =>
            {
                o.Limits.MaxRequestBodySize = 6 * 1024 * 1024;
                o.AddServerHeader = false;
            });

            services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

            services.AddBenefitCardSwagger();
            return services;
        }

        public static WebApplication UseBenefitCardPipeline(this WebApplication app)
        {
            app.UseForwardedHeaders();
            app.UseMiddleware<RequestContextMiddleware>();
            app.UseMiddleware<ErrorHandlingMiddleware>();
            app.UseSerilogRequestLogging(o => o.GetLevel = (http, _, ex) =>
                ex is not null || http.Response.StatusCode >= 500 ? Serilog.Events.LogEventLevel.Error
                : http.Request.Path.StartsWithSegments("/health") ? Serilog.Events.LogEventLevel.Verbose : Serilog.Events.LogEventLevel.Information);

            if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
            {
                app.UseSwagger();
                app.UseSwaggerUI(SwaggerSetup.ConfigureUi);
            }
            else app.UseHsts();

            app.UseCors();
            app.UseRateLimiter();
            app.UseMiddleware<CsrfMiddleware>();
            app.UseAuthentication();
            app.UseAuthorization();

            app.MapControllers();
            app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous().DisableRateLimiting();
            app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = h => h.Tags.Contains("ready") }).AllowAnonymous().DisableRateLimiting();

            var jobs = app.Services.GetRequiredService<IOptions<BackgroundJobOptions>>().Value;
            if (jobs.Mode == "Hangfire" && jobs.RegisterRecurringJobs)
                RecurringJobs.Register(app.Services.GetRequiredService<IRecurringJobManager>());
            return app;
        }

        public static async Task MigrateAndSeedAsync(this WebApplication app, bool seedDemo)
        {
            await using var scope = app.Services.CreateAsyncScope();
            var sp = scope.ServiceProvider;
            var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
            var db = sp.GetRequiredService<AppDbContext>();
            log.LogInformation("Applying database migrations…");
            await db.Database.MigrateAsync();
            await sp.GetRequiredService<ReferenceDataSeeder>().SeedAsync();
            await sp.GetRequiredService<AdminBootstrapper>().RunAsync();
            if (seedDemo)
            {
                if (app.Environment.IsProduction()) throw new InvalidOperationException("Demo data cannot be seeded in Production.");
                await sp.GetRequiredService<DemoSeeder>().SeedAsync();
            }
        }
    }
}

/// <summary>Exposed for WebApplicationFactory in integration tests.</summary>
public partial class Program;

using System.Threading.RateLimiting;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Infrastructure;
using BobSite.Localization;
using BobSite.Services;
using BobSite.Services.Entries;
using BobSite.Services.Media;
using BobSite.Services.Translation;
using BobSite.Tenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// The admin area lives at a configurable, unadvertised path (default /admin).
var adminPath = config.GetValue("Admin:Path", "admin")!.Trim('/');

// ---- Data ----
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(config.GetConnectionString("DefaultConnection")
                   ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.")));

builder.Services.AddDataProtection()
    .SetApplicationName("BobSite")
    .PersistKeysToDbContext<AppDbContext>();

// ---- Tenancy ----
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<TenantStore>();
builder.Services.AddScoped<ITenantContext, TenantContext>();

// ---- Identity / security ----
builder.Services
    .AddIdentityCore<ApplicationUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 12;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.AllowedForNewUsers = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.SignIn.RequireConfirmedAccount = false; // registration is invite-only
    })
    .AddSignInManager()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders()
    .AddClaimsPrincipalFactory<BandUserClaimsPrincipalFactory>();

builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme)
    .AddIdentityCookies();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.Name = ".BobSite.Auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Strict;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.LoginPath = $"/{adminPath}/account/login";
    o.LogoutPath = $"/{adminPath}/account/logout";
    o.AccessDeniedPath = $"/{adminPath}/account/login";
});

// Re-check signed-in admins against the database every minute (default 30), so a removed admin,
// or one whose password was changed, is signed out promptly.
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

builder.Services.AddAntiforgery(o =>
{
    o.Cookie.Name = ".BobSite.Antiforgery";
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});

builder.Services.AddScoped<IAuthorizationHandler, SameBandHandler>();
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(SameBandRequirement.PolicyName, p => p.RequireAuthenticatedUser().AddRequirements(new SameBandRequirement()));

// Slow down password guessing, invite-code guessing and form spam.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RateLimits.Auth, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy(RateLimits.PublicForms, ctx => HttpMethods.IsPost(ctx.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(10) })
        : RateLimitPartition.GetNoLimiter("get"));
    // Game leaderboard: only top-5 scores are sent, and a round takes a minute, so this is plenty for a real player.
    o.AddPolicy(RateLimits.GameScores, ctx => HttpMethods.IsPost(ctx.Request.Method)
        ? RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(10) })
        : RateLimitPartition.GetNoLimiter("get"));
});

// ---- Application services ----
builder.Services.AddSingleton<ContentSanitizer>();
builder.Services.AddScoped<SiteContentService>();
builder.Services.AddScoped<ContentAdminService>();
builder.Services.AddScoped<EntryAdminService>();
builder.Services.AddScoped<MediaService>();
builder.Services.AddScoped<SocialLinkService>();
builder.Services.AddScoped<MailingListService>();
builder.Services.AddScoped<GameScoreService>();
builder.Services.AddScoped<InviteService>();
builder.Services.AddScoped<BandProvisioning>();
// Looks up a YouTube video's title when it is added in the page editor (only the video id is sent).
builder.Services.AddHttpClient<YouTubeLookup>(c =>
{
    c.Timeout = TimeSpan.FromSeconds(6);
    c.DefaultRequestHeaders.UserAgent.ParseAdd("BobSite/1.0");
});

builder.Services.Configure<TranslationOptions>(config.GetSection(TranslationOptions.Section));
switch (config.GetValue($"{TranslationOptions.Section}:Provider", "None")?.ToLowerInvariant())
{
    case "azure":
        builder.Services.AddHttpClient<ITranslationService, AzureTranslationService>();
        break;
    case "fake":
        builder.Services.AddSingleton<ITranslationService, FakeTranslationService>();
        break;
    default:
        builder.Services.AddSingleton<ITranslationService, NullTranslationService>();
        break;
}

// ---- Razor Pages ----
builder.Services.AddRazorPages(o =>
{
    o.Conventions.AuthorizeAreaFolder("Admin", "/", SameBandRequirement.PolicyName);
    o.Conventions.AllowAnonymousToAreaPage("Admin", "/Account/Login");
    o.Conventions.AllowAnonymousToAreaPage("Admin", "/Account/Register");

    // Serve the Admin area at /{adminPath} instead of /Admin.
    o.Conventions.AddAreaFolderRouteModelConvention("Admin", "/", model =>
    {
        foreach (var selector in model.Selectors)
        {
            var template = selector.AttributeRouteModel?.Template;
            if (template is not null && template.StartsWith("Admin", StringComparison.OrdinalIgnoreCase))
                selector.AttributeRouteModel!.Template = adminPath + template["Admin".Length..];
        }
    });
});
builder.Services.Configure<RouteOptions>(o => o.LowercaseUrls = true);

// When hosted behind a reverse proxy / load balancer, trust its forwarded host and scheme.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
});

var app = builder.Build();

if (CliCommands.IsCommand(args))
    return await CliCommands.RunAsync(app, args);

await StartupTasks.RunAsync(app);

// ---- Pipeline ----
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStatusCodePagesWithReExecute("/Error", "?code={0}");

app.UseMiddleware<TenantResolutionMiddleware>();
app.UseMiddleware<BandCultureMiddleware>();

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();

// Development only: sign in as the DevSite admin automatically (see appsettings.Development.json).
if (app.Environment.IsDevelopment() && config.GetValue("DevSite:AutoLogin", false))
    app.UseMiddleware<DevAutoLoginMiddleware>();

app.UseAuthorization();

app.MapStaticAssets();
app.MapRazorPages().WithStaticAssets();
app.MapSiteEndpoints();

app.Run();
return 0;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using SmoochesApp.Auth;
using SmoochesApp.Data;
using SmoochesApp.Repositories;
using SmoochesApp.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options => options.Filters.Add<ApiRuleExceptionFilter>());

// --- Auth: Microsoft Entra External ID (email sign-in), JWT bearer -------------------
// Every endpoint requires a valid access token carrying an "oid" claim, unless it opts out
// with [AllowAnonymous] (only /api/health). The integration-test host ("Testing") swaps in
// its own scheme, so the Entra settings are only required outside it.
var entraAuthority = builder.Configuration["Entra:Authority"];
var entraAudience = builder.Configuration["Entra:Audience"];
if (!builder.Environment.IsEnvironment("Testing") &&
    (string.IsNullOrWhiteSpace(entraAuthority) || string.IsNullOrWhiteSpace(entraAudience)))
{
    throw new InvalidOperationException(
        "Entra:Authority and Entra:Audience must be set (SmoochesApp/appsettings.Development.json locally, " +
        "App Service settings in Azure). " +
        "See AzureDeploy/6-Auth-Entra.md.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // The middleware discovers the issuer + signing keys from the authority's OIDC metadata.
        options.Authority = entraAuthority;
        options.MapInboundClaims = false; // keep "oid", "email", "name" as issued

        // Entra may issue the App ID URI (api://<client-id>) or the bare client id as "aud".
        var audiences = new List<string>();
        if (!string.IsNullOrWhiteSpace(entraAudience))
        {
            audiences.Add(entraAudience);
            if (entraAudience.StartsWith("api://")) audiences.Add(entraAudience["api://".Length..]);
        }
        options.TokenValidationParameters.ValidAudiences = audiences;
    });

builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .RequireClaim(EntraClaims.Oid)
        .Build());

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddScoped<IAccessScope, AccessScope>();

// EF Core + SQL Server (the local "Smooches" database).
builder.Services.AddDbContext<SmoochesDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Smooches")));

// Let the SPA call the API from the browser. Dev origins are always allowed;
// the deployed SPA origin comes from the FrontendOrigin app setting (set by Bicep).
const string CorsPolicy = "SmoochesUI";
var allowedOrigins = new List<string> { "http://localhost:3000", "http://localhost:5173" };
var frontendOrigin = builder.Configuration["FrontendOrigin"];
if (!string.IsNullOrWhiteSpace(frontendOrigin))
{
    allowedOrigins.Add(frontendOrigin.TrimEnd('/'));
}
builder.Services.AddCors(options => options.AddPolicy(CorsPolicy, policy =>
    policy.WithOrigins(allowedOrigins.ToArray())
          .AllowAnyHeader()
          .AllowAnyMethod()));

// DI container: repositories + services (Controller -> Service -> Repository).
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IServiceRepository, ServiceRepository>();
builder.Services.AddScoped<IToDoRepository, ToDoRepository>();
builder.Services.AddScoped<IReviewRepository, ReviewRepository>();
builder.Services.AddScoped<IUserJoinRepository, UserJoinRepository>();

builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IServiceService, ServiceService>();
builder.Services.AddScoped<IToDoService, ToDoService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IUserJoinService, UserJoinService>();
builder.Services.AddScoped<IUserProvisioningService, UserProvisioningService>();

var app = builder.Build();

app.UseCors(CorsPolicy);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Dev convenience: populate the SQL DB from the demo export the first time it's empty.
// Skipped under the integration-test host ("Testing"), which uses its own store.
if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<SmoochesDbContext>();
    var seedPath = Path.Combine(app.Environment.ContentRootPath, "Data", "seed-data.demo.json");
    try
    {
        await Seeder.SeedAsync(db, seedPath);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "[seed] skipped: {Message}", ex.Message);
    }
}

app.Run();

// Exposed so WebApplicationFactory<Program> can host the app in integration tests.
public partial class Program { }

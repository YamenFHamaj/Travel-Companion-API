using FluentValidation;
using FluentValidation.AspNetCore;
using System.Globalization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using System.Text;
using TravelCompanion.Api.Authentication;
using TravelCompanion.Application.Identity;
using TravelCompanion.Api.Configuration;
using TravelCompanion.Api.Health;
using TravelCompanion.Api.Middleware;
using TravelCompanion.Infrastructure;
using TravelCompanion.Infrastructure.Persistence;
using TravelCompanion.Infrastructure.Identity;
using TravelCompanion.Infrastructure.Localization;
using TravelCompanion.Infrastructure.ReferenceData;
using TravelCompanion.Domain.Administration;

Log.Logger = new LoggerConfiguration().WriteTo.Console(formatProvider: CultureInfo.InvariantCulture).CreateBootstrapLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture));

builder.Services.Configure<CorsOptions>(builder.Configuration.GetSection(CorsOptions.SectionName));
var corsOptions = builder.Configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
builder.Services.AddCors(options => options.AddPolicy("Frontend", policy => policy
    .WithOrigins(corsOptions.AllowedOrigins)
    .AllowAnyHeader()
    .AllowAnyMethod()));

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers();
builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection(JwtSettings.SectionName));
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>() ?? new JwtSettings();
if (!builder.Environment.IsDevelopment() && (jwtSettings.SigningKey.Length < 32 || jwtSettings.SigningKey.StartsWith("replace-", StringComparison.Ordinal)))
    throw new InvalidOperationException("A strong Jwt:SigningKey must be configured outside Development.");
builder.Services.AddAuthentication().AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = jwtSettings.Issuer,
        ValidateAudience = true, ValidAudience = jwtSettings.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1)
    };
});
builder.Services.AddAuthorization(options => options.AddPolicy("Admin", policy => policy.RequireRole(AdminRoles.Admin, AdminRoles.SuperAdmin)));
builder.Services.Configure<ApiBehaviorOptions>(options => options.InvalidModelStateResponseFactory = context =>
{
    var problem = new ValidationProblemDetails(context.ModelState)
    {
        Status = StatusCodes.Status400BadRequest,
        Title = "One or more validation errors occurred.",
        Type = "https://httpstatuses.com/400",
        Instance = context.HttpContext.Request.Path
    };
    problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
    return new BadRequestObjectResult(problem);
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options => options.SwaggerDoc("v1", new OpenApiInfo
{
    Title = "Travel Companion API",
    Version = "v1",
    Description = "Backend foundation for Travel Companion."
}));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<IAccessTokenIssuer, JwtAccessTokenIssuer>();
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy(), tags: ["live"])
    .AddCheck<DatabaseConnectionHealthCheck>("postgresql", tags: ["ready"]);

var app = builder.Build();

var migrateDatabaseOnStartup = app.Configuration.GetValue("Database:MigrateOnStartup", false);
var seedReferenceDataOnStartup = app.Configuration.GetValue("Database:SeedReferenceDataOnStartup", false);

if (app.Environment.IsDevelopment() || migrateDatabaseOnStartup)
{
    await using var scope = app.Services.CreateAsyncScope();
    var database = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await database.Database.MigrateAsync();
    var bootstrapAdminEmail = app.Configuration["Administration:BootstrapAdminEmail"]?.Trim().ToLowerInvariant();
    if (!string.IsNullOrWhiteSpace(bootstrapAdminEmail))
    {
        var bootstrapUser = await database.Users.SingleOrDefaultAsync(user => user.Email == bootstrapAdminEmail);
        if (bootstrapUser is not null && bootstrapUser.Role != AdminRoles.Admin)
        {
            bootstrapUser.AssignRole(AdminRoles.Admin, TimeProvider.System.GetUtcNow());
            await database.SaveChangesAsync();
        }
    }
    if (app.Environment.IsDevelopment())
    {
        await DevelopmentDemoAccountSeeder.SeedAsync(database, scope.ServiceProvider.GetRequiredService<TimeProvider>(), CancellationToken.None);
        await DevelopmentLocalizationSeeder.SeedAsync(database, scope.ServiceProvider.GetRequiredService<TimeProvider>(), CancellationToken.None);
    }
    if (app.Environment.IsDevelopment() || seedReferenceDataOnStartup)
    {
        await DevelopmentReferenceDataSeeder.SeedAsync(database, CancellationToken.None);
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();
        await cache.RemoveAsync("reference:currencies:ar");
        await cache.RemoveAsync("reference:currencies:en");
    }
}

app.UseSerilogRequestLogging();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/swagger/v1/swagger.json", "Travel Companion API v1"));
    app.MapGet("/api/v1/diagnostics/throw", (Func<IResult>)(() => throw new InvalidOperationException("Intentional development diagnostic.")))
        .ExcludeFromDescription();
}

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = check => check.Tags.Contains("live") });
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") });
app.MapGet("/api/v1", () => Results.Ok(new { service = "Travel Companion API", version = "v1", status = "foundation" })).WithTags("System");

await app.RunAsync();

public partial class Program;

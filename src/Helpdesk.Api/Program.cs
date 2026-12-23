using System.Text;
using Helpdesk.Api.Middleware;
using Helpdesk.Api.Services;
using Helpdesk.Application;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Infrastructure;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Security;
using Helpdesk.Worker;
using Helpdesk.Worker.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Clean Architecture composition root
// ---------------------------------------------------------------------------
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);

var workerOptions = builder.Configuration.GetSection(WorkerOptions.SectionName).Get<WorkerOptions>()
    ?? new WorkerOptions();

if (workerOptions.Enabled)
{
    // Render runs a single free Web Service. Host the maintenance loop in the
    // API process so the Worker remains available without a second service.
    builder.Services.Configure<WorkerOptions>(builder.Configuration.GetSection(WorkerOptions.SectionName));
    builder.Services.AddSingleton<MaintenanceRunner>();
    builder.Services.AddHostedService<DailyMaintenanceWorker>();
}

// The HTTP-specific current user implementation lives in the Api project.
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, HttpContextCurrentUserService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// ---------------------------------------------------------------------------
// Swagger + JWT support ("Authorize" button in the UI)
// ---------------------------------------------------------------------------
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "IT Helpdesk & Asset Ticketing API",
        Version = "v1",
        Description = "Portfolio project: Clean Architecture + CQRS (MediatR) + Identity/JWT + Worker Service."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Incolla il token ottenuto da POST /api/auth/login."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// ---------------------------------------------------------------------------
// JWT authentication
// ---------------------------------------------------------------------------
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? new JwtSettings();

jwtSettings.ValidateForEnvironment(builder.Environment.IsProduction());

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? [];

var renderExternalUrl = Environment.GetEnvironmentVariable("RENDER_EXTERNAL_URL");
if (!string.IsNullOrWhiteSpace(renderExternalUrl)
    && Uri.TryCreate(renderExternalUrl, UriKind.Absolute, out var renderUri))
{
    allowedOrigins = [.. allowedOrigins, renderUri.GetLeftPart(UriPartial.Authority)];
}

allowedOrigins = allowedOrigins
    .Where(origin => !string.IsNullOrWhiteSpace(origin))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

if (allowedOrigins.Length == 0)
{
    throw new InvalidOperationException("Cors:AllowedOrigins deve contenere almeno un'origine.");
}

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("Content-Disposition"));
});

var app = builder.Build();

// ---------------------------------------------------------------------------
// HTTP pipeline
// ---------------------------------------------------------------------------
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(ui =>
    {
        ui.SwaggerEndpoint("/swagger/v1/swagger.json", "Helpdesk API v1");
        ui.DisplayRequestDuration();
    });
}

var serveFrontend = app.Environment.IsProduction();

app.UseHttpsRedirection();

if (serveFrontend)
{
    // In production the API also serves the published Blazor WebAssembly app.
    app.UseDefaultFiles();

    var contentTypeProvider = new FileExtensionContentTypeProvider();
    contentTypeProvider.Mappings[".dat"] = "application/octet-stream";

    app.UseStaticFiles(new StaticFileOptions
    {
        ContentTypeProvider = contentTypeProvider
    });
}

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    utc = DateTimeOffset.UtcNow
}))
    .WithTags("System")
    .WithSummary("Liveness probe used by hosting platforms.");

if (serveFrontend)
{
    app.MapFallbackToFile("index.html");
}
else
{
    // Development keeps the API-only convenience redirect to Swagger.
    app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
}

// Apply migrations, ensure roles and prepare the bootstrap admin (or demo data
// when explicitly enabled) before accepting requests.
await DbInitializer.InitializeAsync(app.Services);

app.Run();

/// <summary>
/// Entry point marker used by WebApplicationFactory in integration tests.
/// </summary>
public partial class Program
{
}

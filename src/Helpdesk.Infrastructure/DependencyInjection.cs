using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Infrastructure.Email;
using Helpdesk.Infrastructure.Identity;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Security;
using Helpdesk.Infrastructure.Services;
using Helpdesk.Infrastructure.Storage;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        string? contentRootPath = null)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException(
                "Connection string 'DefaultConnection' non configurata (appsettings.json o user-secrets).");

        services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

        services
            .AddIdentityCore<ApplicationUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>();

        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.Configure<DatabaseOptions>(configuration.GetSection(DatabaseOptions.SectionName));
        services.AddEmailServices(configuration);

        var configuredStoragePath = configuration[$"{AttachmentStorageOptions.SectionName}:StoragePath"];
        var storagePath = string.IsNullOrWhiteSpace(configuredStoragePath) ? "uploads" : configuredStoragePath;

        if (!Path.IsPathRooted(storagePath))
        {
            storagePath = Path.Combine(contentRootPath ?? Directory.GetCurrentDirectory(), storagePath);
        }

        services.Configure<AttachmentStorageOptions>(options => options.StoragePath = Path.GetFullPath(storagePath));

        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddScoped<IdentityService>();
        services.AddScoped<IIdentityService>(sp => sp.GetRequiredService<IdentityService>());
        services.AddScoped<IUserDirectory>(sp => sp.GetRequiredService<IdentityService>());
        services.AddScoped<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IAttachmentStorage, LocalAttachmentStorage>();
        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        return services;
    }
}

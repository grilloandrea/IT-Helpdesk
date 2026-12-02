using Helpdesk.Application;
using Helpdesk.Application.Common.Interfaces;
using Helpdesk.Infrastructure;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.Infrastructure.Security;
using Helpdesk.Worker;
using Helpdesk.Worker.Services;
using Microsoft.Extensions.DependencyInjection;

var builder = Host.CreateApplicationBuilder(args);

var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? new JwtSettings();
jwtSettings.ValidateForEnvironment(builder.Environment.IsProduction());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment.ContentRootPath);
builder.Services.Configure<WorkerOptions>(builder.Configuration.GetSection(WorkerOptions.SectionName));

// The worker runs as a system process, without an HTTP user.
builder.Services.AddScoped<ICurrentUserService, SystemCurrentUserService>();

builder.Services.AddSingleton<MaintenanceRunner>();
builder.Services.AddHostedService<DailyMaintenanceWorker>();

var host = builder.Build();

// Ensure schema + demo data exist even if the worker starts before the API.
await DbInitializer.InitializeAsync(host.Services);

if (args.Contains("--run-once"))
{
    using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    var runner = host.Services.GetRequiredService<MaintenanceRunner>();

    await runner.RunAsync(cancellation.Token);
    Console.WriteLine("Ciclo di manutenzione eseguito. Uscita (--run-once).");
    return;
}

await host.RunAsync();

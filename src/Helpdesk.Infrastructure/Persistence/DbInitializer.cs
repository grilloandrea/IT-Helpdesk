using Helpdesk.Domain.Constants;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Helpdesk.Infrastructure.Persistence;

/// <summary>
/// Applies migrations when enabled and prepares the minimum identity data.
/// Demo users, assets and tickets are created only when <c>Database:SeedDemoData</c>
/// is true; production uses an optional bootstrap admin instead.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;

        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
        var db = provider.GetRequiredService<AppDbContext>();
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var options = provider.GetRequiredService<IOptions<DatabaseOptions>>().Value;

        if (options.ApplyMigrationsOnStartup)
        {
            logger.LogInformation("Applicazione delle migrazioni del database...");
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            logger.LogInformation("Migrazioni automatiche disabilitate; lo schema deve essere già aggiornato.");
        }

        foreach (var roleName in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>(roleName) { Id = Guid.NewGuid() });
                logger.LogInformation("Ruolo creato: {Role}", roleName);
            }
        }

        if (options.SeedDemoData)
        {
            await EnsureUserAsync(
                userManager,
                "admin@helpdesk.local",
                "Admin123!",
                "Anna",
                "Amministratore",
                "IT",
                Roles.Admin);

            var technician = await EnsureUserAsync(
                userManager,
                "tecnico@helpdesk.local",
                "Tecnico123!",
                "Marco",
                "Tecnico",
                "IT Support",
                Roles.Technician);

            var endUser = await EnsureUserAsync(
                userManager,
                "utente@helpdesk.local",
                "Utente123!",
                "Luca",
                "Utente",
                "Marketing",
                Roles.EndUser);

            await SeedAssetsAsync(db, endUser, cancellationToken);
            await SeedTicketsAsync(db, technician, endUser, cancellationToken);

            logger.LogInformation(
                "Seed demo completato. Utenti demo: admin@helpdesk.local / tecnico@helpdesk.local / utente@helpdesk.local");
            return;
        }

        await EnsureBootstrapAdminAsync(userManager, options.BootstrapAdmin, logger);
    }

    private static async Task EnsureBootstrapAdminAsync(
        UserManager<ApplicationUser> userManager,
        BootstrapAdminOptions? bootstrapAdmin,
        ILogger logger)
    {
        if (bootstrapAdmin is null
            || string.IsNullOrWhiteSpace(bootstrapAdmin.Email)
            || string.IsNullOrWhiteSpace(bootstrapAdmin.Password))
        {
            logger.LogWarning(
                "Seed demo disabilitato e Database:BootstrapAdmin non configurato. " +
                "Nessun utente Admin è stato creato.");
            return;
        }

        await EnsureUserAsync(
            userManager,
            bootstrapAdmin.Email,
            bootstrapAdmin.Password,
            bootstrapAdmin.FirstName,
            bootstrapAdmin.LastName,
            bootstrapAdmin.Department,
            Roles.Admin);

        logger.LogInformation("Admin bootstrap verificato: {Email}", bootstrapAdmin.Email);
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string firstName,
        string lastName,
        string department,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName,
                Department = department,
                CreatedAtUtc = DateTimeOffset.UtcNow
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Impossibile creare l'utente {email}: {string.Join("; ", createResult.Errors.Select(e => e.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }

    private static async Task SeedAssetsAsync(AppDbContext db, ApplicationUser endUser, CancellationToken cancellationToken)
    {
        if (await db.Assets.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        var laptop = Asset.Create("LAP-001", "Dell Latitude 5540", AssetCategory.Laptop, "Dell", "Latitude 5540", "DL-5540-0001", DateOnly.FromDateTime(now.AddMonths(-8).UtcDateTime), now);
        var monitor = Asset.Create("MON-001", "Monitor LG 27\"", AssetCategory.Monitor, "LG", "27UP650", "LG-27-0001", DateOnly.FromDateTime(now.AddMonths(-14).UtcDateTime), now);
        var secondLaptop = Asset.Create("LAP-002", "Lenovo ThinkPad E14", AssetCategory.Laptop, "Lenovo", "E14 Gen 5", "LN-E14-0002", DateOnly.FromDateTime(now.AddMonths(-3).UtcDateTime), now);
        var phone = Asset.Create("PHN-001", "iPhone 14", AssetCategory.Phone, "Apple", "iPhone 14", "AP-IP14-0001", DateOnly.FromDateTime(now.AddMonths(-18).UtcDateTime), now);
        var dock = Asset.Create("PER-001", "Docking Station USB-C", AssetCategory.Peripheral, "HP", "G5 Dock", "HP-G5-0001", DateOnly.FromDateTime(now.AddMonths(-6).UtcDateTime), now);
        var brokenMonitor = Asset.Create("MON-002", "Monitor Samsung 24\"", AssetCategory.Monitor, "Samsung", "S24R350", "SM-24-0002", DateOnly.FromDateTime(now.AddMonths(-30).UtcDateTime), now);

        laptop.AssignTo(endUser.Id, now.AddDays(-30));
        monitor.AssignTo(endUser.Id, now.AddDays(-20));
        brokenMonitor.MarkUnderRepair();

        db.Assets.AddRange(laptop, monitor, secondLaptop, phone, dock, brokenMonitor);
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task SeedTicketsAsync(
        AppDbContext db,
        ApplicationUser technician,
        ApplicationUser endUser,
        CancellationToken cancellationToken)
    {
        if (await db.Tickets.AnyAsync(cancellationToken))
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;

        // Ticket aperto di recente e ancora in coda.
        var t1 = Ticket.Create(
            "Non riesco ad accedere alla VPN",
            "Da ieri sera la VPN aziendale rifiuta le credenziali. Ho già provato a riavviare il PC.",
            TicketPriority.High,
            endUser.Id,
            now.AddHours(-6));
        t1.AddComment(endUser.Id, "Errore mostrato: 'Authentication failed (E=691)'.", now.AddHours(-6));

        // Ticket assegnato a un tecnico.
        var t2 = Ticket.Create(
            "Monitor che sfarfalla",
            "Il monitor esterno sfarfalla quando è collegato alla docking station.",
            TicketPriority.Medium,
            endUser.Id,
            now.AddDays(-3));
        t2.AssignTo(technician.Id, now.AddDays(-2));
        t2.AddComment(technician.Id, "Ho ordinato un cavo DisplayPort nuovo, arriva domani.", now.AddDays(-2));

        // Ticket vecchio e inattivo: il Worker lo chiuderà automaticamente.
        var t3 = Ticket.Create(
            "Richiesta licenza software non più necessaria",
            "Avevo chiesto una licenza per un tool che non uso più. Potete annullare la richiesta?",
            TicketPriority.Low,
            endUser.Id,
            now.AddDays(-45));

        // Ticket risolto ieri: compare nel riepilogo giornaliero.
        var t4 = Ticket.Create(
            "Stampante di reparto non stampa",
            "La stampante del secondo piano non risponde ai lavori di stampa.",
            TicketPriority.Medium,
            endUser.Id,
            now.AddDays(-2));
        t4.AssignTo(technician.Id, now.AddDays(-1));
        t4.ChangeStatus(TicketStatus.Resolved, now.AddHours(-10), "Riavviato il servizio di stampa e svuotata la coda.");

        db.Tickets.AddRange(t1, t2, t3, t4);
        await db.SaveChangesAsync(cancellationToken);
    }
}

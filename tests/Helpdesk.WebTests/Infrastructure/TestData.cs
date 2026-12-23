using Helpdesk.Web.Models;

namespace Helpdesk.WebTests.Infrastructure;

public static class TestData
{
    public static readonly DateTimeOffset Past = new(2020, 1, 1, 12, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Future = new(2035, 1, 1, 12, 0, 0, TimeSpan.Zero);

    public static readonly Guid AdminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid TechnicianId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid EndUserId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid TicketId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid AssetId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    public static UserProfile AdminProfile() => Profile(
        AdminId,
        "admin@helpdesk.local",
        "Ada",
        "Admin",
        "IT",
        AppRoles.Admin);

    public static UserProfile TechnicianProfile() => Profile(
        TechnicianId,
        "tecnico@helpdesk.local",
        "Tina",
        "Tecnico",
        "Supporto",
        AppRoles.Technician);

    public static UserProfile EndUserProfile() => Profile(
        EndUserId,
        "utente@helpdesk.local",
        "Ugo",
        "Utente",
        "Amministrazione",
        AppRoles.EndUser);

    public static UserProfile Profile(
        Guid id,
        string email,
        string firstName,
        string lastName,
        string department,
        params string[] roles)
        => new(id, email, firstName, lastName, department, roles);

    public static StoredSession Session(
        UserProfile user,
        string accessToken = "access-token",
        string refreshToken = "refresh-token",
        DateTimeOffset? accessTokenExpiresAtUtc = null,
        DateTimeOffset? refreshTokenExpiresAtUtc = null)
        => new(
            accessToken,
            refreshToken,
            accessTokenExpiresAtUtc ?? Future,
            refreshTokenExpiresAtUtc ?? Future,
            user);

    public static AuthResponse AuthResponse(
        UserProfile user,
        string accessToken = "new-access-token",
        string refreshToken = "new-refresh-token",
        DateTimeOffset? accessTokenExpiresAtUtc = null,
        DateTimeOffset? refreshTokenExpiresAtUtc = null)
        => new(
            accessToken,
            accessTokenExpiresAtUtc ?? Future,
            refreshToken,
            refreshTokenExpiresAtUtc ?? Future,
            user);

    public static TicketSummary TicketSummary(
        Guid? id = null,
        string title = "Stampante bloccata",
        TicketStatus status = TicketStatus.New,
        TicketPriority priority = TicketPriority.Medium,
        string createdByName = "Ugo Utente",
        string? assignedToName = null)
        => new(
            id ?? TicketId,
            title,
            status,
            priority,
            EndUserId,
            createdByName,
            assignedToName is null ? null : TechnicianId,
            assignedToName,
            Past,
            Past);

    public static TicketDetails TicketDetails(
        Guid? id = null,
        string title = "Stampante bloccata",
        string description = "La stampante non risponde.",
        TicketStatus status = TicketStatus.New,
        TicketPriority priority = TicketPriority.Medium,
        string? assignedToName = null,
        string? resolutionNotes = null,
        IReadOnlyList<TicketComment>? comments = null)
        => new(
            id ?? TicketId,
            title,
            description,
            status,
            priority,
            EndUserId,
            "Ugo Utente",
            assignedToName is null ? null : TechnicianId,
            assignedToName,
            Past,
            Past,
            Past,
            resolutionNotes,
            comments ?? []);

    public static AssetRecord AssetRecord(
        Guid? id = null,
        string assetTag = "LAP-001",
        string name = "Dell Latitude",
        AssetCategory category = AssetCategory.Laptop,
        AssetStatus status = AssetStatus.Available,
        Guid? assignedToUserId = null,
        string? assignedToName = null,
        string? manufacturer = "Dell",
        string? model = "Latitude 5540",
        string? serialNumber = "SN-001")
        => new(
            id ?? AssetId,
            assetTag,
            name,
            category,
            status,
            manufacturer,
            model,
            serialNumber,
            null,
            assignedToUserId,
            assignedToName,
            assignedToUserId is null ? null : Past,
            Past);

    public static AssetAssignee Assignee(Guid? id = null, string fullName = "Ugo Utente", string email = "utente@helpdesk.local")
        => new(id ?? EndUserId, fullName, email);
}

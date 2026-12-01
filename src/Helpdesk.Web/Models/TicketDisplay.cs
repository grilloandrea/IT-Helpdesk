namespace Helpdesk.Web.Models;

/// <summary>
/// Presentation helpers for ticket labels and formatting. Behaviour and
/// validation stay on the server; this type only translates values for the UI.
/// </summary>
public static class TicketDisplay
{
    public const long MaxAttachmentBytes = 10 * 1024 * 1024;

    /// <summary>File picker hint only: the API validates extensions and content types.</summary>
    public const string AttachmentAccept = ".png,.jpg,.jpeg,.gif,.pdf,.txt,.log,.csv,.docx,.xlsx,.zip";

    public const string AttachmentHint =
        "Formati ammessi: png, jpg, jpeg, gif, pdf, txt, log, csv, docx, xlsx, zip. Massimo 10 MB.";

    public static IReadOnlyList<TicketStatus> Statuses { get; } = Enum.GetValues<TicketStatus>();

    public static IReadOnlyList<TicketPriority> Priorities { get; } = Enum.GetValues<TicketPriority>();

    public static string StatusLabel(TicketStatus status) => status switch
    {
        TicketStatus.New => "Nuovo",
        TicketStatus.InProgress => "In lavorazione",
        TicketStatus.WaitingForUser => "In attesa utente",
        TicketStatus.Resolved => "Risolto",
        TicketStatus.Closed => "Chiuso",
        _ => status.ToString()
    };

    public static string StatusCssSuffix(TicketStatus status) => status.ToString().ToLowerInvariant();

    public static string PriorityLabel(TicketPriority priority) => priority switch
    {
        TicketPriority.Low => "Bassa",
        TicketPriority.Medium => "Media",
        TicketPriority.High => "Alta",
        TicketPriority.Critical => "Critica",
        _ => priority.ToString()
    };

    public static string PriorityCssSuffix(TicketPriority priority) => priority.ToString().ToLowerInvariant();

    public static bool RequiresResolutionNotes(TicketStatus status)
        => status is TicketStatus.Resolved or TicketStatus.Closed;

    public static string FormatDate(DateTimeOffset value)
        => value.ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    public static string FormatFileSize(long sizeBytes) => sizeBytes switch
    {
        < 1024 => $"{sizeBytes} B",
        < 1024 * 1024 => $"{sizeBytes / 1024d:0.#} KB",
        _ => $"{sizeBytes / (1024d * 1024d):0.#} MB"
    };

    public static string ShortId(Guid id) => id.ToString("N")[..8];
}

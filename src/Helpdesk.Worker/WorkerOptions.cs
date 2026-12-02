namespace Helpdesk.Worker;

public sealed class WorkerOptions
{
    public const string SectionName = "Worker";

    /// <summary>
    /// Enables the in-process maintenance loop when the Worker is hosted by the API
    /// (for example on a single free Render Web Service).
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>Ticket untouched for this many days are closed automatically.</summary>
    public int InactiveTicketDays { get; set; } = 30;

    /// <summary>Hour (UTC) after which the daily summary email is sent.</summary>
    public int SummaryHourUtc { get; set; } = 8;

    /// <summary>Recipient of the daily summary (demo: the seeded admin).</summary>
    public string SummaryRecipient { get; set; } = "admin@helpdesk.local";

    /// <summary>Run a maintenance cycle immediately at startup (handy for demos).</summary>
    public bool RunOnStartup { get; set; } = true;

    /// <summary>How often the worker wakes up to check for work.</summary>
    public int CheckIntervalMinutes { get; set; } = 60;

    /// <summary>Set to true to test only the email without closing tickets.</summary>
    public bool DisableAutoClose { get; set; }
}

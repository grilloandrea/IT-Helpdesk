namespace Helpdesk.Application.Common.Models;

public sealed record EmailMessage(
    string To,
    string Subject,
    string Body,
    bool IsHtml = true);

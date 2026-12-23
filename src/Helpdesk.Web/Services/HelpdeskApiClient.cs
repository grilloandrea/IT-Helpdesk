using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Helpdesk.Web.Models;

namespace Helpdesk.Web.Services;

/// <summary>
/// Typed client for authenticated API calls. It attaches the bearer token,
/// retries once after a successful refresh when the API returns 401 and maps
/// problem responses to a user-friendly <see cref="ApiException"/>.
/// </summary>
public sealed class HelpdeskApiClient(
    HttpClient httpClient,
    TokenStore tokenStore,
    TokenRefresher tokenRefresher)
{
    public Task<UserProfile> GetCurrentUserAsync(CancellationToken cancellationToken = default)
        => GetAsync<UserProfile>("api/auth/me", cancellationToken);

    public Task<IReadOnlyList<TicketSummary>> GetTicketsAsync(
        TicketStatus? status,
        TicketPriority? priority,
        bool assignedToMe,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();

        if (status is { } statusValue)
        {
            query.Add($"status={statusValue}");
        }

        if (priority is { } priorityValue)
        {
            query.Add($"priority={priorityValue}");
        }

        if (assignedToMe)
        {
            query.Add("assignedToMe=true");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        var path = query.Count == 0
            ? "api/tickets"
            : $"api/tickets?{string.Join("&", query)}";

        return GetAsync<IReadOnlyList<TicketSummary>>(path, cancellationToken);
    }

    public Task<TicketDetails> GetTicketAsync(Guid id, CancellationToken cancellationToken = default)
        => GetAsync<TicketDetails>($"api/tickets/{id}", cancellationToken);

    public async Task<Guid> CreateTicketAsync(
        string title,
        string description,
        TicketPriority priority,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(
                HttpMethod.Post,
                "api/tickets",
                new CreateTicketRequest(title, description, priority)),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        var created = await ReadAsync<CreatedId>(response, cancellationToken);
        return created.Id;
    }

    public Task AssignTicketAsync(
        Guid ticketId,
        Guid technicianUserId,
        CancellationToken cancellationToken = default)
        => SendJsonAsync(
            HttpMethod.Put,
            $"api/tickets/{ticketId}/assign",
            new AssignTicketRequest(technicianUserId),
            cancellationToken);

    public Task UpdateTicketStatusAsync(
        Guid ticketId,
        TicketStatus status,
        string? resolutionNotes,
        CancellationToken cancellationToken = default)
        => SendJsonAsync(
            HttpMethod.Put,
            $"api/tickets/{ticketId}/status",
            new UpdateTicketStatusRequest(status, resolutionNotes),
            cancellationToken);

    public async Task<Guid> AddCommentAsync(
        Guid ticketId,
        string body,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(
                HttpMethod.Post,
                $"api/tickets/{ticketId}/comments",
                new AddCommentRequest(body)),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        var created = await ReadAsync<CreatedId>(response, cancellationToken);
        return created.Id;
    }

    public Task<IReadOnlyList<TicketAttachment>> GetTicketAttachmentsAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default)
        => GetAsync<IReadOnlyList<TicketAttachment>>(
            $"api/tickets/{ticketId}/attachments",
            cancellationToken);

    public async Task<Guid> UploadTicketAttachmentAsync(
        Guid ticketId,
        string fileName,
        string contentType,
        Func<Stream> openStream,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateUploadRequest(ticketId, fileName, contentType, openStream),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        var created = await ReadAsync<CreatedId>(response, cancellationToken);
        return created.Id;
    }

    public async Task<AttachmentDownload> DownloadTicketAttachmentAsync(
        Guid ticketId,
        Guid attachmentId,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(
                HttpMethod.Get,
                $"api/tickets/{ticketId}/attachments/{attachmentId}/download"),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        var content = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        var fileName = ResolveFileName(response.Content.Headers.ContentDisposition);

        return new AttachmentDownload(fileName, contentType, content);
    }

    /// <summary>Technicians are the only valid ticket assignees and the only users the API exposes here.</summary>
    public Task<IReadOnlyList<UserSummary>> GetTechniciansAsync(CancellationToken cancellationToken = default)
        => GetUsersAsync(AppRoles.Technician, cancellationToken);

    /// <summary>
    /// Lists users visible to the current role: Admins see everyone, Technicians
    /// only technicians. The server applies the visibility rule.
    /// </summary>
    public Task<IReadOnlyList<UserSummary>> GetUsersAsync(
        string? role = null,
        CancellationToken cancellationToken = default)
    {
        var path = string.IsNullOrWhiteSpace(role)
            ? "api/users"
            : $"api/users?role={Uri.EscapeDataString(role.Trim())}";

        return GetAsync<IReadOnlyList<UserSummary>>(path, cancellationToken);
    }

    /// <summary>
    /// Creates a user as Admin. The API does not return or persist
    /// authentication tokens for the new account.
    /// </summary>
    public async Task<UserSummary> CreateUserAsync(
        CreateUserRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(HttpMethod.Post, "api/users", request),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        return await ReadAsync<UserSummary>(response, cancellationToken);
    }

    /// <summary>
    /// Lists the minimal user data needed to assign an asset. Admins and
    /// Technicians receive every user accepted by the assign command.
    /// </summary>
    public Task<IReadOnlyList<AssetAssignee>> GetAssetAssigneesAsync(
        CancellationToken cancellationToken = default)
        => GetAsync<IReadOnlyList<AssetAssignee>>("api/assets/assignees", cancellationToken);

    public Task<IReadOnlyList<AssetRecord>> GetAssetsAsync(
        AssetStatus? status,
        AssetCategory? category,
        bool assignedToMe,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();

        if (status is { } statusValue)
        {
            query.Add($"status={statusValue}");
        }

        if (category is { } categoryValue)
        {
            query.Add($"category={categoryValue}");
        }

        if (assignedToMe)
        {
            query.Add("assignedToMe=true");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        var path = query.Count == 0
            ? "api/assets"
            : $"api/assets?{string.Join("&", query)}";

        return GetAsync<IReadOnlyList<AssetRecord>>(path, cancellationToken);
    }

    public Task<AssetRecord> GetAssetAsync(Guid id, CancellationToken cancellationToken = default)
        => GetAsync<AssetRecord>($"api/assets/{id}", cancellationToken);

    public async Task<Guid> CreateAssetAsync(
        CreateAssetRequest request,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(HttpMethod.Post, "api/assets", request),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        var created = await ReadAsync<CreatedId>(response, cancellationToken);
        return created.Id;
    }

    public Task AssignAssetAsync(
        Guid assetId,
        Guid userId,
        CancellationToken cancellationToken = default)
        => SendJsonAsync(
            HttpMethod.Put,
            $"api/assets/{assetId}/assign",
            new AssignAssetRequest(userId),
            cancellationToken);

    public async Task UnassignAssetAsync(Guid assetId, CancellationToken cancellationToken = default)
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Put, $"api/assets/{assetId}/unassign"),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);
    }

    public Task UpdateAssetStatusAsync(
        Guid assetId,
        AssetStatus status,
        CancellationToken cancellationToken = default)
        => SendJsonAsync(
            HttpMethod.Put,
            $"api/assets/{assetId}/status",
            new UpdateAssetStatusRequest(status),
            cancellationToken);

    public Task<DashboardSummary> GetDashboardSummaryAsync(
        int inactiveDays = 30,
        CancellationToken cancellationToken = default)
        => GetAsync<DashboardSummary>(
            $"api/dashboard/summary?inactiveDays={inactiveDays}",
            cancellationToken);

    public Task<AuditEventPage> GetAuditEventsAsync(
        AuditAction? action,
        AuditResourceType? resourceType,
        Guid? actorUserId,
        Guid? resourceId,
        DateTimeOffset? fromUtc,
        DateTimeOffset? toUtc,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"page={page}",
            $"pageSize={pageSize}"
        };

        if (action is { } actionValue)
        {
            query.Add($"action={(int)actionValue}");
        }

        if (resourceType is { } resourceTypeValue)
        {
            query.Add($"resourceType={(int)resourceTypeValue}");
        }

        if (actorUserId is { } actorValue)
        {
            query.Add($"actorUserId={actorValue}");
        }

        if (resourceId is { } resourceValue)
        {
            query.Add($"resourceId={resourceValue}");
        }

        if (fromUtc is { } fromValue)
        {
            query.Add($"fromUtc={Uri.EscapeDataString(fromValue.ToString("O"))}");
        }

        if (toUtc is { } toValue)
        {
            query.Add($"toUtc={Uri.EscapeDataString(toValue.ToString("O"))}");
        }

        return GetAsync<AuditEventPage>(
            $"api/audit?{string.Join("&", query)}",
            cancellationToken);
    }

    private async Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Get, path),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);

        return await ReadAsync<T>(response, cancellationToken);
    }

    private async Task SendJsonAsync<T>(
        HttpMethod method,
        string path,
        T body,
        CancellationToken cancellationToken)
    {
        using var response = await SendAsync(
            () => CreateJsonRequest(method, path, body),
            cancellationToken);

        await EnsureSuccessAsync(response, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var accessToken = await tokenStore.GetAccessTokenAsync();
        var response = await SendOnceAsync(requestFactory(), accessToken, cancellationToken);

        if (response.StatusCode != HttpStatusCode.Unauthorized)
        {
            return response;
        }

        if (!await tokenRefresher.TryRefreshAsync(cancellationToken, accessToken))
        {
            if (await tokenStore.GetSessionAsync() is not null)
            {
                response.Dispose();
                throw new ApiException(
                    HttpStatusCode.ServiceUnavailable,
                    new ApiProblem(
                        "Sessione non rinnovata",
                        "Impossibile rinnovare la sessione. Verifica la connessione e riprova.",
                        (int)HttpStatusCode.ServiceUnavailable,
                        null));
            }

            return response;
        }

        response.Dispose();
        var retryResponse = await SendOnceAsync(requestFactory, cancellationToken);
        if (retryResponse.StatusCode == HttpStatusCode.Unauthorized)
        {
            await tokenRefresher.InvalidateSessionAsync();
        }

        return retryResponse;
    }

    private async Task<HttpResponseMessage> SendOnceAsync(
        Func<HttpRequestMessage> requestFactory,
        CancellationToken cancellationToken)
    {
        var accessToken = await tokenStore.GetAccessTokenAsync();
        return await SendOnceAsync(requestFactory(), accessToken, cancellationToken);
    }

    private async Task<HttpResponseMessage> SendOnceAsync(
        HttpRequestMessage request,
        string? accessToken,
        CancellationToken cancellationToken)
    {
        using (request)
        {
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            return await httpClient.SendAsync(request, cancellationToken);
        }
    }

    private static HttpRequestMessage CreateJsonRequest<T>(HttpMethod method, string path, T body)
        => new(method, path)
        {
            Content = JsonContent.Create(body)
        };

    private static HttpRequestMessage CreateUploadRequest(
        Guid ticketId,
        string fileName,
        string contentType,
        Func<Stream> openStream)
    {
        var fileContent = new StreamContent(openStream());
        fileContent.Headers.ContentType = MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
            ? mediaType
            : new MediaTypeHeaderValue("application/octet-stream");

        var form = new MultipartFormDataContent();
        form.Add(fileContent, "file", fileName);

        return new HttpRequestMessage(HttpMethod.Post, $"api/tickets/{ticketId}/attachments")
        {
            Content = form
        };
    }

    private static async Task<T> ReadAsync<T>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
        => await response.Content.ReadFromJsonAsync<T>(cancellationToken)
           ?? throw new InvalidOperationException("La risposta dell'API non è valida.");

    private static async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        throw await ApiException.FromResponseAsync(response, cancellationToken);
    }

    private static string ResolveFileName(ContentDispositionHeaderValue? disposition)
    {
        var encodedName = disposition?.FileNameStar;
        if (!string.IsNullOrWhiteSpace(encodedName))
        {
            return Uri.UnescapeDataString(encodedName.Trim('"'));
        }

        var fileName = disposition?.FileName;
        return string.IsNullOrWhiteSpace(fileName) ? "allegato" : fileName.Trim('"');
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Helpdesk.Application.Audit.Dtos;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Entities;
using Helpdesk.Domain.Enums;
using Helpdesk.Infrastructure.Persistence;
using Helpdesk.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Helpdesk.IntegrationTests;

[Collection(ApiIntegrationCollection.Name)]
public sealed class AttachmentEndpointTests(IntegrationTestHost host)
{
    private const string NewUserPassword = "Integration123!";

    [Fact]
    public async Task Attachments_OwnerCanUploadListAndDownload()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var content = Encoding.UTF8.GetBytes("Contenuto dell'allegato di integrazione.");

        var upload = await UploadAsync(client, ticketId, endUser.Token, "nota.txt", "text/plain", content);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var attachmentId = (await upload.ReadAsync<CreatedResponse>()).Id;

        var attachments = await GetAttachmentsAsync(client, ticketId, endUser.Token);
        var attachment = Assert.Single(attachments);
        Assert.Equal(attachmentId, attachment.Id);
        Assert.Equal(ticketId, attachment.TicketId);
        Assert.Equal(endUser.User.Id, attachment.AuthorUserId);
        Assert.Equal("Test Utente", attachment.AuthorName);
        Assert.Equal("nota.txt", attachment.FileName);
        Assert.Equal("text/plain", attachment.ContentType);
        Assert.Equal(content.Length, attachment.SizeBytes);

        var download = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            endUser.Token);

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("text/plain", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(content, await download.Content.ReadAsByteArrayAsync());

        var disposition = download.Content.Headers.ContentDisposition;
        Assert.NotNull(disposition);
        Assert.Contains("nota.txt", disposition!.FileNameStar ?? disposition.FileName);
    }

    [Fact]
    public async Task Attachments_DownloadFromFrontendOrigin_ExposesContentDispositionHeader()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var upload = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "nota.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Contenuto scaricato dal frontend."));
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var attachmentId = (await upload.ReadAsync<CreatedResponse>()).Id;

        using var downloadRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download");
        downloadRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", endUser.Token);
        downloadRequest.Headers.Add("Origin", "http://localhost:5254");

        using var download = await client.SendAsync(downloadRequest);

        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.True(download.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins));
        Assert.Contains("http://localhost:5254", origins);
        Assert.True(download.Headers.TryGetValues("Access-Control-Expose-Headers", out var exposedHeaders));
        Assert.Contains(
            exposedHeaders.SelectMany(value => value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
            header => header.Equals("Content-Disposition", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Attachments_TechnicianAndAdminCanAccessButOtherEndUserCannot()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var content = Encoding.UTF8.GetBytes("Log riservato al ticket.");

        var upload = await UploadAsync(client, ticketId, endUser.Token, "errore.log", "text/plain", content);
        Assert.Equal(HttpStatusCode.Created, upload.StatusCode);
        var attachmentId = (await upload.ReadAsync<CreatedResponse>()).Id;

        var otherEndUser = await client.LoginAsync("utente@helpdesk.local", "Utente123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var attachmentsBeforeRejectedUpload = await GetAttachmentsAsync(client, ticketId, endUser.Token);
        var auditBeforeRejectedUpload = await GetTicketAuditAsync(client, ticketId, admin.Token);
        var filesBeforeRejectedUpload = StoredFileCount();

        var forbiddenUpload = await UploadAsync(
            client,
            ticketId,
            otherEndUser.Token,
            "intruso.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Non autorizzato."));
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUpload.StatusCode);

        var forbiddenList = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments",
            null,
            otherEndUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);

        var forbiddenDownload = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            otherEndUser.Token);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDownload.StatusCode);

        var attachmentsAfterRejectedUpload = await GetAttachmentsAsync(client, ticketId, endUser.Token);
        var auditAfterRejectedUpload = await GetTicketAuditAsync(client, ticketId, admin.Token);
        Assert.Equal(attachmentsBeforeRejectedUpload.Count, attachmentsAfterRejectedUpload.Count);
        Assert.Equal(auditBeforeRejectedUpload.Count, auditAfterRejectedUpload.Count);
        Assert.Equal(filesBeforeRejectedUpload, StoredFileCount());

        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var technicianAttachments = await GetAttachmentsAsync(client, ticketId, technician.Token);
        Assert.Contains(technicianAttachments, item => item.Id == attachmentId);

        var technicianUpload = await UploadAsync(
            client,
            ticketId,
            technician.Token,
            "tecnico.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Allegato del tecnico."));
        Assert.Equal(HttpStatusCode.Created, technicianUpload.StatusCode);

        var adminUpload = await UploadAsync(
            client,
            ticketId,
            admin.Token,
            "admin.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Allegato dell'admin."));
        Assert.Equal(HttpStatusCode.Created, adminUpload.StatusCode);

        var allAttachments = await GetAttachmentsAsync(client, ticketId, endUser.Token);
        Assert.Equal(3, allAttachments.Count);
        Assert.Contains(allAttachments, item => item.FileName == "tecnico.txt");
        Assert.Contains(allAttachments, item => item.FileName == "admin.txt");

        var technicianDownload = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            technician.Token);
        Assert.Equal(HttpStatusCode.OK, technicianDownload.StatusCode);

        var adminDownload = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            admin.Token);
        Assert.Equal(HttpStatusCode.OK, adminDownload.StatusCode);
    }

    [Fact]
    public async Task Attachments_RejectExecutableAndMismatchedContentType()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);

        var executable = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "payload.exe",
            "application/octet-stream",
            Encoding.UTF8.GetBytes("MZ"));
        Assert.Equal(HttpStatusCode.BadRequest, executable.StatusCode);

        var mismatched = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "nota.txt",
            "application/pdf",
            Encoding.UTF8.GetBytes("testo"));
        Assert.Equal(HttpStatusCode.BadRequest, mismatched.StatusCode);
    }

    [Fact]
    public async Task Attachments_OversizedFile_ReturnsBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var oversized = new byte[TicketAttachment.MaxFileSizeBytes + 1];
        var before = await SnapshotAsync(client, ticketId, endUser.Token, admin.Token);

        var response = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "grande.txt",
            "text/plain",
            oversized);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Richiesta non valida");
        await AssertSnapshotUnchangedAsync(client, ticketId, endUser.Token, admin.Token, before);
    }

    [Fact]
    public async Task Attachments_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("testo")), "file", "nota.txt");

        var uploadResponse = await client.PostAsync($"/api/tickets/{ticketId}/attachments", form);
        var listResponse = await client.GetAsync($"/api/tickets/{ticketId}/attachments");
        var downloadResponse = await client.GetAsync(
            $"/api/tickets/{ticketId}/attachments/{Guid.NewGuid()}/download");

        Assert.Equal(HttpStatusCode.Unauthorized, uploadResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, listResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, downloadResponse.StatusCode);
    }

    [Fact]
    public async Task Attachments_UnknownTicket_ReturnsNotFound()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var unknownTicketId = Guid.NewGuid();

        var uploadResponse = await UploadAsync(
            client,
            unknownTicketId,
            endUser.Token,
            "nota.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("testo"));
        var listResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{unknownTicketId}/attachments",
            null,
            endUser.Token);
        var downloadResponse = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{unknownTicketId}/attachments/{Guid.NewGuid()}/download",
            null,
            endUser.Token);

        Assert.Equal(HttpStatusCode.NotFound, uploadResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, listResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, downloadResponse.StatusCode);
    }

    [Theory]
    [InlineData("file.png", "image/png")]
    [InlineData("file.jpg", "image/jpeg")]
    [InlineData("file.jpeg", "image/jpeg")]
    [InlineData("file.gif", "image/gif")]
    [InlineData("file.pdf", "application/pdf")]
    [InlineData("file.txt", "text/plain")]
    [InlineData("file.log", "text/plain")]
    [InlineData("file.csv", "text/csv")]
    [InlineData("file.csv", "text/plain")]
    [InlineData("file.docx", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")]
    [InlineData("file.xlsx", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet")]
    [InlineData("file.zip", "application/zip")]
    [InlineData("file.zip", "application/x-zip-compressed")]
    public async Task Attachments_AllowedExtensionAndContentType_IsAccepted(
        string fileName,
        string contentType)
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var content = Encoding.UTF8.GetBytes("contenuto");

        var response = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            fileName,
            contentType,
            content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var attachmentId = (await response.ReadAsync<CreatedResponse>()).Id;
        var attachments = await GetAttachmentsAsync(client, ticketId, endUser.Token);
        var attachment = Assert.Single(attachments, item => item.Id == attachmentId);
        Assert.Equal(fileName, attachment.FileName);
        Assert.Equal(contentType, attachment.ContentType);
        Assert.Equal(content.Length, attachment.SizeBytes);
    }

    [Fact]
    public async Task Attachments_UppercaseExtensionAndContentType_IsAccepted()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);

        var response = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "REPORT.PDF",
            "APPLICATION/PDF",
            Encoding.UTF8.GetBytes("pdf"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var attachmentId = (await response.ReadAsync<CreatedResponse>()).Id;
        var attachment = Assert.Single(
            await GetAttachmentsAsync(client, ticketId, endUser.Token),
            item => item.Id == attachmentId);
        Assert.Equal("REPORT.PDF", attachment.FileName);
        Assert.Equal("APPLICATION/PDF", attachment.ContentType);
    }

    [Fact]
    public async Task Attachments_RejectedSamples_ReturnBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var content = Encoding.UTF8.GetBytes("contenuto");
        var before = await SnapshotAsync(client, ticketId, endUser.Token, admin.Token);

        var samples = new (string FileName, string ContentType)[]
        {
            ("payload.exe", "application/octet-stream"),
            ("script.bat", "text/plain"),
            ("codice.js", "application/javascript"),
            ("immagine.svg", "image/svg+xml"),
            ("pagina.html", "text/html"),
            ("../segreto.txt", "text/plain"),
            ("nota.txt", "application/pdf"),
            ("report.pdf", "text/plain"),
            ("screenshot.png", "image/jpeg")
        };

        foreach (var sample in samples)
        {
            var response = await UploadAsync(
                client,
                ticketId,
                endUser.Token,
                sample.FileName,
                sample.ContentType,
                content);

            await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Richiesta non valida");
            await AssertSnapshotUnchangedAsync(client, ticketId, endUser.Token, admin.Token, before);
        }
    }

    [Fact]
    public async Task Attachments_EmptyFile_ReturnsBadRequestWithoutSideEffects()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var before = await SnapshotAsync(client, ticketId, endUser.Token, admin.Token);

        var response = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "vuoto.txt",
            "text/plain",
            []);

        await AssertProblemAsync(response, HttpStatusCode.BadRequest, "Richiesta non valida");
        await AssertSnapshotUnchangedAsync(client, ticketId, endUser.Token, admin.Token, before);
    }

    [Fact]
    public async Task Attachments_ExactlyMaximumSize_IsAccepted()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var content = new byte[TicketAttachment.MaxFileSizeBytes];

        var response = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "massimo.txt",
            "text/plain",
            content);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var attachmentId = (await response.ReadAsync<CreatedResponse>()).Id;
        var attachment = Assert.Single(
            await GetAttachmentsAsync(client, ticketId, endUser.Token),
            item => item.Id == attachmentId);
        Assert.Equal(TicketAttachment.MaxFileSizeBytes, attachment.SizeBytes);

        var download = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            endUser.Token);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(TicketAttachment.MaxFileSizeBytes, (await download.Content.ReadAsByteArrayAsync()).Length);
    }

    [Fact]
    public async Task Attachments_OnClosedTicket_ReturnBadRequestAndCleanupStoredFile()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
        var ticketId = await CreateClosedTicketAsync(
            client,
            owner.Token,
            technician.Token,
            technician.User.Id);
        var before = await SnapshotAsync(client, ticketId, owner.Token, admin.Token);

        foreach (var token in new[] { owner.Token, technician.Token, admin.Token })
        {
            var response = await UploadAsync(
                client,
                ticketId,
                token,
                "chiuso.txt",
                "text/plain",
                Encoding.UTF8.GetBytes("Non deve essere salvato."));

            await AssertProblemAsync(
                response,
                HttpStatusCode.BadRequest,
                "Richiesta non valida",
                "Non è possibile allegare file a un ticket chiuso.");
            await AssertSnapshotUnchangedAsync(client, ticketId, owner.Token, admin.Token, before);
        }
    }

    [Fact]
    public async Task Attachments_DownloadWithAttachmentIdOfAnotherTicket_ReturnsNotFound()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var ticketA = await CreateTicketAsync(client, owner.Token);
        var ticketB = await CreateTicketAsync(client, owner.Token);

        var upload = await UploadAsync(
            client,
            ticketA,
            owner.Token,
            "riservato.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Allegato del ticket A."));
        var attachmentId = (await upload.ReadAsync<CreatedResponse>()).Id;

        foreach (var token in new[] { owner.Token, technician.Token })
        {
            var response = await client.SendJsonAsync(
                HttpMethod.Get,
                $"/api/tickets/{ticketB}/attachments/{attachmentId}/download",
                null,
                token);
            await AssertProblemAsync(
                response,
                HttpStatusCode.NotFound,
                "Risorsa non trovata",
                "Allegato non trovato.");
        }

        Assert.Empty(await GetAttachmentsAsync(client, ticketB, owner.Token));
    }

    [Fact]
    public async Task Attachments_MissingPhysicalFile_ReturnsNotFoundOnDownload()
    {
        using var client = host.Factory.CreateClient();
        var owner = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, owner.Token);
        var upload = await UploadAsync(
            client,
            ticketId,
            owner.Token,
            "su-disco.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("Contenuto su disco."));
        var attachmentId = (await upload.ReadAsync<CreatedResponse>()).Id;

        string storageKey;
        await using (var scope = host.Factory.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var attachment = await dbContext.TicketAttachments
                .AsNoTracking()
                .SingleAsync(item => item.Id == attachmentId);
            storageKey = attachment.StorageKey;
        }

        var physicalPath = Path.Combine(host.Factory.AttachmentStoragePath, storageKey);
        Assert.True(File.Exists(physicalPath));
        File.Delete(physicalPath);

        var download = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            owner.Token);
        await AssertProblemAsync(
            download,
            HttpStatusCode.NotFound,
            "Risorsa non trovata",
            "Allegato non trovato.");

        var attachments = await GetAttachmentsAsync(client, ticketId, owner.Token);
        Assert.Contains(attachments, item => item.Id == attachmentId);
    }

    private static async Task<Guid> CreateTicketAsync(HttpClient client, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Post,
            "/api/tickets",
            new
            {
                title = "Ticket con allegato",
                description = "Creato dal test di integrazione degli allegati.",
                priority = (int)TicketPriority.Medium
            },
            token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var created = await response.ReadAsync<CreatedResponse>();
        return created.Id;
    }

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client,
        Guid ticketId,
        string token,
        string fileName,
        string contentType,
        byte[] content)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);

        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/tickets/{ticketId}/attachments")
        {
            Content = form
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await client.SendAsync(request);
    }

    private static async Task<List<TicketAttachmentDto>> GetAttachmentsAsync(
        HttpClient client,
        Guid ticketId,
        string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments",
            null,
            token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadAsync<List<TicketAttachmentDto>>();
    }

    private static async Task<Guid> CreateClosedTicketAsync(
        HttpClient client,
        string ownerToken,
        string technicianToken,
        Guid technicianUserId)
    {
        var ticketId = await CreateTicketAsync(client, ownerToken);

        var assignResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/assign",
            new { technicianUserId },
            technicianToken);
        Assert.Equal(HttpStatusCode.NoContent, assignResponse.StatusCode);

        var resolveResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Resolved, resolutionNotes = "Risolto." },
            technicianToken);
        Assert.Equal(HttpStatusCode.NoContent, resolveResponse.StatusCode);

        var closeResponse = await client.SendJsonAsync(
            HttpMethod.Put,
            $"/api/tickets/{ticketId}/status",
            new { status = (int)TicketStatus.Closed, resolutionNotes = (string?)null },
            technicianToken);
        Assert.Equal(HttpStatusCode.NoContent, closeResponse.StatusCode);

        return ticketId;
    }

    private static async Task<TicketDto> GetTicketAsync(HttpClient client, Guid ticketId, string token)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}",
            null,
            token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return await response.ReadAsync<TicketDto>();
    }

    private static async Task<List<AuditEventDto>> GetTicketAuditAsync(
        HttpClient client,
        Guid ticketId,
        string adminToken)
    {
        var response = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/audit?resourceType=Ticket&resourceId={ticketId}&pageSize=100",
            null,
            adminToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var page = await response.ReadAsync<AuditEventPageDto>();
        return page.Items.ToList();
    }

    private async Task<AttachmentSnapshot> SnapshotAsync(
        HttpClient client,
        Guid ticketId,
        string ownerToken,
        string adminToken)
    {
        var ticket = await GetTicketAsync(client, ticketId, ownerToken);
        var attachments = await GetAttachmentsAsync(client, ticketId, ownerToken);
        var auditEvents = await GetTicketAuditAsync(client, ticketId, adminToken);

        return new AttachmentSnapshot(
            ticket.UpdatedAtUtc,
            ticket.LastActivityAtUtc,
            attachments.Count,
            auditEvents.Count,
            StoredFileCount());
    }

    private async Task AssertSnapshotUnchangedAsync(
        HttpClient client,
        Guid ticketId,
        string ownerToken,
        string adminToken,
        AttachmentSnapshot expected)
    {
        var actual = await SnapshotAsync(client, ticketId, ownerToken, adminToken);

        Assert.Equal(expected, actual);
    }

    private int StoredFileCount()
    {
        var path = host.Factory.AttachmentStoragePath;
        return Directory.Exists(path)
            ? Directory.GetFiles(path, "*", SearchOption.AllDirectories).Length
            : 0;
    }

    private static async Task AssertProblemAsync(
        HttpResponseMessage response,
        HttpStatusCode expectedStatus,
        string expectedTitle,
        string? expectedDetail = null)
    {
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;

        Assert.Equal((int)expectedStatus, root.GetProperty("status").GetInt32());
        Assert.Equal(expectedTitle, root.GetProperty("title").GetString());
        if (expectedDetail is not null)
        {
            Assert.Equal(expectedDetail, root.GetProperty("detail").GetString());
        }
        else
        {
            Assert.False(string.IsNullOrWhiteSpace(root.GetProperty("detail").GetString()));
        }
    }

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);

    private sealed record AttachmentSnapshot(
        DateTimeOffset UpdatedAtUtc,
        DateTimeOffset LastActivityAtUtc,
        int AttachmentCount,
        int AuditEventCount,
        int StoredFileCount);
}

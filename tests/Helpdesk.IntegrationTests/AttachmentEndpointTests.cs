using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Helpdesk.Application.Tickets.Dtos;
using Helpdesk.Domain.Enums;
using Helpdesk.IntegrationTests.Infrastructure;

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

        var technician = await client.LoginAsync("tecnico@helpdesk.local", "Tecnico123!");
        var technicianAttachments = await GetAttachmentsAsync(client, ticketId, technician.Token);
        Assert.Contains(technicianAttachments, item => item.Id == attachmentId);

        var technicianDownload = await client.SendJsonAsync(
            HttpMethod.Get,
            $"/api/tickets/{ticketId}/attachments/{attachmentId}/download",
            null,
            technician.Token);
        Assert.Equal(HttpStatusCode.OK, technicianDownload.StatusCode);

        var admin = await client.LoginAsync("admin@helpdesk.local", "Admin123!");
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
    public async Task Attachments_OversizedFile_ReturnsBadRequest()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);
        var oversized = new byte[10 * 1024 * 1024 + 1];

        var response = await UploadAsync(
            client,
            ticketId,
            endUser.Token,
            "grande.txt",
            "text/plain",
            oversized);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Attachments_Unauthenticated_ReturnsUnauthorized()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);
        var ticketId = await CreateTicketAsync(client, endUser.Token);

        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("testo")), "file", "nota.txt");

        var response = await client.PostAsync($"/api/tickets/{ticketId}/attachments", form);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Attachments_UnknownTicket_ReturnsNotFound()
    {
        using var client = host.Factory.CreateClient();
        var endUser = await client.RegisterAsync(NewEmail(), NewUserPassword);

        var response = await UploadAsync(
            client,
            Guid.NewGuid(),
            endUser.Token,
            "nota.txt",
            "text/plain",
            Encoding.UTF8.GetBytes("testo"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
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

    private static string NewEmail() => $"integration-{Guid.NewGuid():N}@example.com";

    private sealed record CreatedResponse(Guid Id);
}

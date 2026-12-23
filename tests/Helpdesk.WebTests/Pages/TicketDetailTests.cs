using System.Net;
using System.Text.Json;
using AngleSharp.Dom;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class TicketDetailTests : WebTestContext
{
    private const string TicketPath = "api/tickets/44444444-4444-4444-4444-444444444444";
    private const string AttachmentsPath = "api/tickets/44444444-4444-4444-4444-444444444444/attachments";

    [Fact]
    public void TicketDetail_LoadingErrorAndRetry_ShowsStates()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        var fail = true;
        Http.Handler = (request, _) =>
        {
            if (fail)
            {
                if (request.ApiPath() == TicketPath)
                {
                    return release.Task;
                }

                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
            }

            if (request.ApiPath() == TicketPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, TestData.TicketDetails()));
            }

            if (request.ApiPath() == AttachmentsPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketAttachment>()));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };

        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));

        Assert.Contains("Caricamento ticket...", cut.Markup);
        release.SetResult(TestResponses.Problem(HttpStatusCode.NotFound, detail: "Ticket non trovato."));
        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ticket non disponibile", cut.Markup);
            Assert.Contains("Ticket non trovato.", cut.Markup);
        });

        fail = false;
        cut.FindAll("button").First(button => button.TextContent.Contains("Riprova")).Click();

        cut.WaitForAssertion(() => Assert.Contains("Stampante bloccata", cut.Markup));
    }

    [Fact]
    public void TicketDetail_Transient401_ShowsErrorInsteadOfBlankPage()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        SetStoredSession(TestData.Session(
            TestData.EndUserProfile(),
            accessToken: "secret-access-token",
            refreshToken: "secret-refresh-token"));
        Http.Handler = (request, _) =>
        {
            if (request.ApiPath() == "api/auth/refresh")
            {
                throw new HttpRequestException("rete non disponibile");
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.Unauthorized));
        };

        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ticket non disponibile", cut.Markup);
            Assert.Contains("Impossibile rinnovare la sessione", cut.Markup);
            Assert.DoesNotContain("secret-access-token", cut.Markup);
            Assert.DoesNotContain("secret-refresh-token", cut.Markup);
        });
        Assert.NotNull(Js["helpdesk.session"]);
    }

    [Fact]
    public void TicketDetail_ClosedTicket_IsReadOnlyForAdmin()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var ticket = TestData.TicketDetails(
            status: TicketStatus.Closed,
            resolutionNotes: "Sostituito il rullo.",
            comments: [new TicketComment(Guid.NewGuid(), TestData.EndUserId, "Ugo Utente", "Grazie", TestData.Past)]);
        SetupTicketApi(ticket, []);
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Il ticket è chiuso", cut.Markup);
            Assert.Contains("Sostituito il rullo.", cut.Markup);
            Assert.Contains("Grazie", cut.Markup);
            Assert.Empty(cut.FindAll("form"));
            Assert.Empty(cut.FindAll("#new-comment"));
            Assert.Empty(cut.FindAll("#attachment"));
            Assert.Empty(cut.FindAll("#assignee"));
            Assert.Empty(cut.FindAll("#ticket-status"));
            Assert.DoesNotContain(
                cut.FindAll("button"),
                button => button.TextContent.Contains("Assegna") || button.TextContent.Contains("Aggiorna stato"));
        });
    }

    [Fact]
    public void TicketDetail_EndUser_DoesNotSeeManagementForms()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        SetupTicketApi(TestData.TicketDetails(), []);
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Stampante bloccata", cut.Markup);
            Assert.NotEmpty(cut.FindAll("#new-comment"));
            Assert.Empty(cut.FindAll("#assignee"));
            Assert.Empty(cut.FindAll("#ticket-status"));
        });
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.StartsWith("api/users"));
    }

    [Fact]
    public void TicketDetail_Manager_AssignsTechnicianAndValidatesSelection()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var currentTicket = TestData.TicketDetails();
        var technician = new UserSummary(
            TestData.TechnicianId,
            "tecnico@helpdesk.local",
            "Tina",
            "Tecnico",
            "Supporto",
            [AppRoles.Technician]);
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == TicketPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, currentTicket));
            }

            if (path == AttachmentsPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketAttachment>()));
            }

            if (path.StartsWith("api/users", StringComparison.Ordinal))
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, new[] { technician }));
            }

            if (path == $"{TicketPath}/assign")
            {
                currentTicket = currentTicket with
                {
                    AssignedToUserId = TestData.TechnicianId,
                    AssignedToName = "Tina Tecnico",
                    Status = TicketStatus.InProgress
                };
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#assignee")));
        Assert.Contains("Tina Tecnico", cut.Find("#assignee").TextContent);

        var assignmentForm = FindForm(cut, "#assignee");
        assignmentForm.Submit();
        cut.WaitForAssertion(() => Assert.Contains("Seleziona un tecnico.", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.EndsWith("/assign", StringComparison.Ordinal));

        cut.Find("#assignee").Change(TestData.TechnicianId.ToString());
        assignmentForm.Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Ticket assegnato a Tina Tecnico.", cut.Markup);
            Assert.Contains("Tina Tecnico", cut.Markup);
        });
        var assignRequest = Http.Requests.Last(request => request.PathAndQuery.EndsWith("/assign", StringComparison.Ordinal));
        Assert.Equal("PUT", assignRequest.Method);
        using var document = JsonDocument.Parse(assignRequest.Body!);
        Assert.Equal(TestData.TechnicianId.ToString(), document.RootElement.GetProperty("technicianUserId").GetString());
    }

    [Fact]
    public void TicketDetail_AssignmentToCurrentTechnician_ShowsValidationError()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var ticket = TestData.TicketDetails(assignedToName: "Tina Tecnico");
        SetupTicketApi(ticket, []);
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#assignee")));
        cut.Find("#assignee").Change(TestData.TechnicianId.ToString());

        FindForm(cut, "#assignee").Submit();

        cut.WaitForAssertion(() =>
            Assert.Contains("Il ticket è già assegnato a questo tecnico.", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.EndsWith("/assign", StringComparison.Ordinal));
    }

    [Fact]
    public void TicketDetail_StatusUpdate_RequiresResolutionNotesAndSendsNotes()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var currentTicket = TestData.TicketDetails(status: TicketStatus.InProgress);
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == TicketPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, currentTicket));
            }

            if (path == AttachmentsPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketAttachment>()));
            }

            if (path.StartsWith("api/users", StringComparison.Ordinal))
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<UserSummary>()));
            }

            if (path == $"{TicketPath}/status")
            {
                currentTicket = currentTicket with
                {
                    Status = TicketStatus.Resolved,
                    ResolutionNotes = "Risolto sostituendo il rullo."
                };
                return Task.FromResult(TestResponses.Empty(HttpStatusCode.NoContent));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#ticket-status")));

        cut.Find("#ticket-status").Change("Resolved");
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".required-mark")));

        var statusForm = FindForm(cut, "#ticket-status");
        statusForm.Submit();
        cut.WaitForAssertion(() =>
            Assert.Contains("Indica le note di risoluzione per risolvere o chiudere il ticket.", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.EndsWith("/status", StringComparison.Ordinal));

        cut.Find("#resolution-notes").Input("Risolto sostituendo il rullo.");
        statusForm.Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Stato aggiornato: Risolto.", cut.Markup);
            Assert.Contains("Risolto sostituendo il rullo.", cut.Markup);
        });
        var statusRequest = Http.Requests.Last(request => request.PathAndQuery.EndsWith("/status", StringComparison.Ordinal));
        using var document = JsonDocument.Parse(statusRequest.Body!);
        Assert.Equal(3, document.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Risolto sostituendo il rullo.", document.RootElement.GetProperty("resolutionNotes").GetString());
    }

    [Fact]
    public void TicketDetail_ExistingResolutionNotes_ArePrefilledAndNotRequired()
    {
        UseTestAuthorization("Ada Admin", AppRoles.Admin);
        var ticket = TestData.TicketDetails(
            status: TicketStatus.Resolved,
            resolutionNotes: "Nota già presente.");
        SetupTicketApi(ticket, []);
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Nota già presente.", cut.Markup);
            var notes = cut.Find("#resolution-notes");
            Assert.Equal("Nota già presente.", notes.GetAttribute("value") ?? notes.TextContent);
            Assert.Empty(cut.FindAll(".required-mark"));
        });
    }

    [Fact]
    public void TicketDetail_Comment_ValidatesEmptyAndSubmits()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var currentTicket = TestData.TicketDetails();
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == TicketPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, currentTicket));
            }

            if (path == AttachmentsPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, Array.Empty<TicketAttachment>()));
            }

            if (path == $"{TicketPath}/comments")
            {
                currentTicket = currentTicket with
                {
                    Comments = [new TicketComment(Guid.NewGuid(), TestData.EndUserId, "Ugo Utente", "Aggiornamento", TestData.Past)]
                };
                return Task.FromResult(TestResponses.Json(HttpStatusCode.Created, new CreatedId(Guid.NewGuid())));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
        var cut = Render<TicketDetail>(parameters => parameters.Add(page => page.Id, TestData.TicketId));
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("#new-comment")));

        var commentForm = FindForm(cut, "#new-comment");
        commentForm.Submit();
        cut.WaitForAssertion(() => Assert.Contains("Il commento non può essere vuoto.", cut.Markup));
        Assert.DoesNotContain(Http.Requests, request => request.PathAndQuery.EndsWith("/comments", StringComparison.Ordinal));

        cut.Find("#new-comment").Input("Aggiornamento");
        commentForm.Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Commento aggiunto.", cut.Markup);
            Assert.Contains("Aggiornamento", cut.Markup);
        });
        var commentRequest = Http.Requests.Last(request => request.PathAndQuery.EndsWith("/comments", StringComparison.Ordinal));
        using var document = JsonDocument.Parse(commentRequest.Body!);
        Assert.Equal("Aggiornamento", document.RootElement.GetProperty("body").GetString());
    }

    private void SetupTicketApi(TicketDetails ticket, IReadOnlyList<TicketAttachment> attachments)
    {
        Http.Handler = (request, _) =>
        {
            var path = request.ApiPath();
            if (path == TicketPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, ticket));
            }

            if (path == AttachmentsPath)
            {
                return Task.FromResult(TestResponses.Json(HttpStatusCode.OK, attachments));
            }

            if (path.StartsWith("api/users", StringComparison.Ordinal))
            {
                return Task.FromResult(TestResponses.Json(
                    HttpStatusCode.OK,
                    new[]
                    {
                        new UserSummary(
                            TestData.TechnicianId,
                            "tecnico@helpdesk.local",
                            "Tina",
                            "Tecnico",
                            "Supporto",
                            [AppRoles.Technician])
                    }));
            }

            return Task.FromResult(TestResponses.Empty(HttpStatusCode.NotFound));
        };
    }

    private static IElement FindForm<TComponent>(IRenderedComponent<TComponent> cut, string selector)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
        => cut.FindAll("form").First(form => form.QuerySelector(selector) is not null);
}

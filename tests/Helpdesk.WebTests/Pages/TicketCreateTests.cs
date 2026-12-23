using System.Net;
using System.Text.Json;
using Helpdesk.Web.Models;
using Helpdesk.Web.Pages;
using Helpdesk.WebTests.Infrastructure;

namespace Helpdesk.WebTests.Pages;

public sealed class TicketCreateTests : WebTestContext
{
    [Fact]
    public void TicketCreate_ClientValidation_EmptyForm_ShowsRequiredErrorsAndNoRequest()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var cut = Render<TicketCreate>();

        cut.Find("form").Submit();

        Assert.Contains("Il titolo è obbligatorio.", cut.Markup);
        Assert.Contains("La descrizione è obbligatoria.", cut.Markup);
        Assert.Empty(Http.Requests);
    }

    [Fact]
    public void TicketCreate_ServerFieldErrors_ShowsFieldErrorsAndStaysOnPage()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        Http.Handler = (request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("api/tickets", request.ApiPath());
            return Task.FromResult(TestResponses.Problem(
                HttpStatusCode.BadRequest,
                title: "Validation failed",
                errors: new Dictionary<string, string[]>
                {
                    ["Title"] = ["Il titolo contiene caratteri non validi."],
                    ["Description"] = ["La descrizione è troppo generica."],
                    ["Priority"] = ["Priorità non valida."]
                }));
        };
        var cut = Render<TicketCreate>();
        FillTicket(cut, "Stampante rotta", "Non funziona", TicketPriority.High);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Il titolo contiene caratteri non validi.", cut.Markup);
            Assert.Contains("La descrizione è troppo generica.", cut.Markup);
            Assert.Contains("Priorità non valida.", cut.Markup);
            Assert.Contains("Controlla i campi evidenziati e riprova.", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
            Assert.False(cut.Find("button[type=submit]").HasAttribute("disabled"));
        });
        Assert.Single(Http.Requests);
    }

    [Fact]
    public async Task TicketCreate_DoubleSubmit_SendsOneRequestAndNavigatesOnce()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        var ticketId = TestData.TicketId;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        Http.Handler = (_, _) =>
        {
            started.TrySetResult();
            return release.Task;
        };
        var cut = Render<TicketCreate>();
        FillTicket(cut, "Stampante rotta", "Non funziona", TicketPriority.High);

        var form = cut.Find("form");
        var firstSubmit = form.SubmitAsync(new EventArgs());
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cut.WaitForAssertion(() => Assert.True(cut.Find("button[type=submit]").HasAttribute("disabled")));
        var secondSubmit = form.SubmitAsync(new EventArgs());
        release.SetResult(TestResponses.Json(HttpStatusCode.Created, new CreatedId(ticketId)));

        await Task.WhenAll(firstSubmit, secondSubmit).WaitAsync(TimeSpan.FromSeconds(5));

        cut.WaitForAssertion(() => Assert.Equal($"http://localhost/tickets/{ticketId}", Navigation.Uri));
        Assert.Single(Http.Requests);
        var body = Http.Requests[0].Body;
        Assert.NotNull(body);
        using var document = JsonDocument.Parse(body);
        Assert.Equal("Stampante rotta", document.RootElement.GetProperty("title").GetString());
        Assert.Equal("Non funziona", document.RootElement.GetProperty("description").GetString());
        Assert.Equal(2, document.RootElement.GetProperty("priority").GetInt32());
    }

    [Fact]
    public void TicketCreate_NetworkError_ShowsActionableMessage()
    {
        UseTestAuthorization("Ugo Utente", AppRoles.EndUser);
        Http.Handler = (_, _) => throw new HttpRequestException("rete non disponibile");
        var cut = Render<TicketCreate>();
        FillTicket(cut, "Stampante rotta", "Non funziona", TicketPriority.Low);

        cut.Find("form").Submit();

        cut.WaitForAssertion(() =>
        {
            Assert.Contains("Impossibile contattare l'API", cut.Markup);
            Assert.Equal("http://localhost/", Navigation.Uri);
        });
    }

    private static void FillTicket(
        IRenderedComponent<TicketCreate> cut,
        string title,
        string description,
        TicketPriority priority)
    {
        cut.Find("#title").Change(title);
        cut.Find("#description").Change(description);
        cut.Find("#priority").Change(priority.ToString());
    }
}

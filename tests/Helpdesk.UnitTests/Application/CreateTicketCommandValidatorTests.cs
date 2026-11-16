using Helpdesk.Application.Tickets.Commands.CreateTicket;
using Helpdesk.Domain.Enums;

namespace Helpdesk.UnitTests.Application;

public class CreateTicketCommandValidatorTests
{
    private readonly CreateTicketCommandValidator _validator = new();

    [Fact]
    public void ValidCommand_ShouldPass()
    {
        var result = _validator.Validate(new CreateTicketCommand(
            "VPN non funziona",
            "Errore di autenticazione.",
            TicketPriority.High));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("", "Descrizione valida")]
    [InlineData("Titolo valido", "")]
    public void EmptyFields_ShouldFail(string title, string description)
    {
        var result = _validator.Validate(new CreateTicketCommand(title, description, TicketPriority.Low));

        Assert.False(result.IsValid);
    }
}

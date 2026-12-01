using Helpdesk.Application.Audit.Queries.GetAuditEvents;

namespace Helpdesk.UnitTests.Application;

public class GetAuditEventsQueryValidatorTests
{
    private readonly GetAuditEventsQueryValidator _validator = new();

    [Fact]
    public void ValidQuery_ShouldPass()
    {
        var result = _validator.Validate(new GetAuditEventsQuery(Page: 2, PageSize: 50));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void PageBelowMinimum_ShouldFail()
    {
        var result = _validator.Validate(new GetAuditEventsQuery(Page: 0));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void PageSizeAboveMaximum_ShouldFail()
    {
        var result = _validator.Validate(new GetAuditEventsQuery(PageSize: 101));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void FromAfterTo_ShouldFail()
    {
        var result = _validator.Validate(new GetAuditEventsQuery(
            FromUtc: new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero),
            ToUtc: new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));

        Assert.False(result.IsValid);
    }
}

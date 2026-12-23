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

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(1000000)]
    public void PageAboveLastPossible_IsStillStructurallyValid(int page)
    {
        var result = _validator.Validate(new GetAuditEventsQuery(Page: page));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    public void PageSizeOutsideRange_ShouldFail(int pageSize)
    {
        var result = _validator.Validate(new GetAuditEventsQuery(PageSize: pageSize));

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void PageSizeWithinRange_IsValid(int pageSize)
    {
        var result = _validator.Validate(new GetAuditEventsQuery(PageSize: pageSize));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void FromEqualTo_IsValid()
    {
        var instant = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        var result = _validator.Validate(new GetAuditEventsQuery(FromUtc: instant, ToUtc: instant));

        Assert.True(result.IsValid);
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

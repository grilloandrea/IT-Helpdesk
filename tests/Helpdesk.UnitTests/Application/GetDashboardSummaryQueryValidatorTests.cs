using Helpdesk.Application.Dashboard.Queries.GetDashboardSummary;

namespace Helpdesk.UnitTests.Application;

public class GetDashboardSummaryQueryValidatorTests
{
    private readonly GetDashboardSummaryQueryValidator _validator = new();

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(GetDashboardSummaryQueryValidator.MaxInactiveDays)]
    public void Validate_InactiveDaysInRange_IsValid(int inactiveDays)
    {
        var result = _validator.Validate(new GetDashboardSummaryQuery(inactiveDays));

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(GetDashboardSummaryQueryValidator.MaxInactiveDays + 1)]
    [InlineData(int.MaxValue)]
    public void Validate_InactiveDaysOutOfRange_IsInvalid(int inactiveDays)
    {
        var result = _validator.Validate(new GetDashboardSummaryQuery(inactiveDays));

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Equal(nameof(GetDashboardSummaryQuery.InactiveDays), error.PropertyName);
        Assert.Contains("1 e 3650", error.ErrorMessage);
    }
}

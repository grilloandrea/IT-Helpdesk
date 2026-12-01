using Helpdesk.Application.Common.Audit;

namespace Helpdesk.UnitTests.Application;

public class AuditMetadataTests
{
    [Fact]
    public void Create_WithValues_SerializesJsonAndOmitsEmptyValues()
    {
        var metadata = AuditMetadata.Create(new Dictionary<string, string?>
        {
            ["priority"] = "High",
            ["status"] = "New",
            ["empty"] = "   ",
            ["missing"] = null
        });

        Assert.NotNull(metadata);
        Assert.Contains("\"priority\":\"High\"", metadata);
        Assert.Contains("\"status\":\"New\"", metadata);
        Assert.DoesNotContain("empty", metadata);
        Assert.DoesNotContain("missing", metadata);
    }

    [Fact]
    public void Create_WithOnlyEmptyValues_ReturnsNull()
    {
        var metadata = AuditMetadata.Create(new Dictionary<string, string?>
        {
            ["empty"] = " ",
            ["missing"] = null
        });

        Assert.Null(metadata);
    }
}

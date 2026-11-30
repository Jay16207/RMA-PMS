using System.Text.RegularExpressions;
using CaPms.Domain.Enums;

namespace CaPms.UnitTests;

public partial class IndianComplianceValidationTests
{
    [GeneratedRegex("^[A-Z]{5}[0-9]{4}[A-Z]$")]
    private static partial Regex PanRegex();

    [GeneratedRegex("^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$")]
    private static partial Regex GstinRegex();

    [Theory]
    [InlineData("AAACT0001A", true)]
    [InlineData("AABFS0002B", true)]
    [InlineData("invalid", false)]
    [InlineData("1234567890", false)]
    public void PanValidation_ShouldMatchIndianFormat(string pan, bool expected)
    {
        Assert.Equal(expected, PanRegex().IsMatch(pan));
    }

    [Theory]
    [InlineData("24AAACT0001A1Z5", true)]
    [InlineData("27AABFS0002B1Z2", true)]
    [InlineData("24AAACT0001A1", false)]
    [InlineData("XXAAACT0001A1Z5", false)]
    public void GstinValidation_ShouldMatch15CharFormat(string gstin, bool expected)
    {
        Assert.Equal(expected, GstinRegex().IsMatch(gstin));
    }

    [Fact]
    public void TaskStatusEnum_ShouldContainAll12Statuses()
    {
        Assert.Equal(12, Enum.GetValues<TaskStatusEnum>().Length);
    }

    [Fact]
    public void InvoiceStatusEnum_ShouldContainAll9Statuses()
    {
        Assert.Equal(9, Enum.GetValues<InvoiceStatus>().Length);
    }
}

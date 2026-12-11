using RentAgency.Cli.Domain;

namespace RentAgency.Tests.Housing;

public class ListingModerationTests
{
    [Theory]
    [InlineData(ModerationResult.ReturnedForRevision)]
    [InlineData(ModerationResult.Rejected)]
    public void NonApprovalDecisionRequiresRemarks(ModerationResult result)
    {
        var listing = new Listing(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingDraft(
                new HousingDraft("Адрес", "Описание", "Условия"),
                45_000m,
                2,
                50,
                DateOnly.FromDateTime(DateTime.UtcNow),
                []),
            DateTime.UtcNow);

        Assert.Throws<ValidationException>(() =>
            listing.Moderate(Guid.NewGuid(), result, null, DateTime.UtcNow));
    }
}

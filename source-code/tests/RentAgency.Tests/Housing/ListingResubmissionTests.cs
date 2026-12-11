using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Tests.Housing;

public class ListingResubmissionTests
{
    [Fact]
    public void ResubmittingPublishedListingDoesNotPartiallyUpdateHousing()
    {
        var database = new InMemoryDatabase();
        var trace = new SilentTrace();
        var ownerId = Guid.NewGuid();
        var housing = new RentAgency.Cli.Domain.Housing(Guid.NewGuid(), ownerId, Draft("Исходный адрес"));
        var listing = new Listing(Guid.NewGuid(), ownerId, housing.Id, ListingDraft(), DateTime.UtcNow);
        listing.Moderate(Guid.NewGuid(), ModerationResult.Approved, null, DateTime.UtcNow);
        database.Housings.Add(housing.Id, housing);
        database.Listings.Add(listing.Id, listing);
        var users = new UserDirectory(database, trace);
        users.Add(new User(ownerId, "Владелец", UserRole.Owner));
        var service = new ListingService(
            new HousingStorage(database, trace),
            new ListingStorage(database, trace),
            users,
            trace);

        Assert.Throws<ConflictException>(() => service.Resubmit(ownerId, listing.Id, ListingDraft("Новый адрес")));
        Assert.Equal("Исходный адрес", housing.Address);
    }

    private static HousingDraft Draft(string address) => new(address, "Описание", "Условия");

    private static ListingDraft ListingDraft(string address = "Исходный адрес") => new(
        Draft(address),
        45_000m,
        2,
        50,
        DateOnly.FromDateTime(DateTime.UtcNow),
        []);

    private sealed class SilentTrace : IExecutionTrace
    {
        public void Write(string entry) { }
    }
}

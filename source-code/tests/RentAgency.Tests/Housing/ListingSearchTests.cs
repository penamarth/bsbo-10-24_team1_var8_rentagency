using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Tests.Housing;

public class ListingSearchTests
{
    [Fact]
    public void SearchUsesStrategyAfterApplyingSearchFilters()
    {
        var database = new InMemoryDatabase();
        var trace = new ConsoleExecutionTrace(TextWriter.Null);
        var housingStorage = new HousingStorage(database, trace);
        var listingStorage = new ListingStorage(database, trace);
        var search = new ListingService(housingStorage, listingStorage, new UserDirectory(database, trace), trace);
        var firstMatch = AddListing(housingStorage, listingStorage, "Улица Ленина", 50_000m, 2, published: true);
        var secondMatch = AddListing(housingStorage, listingStorage, "Проспект Ленина", 40_000m, 3, published: true);
        _ = AddListing(housingStorage, listingStorage, "Улица Ленина", 20_000m, 4, published: false);
        _ = AddListing(housingStorage, listingStorage, "Улица Ленина", 80_000m, 4, published: true);
        _ = AddListing(housingStorage, listingStorage, "Улица Ленина", 40_000m, 1, published: true);
        _ = AddListing(housingStorage, listingStorage, "Садовая улица", 30_000m, 4, published: true);
        var strategy = new RecordingStrategy();

        var result = search.Search(new SearchCriteria("Ленина", 60_000m, 2), strategy);

        Assert.Equal(2, strategy.Received.Count);
        Assert.Contains(firstMatch, strategy.Received);
        Assert.Contains(secondMatch, strategy.Received);
        Assert.Same(strategy.Sorted, result);
    }

    private static Listing AddListing(
        HousingStorage housingStorage,
        ListingStorage listingStorage,
        string address,
        decimal price,
        int rooms,
        bool published)
    {
        var ownerId = Guid.NewGuid();
        var draft = new HousingDraft(address, "Описание", "Условия");
        var housing = new RentAgency.Cli.Domain.Housing(Guid.NewGuid(), ownerId, draft);
        housingStorage.Add(housing);
        var createdAt = new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var listing = new Listing(Guid.NewGuid(), ownerId, housing.Id,
            new ListingDraft(draft, price, rooms, 50, DateOnly.FromDateTime(createdAt), []),
            createdAt);
        if (published)
            listing.Moderate(Guid.NewGuid(), ModerationResult.Approved, null, createdAt.AddDays(1));
        listingStorage.Add(listing);
        return listing;
    }

    private sealed class RecordingStrategy : IListingSortStrategy
    {
        public string DisplayName => "Запись";
        public IReadOnlyList<Listing> Received { get; private set; } = [];
        public IReadOnlyList<Listing> Sorted { get; private set; } = [];

        public IReadOnlyList<Listing> Sort(IReadOnlyList<Listing> listings)
        {
            Received = listings.ToArray();
            Sorted = Received.Reverse().ToArray();
            return Sorted;
        }
    }
}

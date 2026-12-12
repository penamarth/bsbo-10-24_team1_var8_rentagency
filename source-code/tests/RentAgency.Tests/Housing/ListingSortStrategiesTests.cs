using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;

namespace RentAgency.Tests.Housing;

public class ListingSortStrategiesTests
{
    private static readonly DateTime Oldest = new(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void StrategiesSortByPrimaryKeyAndTieBreakers()
    {
        var one = CreateListing(1, 45_000m, 2, Oldest);
        var two = CreateListing(2, 35_000m, 1, Oldest.AddDays(2));
        var three = CreateListing(3, 55_000m, 3, Oldest.AddDays(1));
        var four = CreateListing(4, 35_000m, 2, Oldest.AddDays(2));
        Listing[] listings = [one, two, three, four];

        Assert.Equal([four.Id, two.Id, one.Id, three.Id],
            new CheapestFirstStrategy().Sort(listings).Select(listing => listing.Id));
        Assert.Equal([two.Id, four.Id, three.Id, one.Id],
            new NewestFirstStrategy().Sort(listings).Select(listing => listing.Id));
        Assert.Equal([three.Id, four.Id, one.Id, two.Id],
            new MostRoomsFirstStrategy().Sort(listings).Select(listing => listing.Id));
    }

    [Fact]
    public void StrategiesHandleEmptyAndDoNotMutateInput()
    {
        var strategies = new IListingSortStrategy[]
        {
            new CheapestFirstStrategy(),
            new NewestFirstStrategy(),
            new MostRoomsFirstStrategy()
        };
        IReadOnlyList<Listing> empty = [];
        var listings = new[]
        {
            CreateListing(3, 55_000m, 3, Oldest.AddDays(1)),
            CreateListing(1, 45_000m, 2, Oldest),
            CreateListing(2, 35_000m, 1, Oldest.AddDays(2))
        };
        var originalOrder = listings.Select(listing => listing.Id).ToArray();

        foreach (var strategy in strategies)
        {
            Assert.Empty(strategy.Sort(empty));
            _ = strategy.Sort(listings);
            Assert.Equal(originalOrder, listings.Select(listing => listing.Id));
        }
    }

    private static Listing CreateListing(int id, decimal price, int rooms, DateTime createdAt) =>
        new(
            Guid.Parse($"00000000-0000-0000-0000-{id:D12}"),
            Guid.NewGuid(),
            Guid.NewGuid(),
            new ListingDraft(
                new HousingDraft($"Адрес {id}", "Описание", "Условия"),
                price,
                rooms,
                50,
                DateOnly.FromDateTime(createdAt),
                []),
            createdAt);
}

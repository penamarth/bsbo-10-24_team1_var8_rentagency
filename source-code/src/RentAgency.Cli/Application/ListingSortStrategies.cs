using RentAgency.Cli.Domain;

namespace RentAgency.Cli.Application;

public interface IListingSortStrategy
{
    string DisplayName { get; }
    IReadOnlyList<Listing> Sort(IReadOnlyList<Listing> listings);
}

public sealed class CheapestFirstStrategy : IListingSortStrategy
{
    public string DisplayName => "Сначала дешевле";

    public IReadOnlyList<Listing> Sort(IReadOnlyList<Listing> listings) =>
        listings
            .OrderBy(listing => listing.Price)
            .ThenByDescending(listing => listing.Rooms)
            .ThenBy(listing => listing.Id)
            .ToArray();
}

public sealed class NewestFirstStrategy : IListingSortStrategy
{
    public string DisplayName => "Сначала новые";

    public IReadOnlyList<Listing> Sort(IReadOnlyList<Listing> listings) =>
        listings
            .OrderByDescending(listing => listing.CreatedAt)
            .ThenBy(listing => listing.Price)
            .ThenBy(listing => listing.Id)
            .ToArray();
}

public sealed class MostRoomsFirstStrategy : IListingSortStrategy
{
    public string DisplayName => "Больше комнат";

    public IReadOnlyList<Listing> Sort(IReadOnlyList<Listing> listings) =>
        listings
            .OrderByDescending(listing => listing.Rooms)
            .ThenBy(listing => listing.Price)
            .ThenBy(listing => listing.Id)
            .ToArray();
}

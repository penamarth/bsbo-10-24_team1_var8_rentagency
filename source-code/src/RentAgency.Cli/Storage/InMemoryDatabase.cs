using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;

namespace RentAgency.Cli.Storage;

public sealed class InMemoryDatabase
{
    public Dictionary<Guid, User> Users { get; } = [];
    public Dictionary<Guid, Housing> Housings { get; } = [];
    public Dictionary<Guid, Listing> Listings { get; } = [];
    public Dictionary<Guid, RentalRequest> Requests { get; } = [];
    public Dictionary<Guid, RentalAgreement> Agreements { get; } = [];
    public Dictionary<Guid, Complaint> Complaints { get; } = [];
}

public sealed class UserDirectory(InMemoryDatabase database, IExecutionTrace trace) : IUserLookup
{
    public void Add(User user)
    {
        trace.Write($"CALL {nameof(UserDirectory)}.{nameof(Add)}");
        database.Users.Add(user.Id, user);
    }

    public User Get(Guid id)
    {
        trace.Write($"CALL {nameof(UserDirectory)}.{nameof(Get)}");
        return database.Users.TryGetValue(id, out var user) ? user : throw new NotFoundException("Пользователь не найден.");
    }

    public UserRole GetRole(Guid id)
    {
        trace.Write($"CALL {nameof(UserDirectory)}.{nameof(GetRole)}");
        return Get(id).Role;
    }

    public void RequireRole(Guid id, UserRole role)
    {
        trace.Write($"CALL {nameof(UserDirectory)}.{nameof(RequireRole)}");
        if (Get(id).Role != role) throw new ForbiddenException();
    }
}

public sealed class HousingStorage(InMemoryDatabase database, IExecutionTrace trace)
{
    public void Add(Housing housing)
    {
        trace.Write($"CALL {nameof(HousingStorage)}.{nameof(Add)}");
        database.Housings.Add(housing.Id, housing);
    }

    public Housing Get(Guid id)
    {
        trace.Write($"CALL {nameof(HousingStorage)}.{nameof(Get)}");
        return database.Housings.TryGetValue(id, out var housing) ? housing : throw new NotFoundException("Жильё не найдено.");
    }

    public IReadOnlyList<Housing> Filter(HousingCriteria criteria)
    {
        trace.Write($"CALL {nameof(HousingStorage)}.{nameof(Filter)}");
        return database.Housings.Values
            .Where(h => string.IsNullOrWhiteSpace(criteria.AddressContains) || h.Address.Contains(criteria.AddressContains, StringComparison.OrdinalIgnoreCase))
            .OrderBy(h => h.Address)
            .ToArray();
    }
}

public interface IListingStorage
{
    void Add(Listing listing);
    void Save(Listing listing);
    Listing Get(Guid id);
    IReadOnlyList<Listing> SearchPublished(SearchCriteria criteria);
    IReadOnlyList<Listing> GetForModeration();
}

public sealed class ListingStorage(InMemoryDatabase database, IExecutionTrace trace) : IListingStorage
{
    public void Add(Listing listing)
    {
        trace.Write($"CALL {nameof(ListingStorage)}.{nameof(Add)}");
        database.Listings.Add(listing.Id, listing);
    }

    public void Save(Listing listing)
    {
        trace.Write($"CALL {nameof(ListingStorage)}.{nameof(Save)}");
        if (!database.Listings.ContainsKey(listing.Id)) throw new NotFoundException("Объявление не найдено.");
        database.Listings[listing.Id] = listing;
    }

    public Listing Get(Guid id)
    {
        trace.Write($"CALL {nameof(ListingStorage)}.{nameof(Get)}");
        return database.Listings.TryGetValue(id, out var listing) ? listing : throw new NotFoundException("Объявление не найдено.");
    }

    public IReadOnlyList<Listing> GetForModeration()
    {
        trace.Write($"CALL {nameof(ListingStorage)}.{nameof(GetForModeration)}");
        return database.Listings.Values
            .Where(listing => listing.Status == ListingStatus.OnModeration)
            .OrderBy(listing => listing.CreatedAt)
            .ToArray();
    }

    public IReadOnlyList<Listing> SearchPublished(SearchCriteria criteria)
    {
        trace.Write($"CALL {nameof(ListingStorage)}.{nameof(SearchPublished)}");
        return database.Listings.Values
            .Where(listing => listing.Status == ListingStatus.Published)
            .Where(listing => criteria.MaximumPrice is null || listing.Price <= criteria.MaximumPrice)
            .Where(listing => criteria.MinimumRooms is null || listing.Rooms >= criteria.MinimumRooms)
            .Where(listing => string.IsNullOrWhiteSpace(criteria.AddressContains)
                || database.Housings[listing.HousingId].Address.Contains(criteria.AddressContains, StringComparison.OrdinalIgnoreCase))
            .OrderBy(listing => listing.Price)
            .ToArray();
    }
}

public sealed class RentalStorage(InMemoryDatabase database, IExecutionTrace trace)
{
    public void Add(RentalRequest request)
    {
        trace.Write($"CALL {nameof(RentalStorage)}.{nameof(Add)}");
        database.Requests.Add(request.Id, request);
    }

    public RentalRequest GetRequest(Guid id)
    {
        trace.Write($"CALL {nameof(RentalStorage)}.{nameof(GetRequest)}");
        return database.Requests.TryGetValue(id, out var request) ? request : throw new NotFoundException("Заявка не найдена.");
    }

    public IReadOnlyList<RentalRequest> ForListing(Guid listingId)
    {
        trace.Write($"CALL {nameof(RentalStorage)}.{nameof(ForListing)}");
        return database.Requests.Values.Where(r => r.ListingId == listingId).ToArray();
    }

    public RentalAgreement GetAgreement(Guid id)
    {
        trace.Write($"CALL {nameof(RentalStorage)}.{nameof(GetAgreement)}");
        return database.Agreements.TryGetValue(id, out var agreement) ? agreement : throw new NotFoundException("Договорённость не найдена.");
    }

    public void Save(RentalRequest request)
    {
        trace.Write($"CALL {nameof(RentalStorage)}.{nameof(Save)}");
        database.Requests[request.Id] = request;
        if (request.Agreement is not null) database.Agreements[request.Agreement.Id] = request.Agreement;
    }

    public void Save(RentalAgreement agreement)
    {
        trace.Write($"CALL {nameof(RentalStorage)}.{nameof(Save)}");
        database.Agreements[agreement.Id] = agreement;
    }
}

public sealed class ComplaintStorage(InMemoryDatabase database, IExecutionTrace trace)
{
    public void Add(Complaint complaint)
    {
        trace.Write($"CALL {nameof(ComplaintStorage)}.{nameof(Add)}");
        database.Complaints.Add(complaint.Id, complaint);
    }

    public Complaint Get(Guid id)
    {
        trace.Write($"CALL {nameof(ComplaintStorage)}.{nameof(Get)}");
        return database.Complaints.TryGetValue(id, out var complaint) ? complaint : throw new NotFoundException("Жалоба не найдена.");
    }

    public void Save(Complaint complaint)
    {
        trace.Write($"CALL {nameof(ComplaintStorage)}.{nameof(Save)}");
        database.Complaints[complaint.Id] = complaint;
    }
}

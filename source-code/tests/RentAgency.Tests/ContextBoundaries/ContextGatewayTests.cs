using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Tests.ContextBoundaries;

public class ContextGatewayTests
{
    [Fact]
    public void RequestServiceBuildsRequestFromPublishedListingReference()
    {
        var database = new InMemoryDatabase();
        var trace = new SilentTrace();
        var users = new UserDirectory(database, trace);
        var tenantId = Guid.NewGuid();
        var listingId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();
        users.Add(new User(tenantId, "Арендатор", UserRole.Tenant));
        var listingGateway = new StubListingGateway(listingId, ownerId);
        var rentalStorage = new RentalStorage(database, trace);
        var requests = new RequestService(rentalStorage, listingGateway, users, trace);

        var requestId = requests.Submit(
            tenantId,
            listingId,
            new CreateRentalRequest("Хочу посмотреть жильё.", new DateOnly(2030, 1, 1), new DateOnly(2030, 2, 1)));

        var request = rentalStorage.GetRequest(requestId);
        Assert.Equal(listingId, request.ListingId);
        Assert.Equal(ownerId, request.OwnerId);
    }

    [Fact]
    public void ComplaintRejectsListingUnknownToListingsContext()
    {
        var database = new InMemoryDatabase();
        var trace = new SilentTrace();
        var users = new UserDirectory(database, trace);
        var reporterId = Guid.NewGuid();
        users.Add(new User(reporterId, "Арендатор", UserRole.Tenant));
        var complaints = new ComplaintService(
            new ComplaintStorage(database, trace),
            CreateListingService(database, users, trace),
            users,
            trace);

        Assert.Throws<NotFoundException>(() =>
            complaints.Submit(reporterId, Guid.NewGuid(), null, "Проверить объявление."));
        Assert.Empty(database.Complaints);
    }

    [Fact]
    public void ComplaintRejectsUserUnknownToAccountsContext()
    {
        var database = new InMemoryDatabase();
        var trace = new SilentTrace();
        var users = new UserDirectory(database, trace);
        var reporterId = Guid.NewGuid();
        users.Add(new User(reporterId, "Арендатор", UserRole.Tenant));
        var complaints = new ComplaintService(
            new ComplaintStorage(database, trace),
            CreateListingService(database, users, trace),
            users,
            trace);

        Assert.Throws<NotFoundException>(() =>
            complaints.Submit(reporterId, null, Guid.NewGuid(), "Проверить пользователя."));
        Assert.Empty(database.Complaints);
    }

    private static ListingService CreateListingService(
        InMemoryDatabase database,
        UserDirectory users,
        IExecutionTrace trace) =>
        new(new HousingStorage(database, trace), new ListingStorage(database, trace), users, trace);

    private sealed class StubListingGateway(Guid existingListingId, Guid ownerId) : IListingGateway
    {
        public PublishedListingReference GetPublishedReference(Guid listingId)
        {
            if (listingId != existingListingId)
                throw new NotFoundException("Объявление не найдено.");
            return new PublishedListingReference(existingListingId, ownerId);
        }

        public void EnsureExists(Guid listingId)
        {
            if (listingId != existingListingId)
                throw new NotFoundException("Объявление не найдено.");
        }

        public void MarkRented(Guid listingId) => EnsureExists(listingId);
    }

    private sealed class SilentTrace : IExecutionTrace
    {
        public void Write(string entry) { }
    }
}

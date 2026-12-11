using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Tests.Complaints;

public class ComplaintSubmissionTests
{
    [Fact]
    public void ReporterCannotTargetThemself()
    {
        var database = new InMemoryDatabase();
        var trace = new SilentTrace();
        var users = new UserDirectory(database, trace);
        var reporter = new User(Guid.NewGuid(), "Арендатор", UserRole.Tenant);
        users.Add(reporter);
        var listingService = new ListingService(
            new HousingStorage(database, trace),
            new ListingStorage(database, trace),
            users,
            trace);
        var complaints = new ComplaintService(
            new ComplaintStorage(database, trace),
            listingService,
            users,
            trace);

        Assert.Throws<ValidationException>(() =>
            complaints.Submit(reporter.Id, null, reporter.Id, "Жалоба на самого себя."));
    }

    private sealed class SilentTrace : IExecutionTrace
    {
        public void Write(string entry) { }
    }
}

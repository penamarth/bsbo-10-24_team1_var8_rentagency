using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Cli.Scenarios;

public sealed record ScenarioResult(
    int HousingCount,
    ListingStatus ListingStatus,
    RequestStatus RequestStatus,
    AgreementStatus AgreementStatus,
    int MessageCount,
    int ReviewCount,
    ComplaintStatus ComplaintStatus);

public sealed class ScenarioRunner(IExecutionTrace trace)
{
    public ScenarioResult Run()
    {
        var database = new InMemoryDatabase();
        var users = new UserDirectory(database, trace);
        var housingStorage = new HousingStorage(database, trace);
        var listingStorage = new ListingStorage(database, trace);
        var rentalStorage = new RentalStorage(database, trace);
        var complaintStorage = new ComplaintStorage(database, trace);

        var ownerId = Guid.Parse("10000000-0000-0000-0000-000000000001");
        var tenantId = Guid.Parse("10000000-0000-0000-0000-000000000002");
        var moderatorId = Guid.Parse("10000000-0000-0000-0000-000000000003");
        users.Add(new User(ownerId, "Анна", UserRole.Owner));
        users.Add(new User(tenantId, "Илья", UserRole.Tenant));
        users.Add(new User(moderatorId, "Модератор", UserRole.Moderator));

        var listingService = new ListingService(housingStorage, listingStorage, users, trace);
        var requestService = new RequestService(rentalStorage, listingService, users, trace);
        var rentalService = new RentalService(rentalStorage, trace);
        var complaintService = new ComplaintService(complaintStorage, listingService, users, trace);
        var system = new RentAgencySystem(listingService, requestService, rentalService, complaintService, trace);

        trace.Write("UC-01 Размещение жилья и объявления");
        var listingId = system.SubmitListing(ownerId, new ListingDraft(
            new HousingDraft("ул. Нахлебная, 10", "Светлая двухкомнатная квартира", "Без животных, залог за один месяц"),
            45_000m,
            2,
            54.5,
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            ["kitchen.jpg", "room.jpg"]));
        if (housingStorage.Filter(new HousingCriteria("Нахлебная")).Count != 1)
            throw new InvalidOperationException("HousingStorage не вернул сохранённое жильё.");

        trace.Write("UC-02 Модерация объявления");
        if (!system.GetModerationQueue(moderatorId).Any(listing => listing.Id == listingId))
            throw new InvalidOperationException("Объявление не попало в очередь модерации.");
        system.ModerateListing(moderatorId, listingId, ModerationResult.ReturnedForRevision, "Добавить подробное описание и фотографию кухни.");
        trace.Write("Владелец исправляет объявление и отправляет его повторно.");
        system.ResubmitListing(ownerId, listingId, new ListingDraft(
            new HousingDraft("ул. Нахлебная, 10", "Светлая двухкомнатная квартира после ремонта", "Без животных, залог за один месяц"),
            45_000m,
            2,
            54.5,
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            ["kitchen.jpg", "room.jpg", "balcony.jpg"]));
        if (!system.GetModerationQueue(moderatorId).Any(listing => listing.Id == listingId))
            throw new InvalidOperationException("Повторно отправленное объявление не попало в очередь модерации.");
        system.ModerateListing(moderatorId, listingId, ModerationResult.Approved);

        trace.Write("UC-03 Поиск и заявка");
        var found = system.Search(new SearchCriteria("Нахлебная", 50_000m, 2));
        if (found.Count != 1 || found[0].Id != listingId)
            throw new InvalidOperationException("Опубликованное объявление не найдено по фильтрам.");
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var requestId = system.SubmitRequest(tenantId, listingId,
            new CreateRentalRequest("Здравствуйте, хочу посмотреть квартиру.", today.AddDays(2), today.AddDays(32)));

        trace.Write("UC-04 Обсуждение и согласование");
        system.StartDiscussion(requestId, ownerId);
        system.SendMessage(requestId, ownerId, "Вам удобно встретиться завтра?");
        system.SendMessage(requestId, tenantId, "Да, после 18:00.");
        var agreement = system.ProposeTerms(requestId, ownerId,
            new RentalTerms(today.AddDays(2), today.AddDays(32), 45_000m, 45_000m));
        system.ConfirmTerms(agreement.Id, ownerId, agreement.TermsVersion);
        system.ConfirmTerms(agreement.Id, tenantId, agreement.TermsVersion);

        trace.Write("UC-05 Завершение и отзывы");
        system.ConfirmCompletion(agreement.Id, tenantId);
        system.ConfirmCompletion(agreement.Id, ownerId);
        system.LeaveReview(agreement.Id, tenantId, ownerId, "Квартира соответствовала описанию.");
        system.LeaveReview(agreement.Id, ownerId, tenantId, "Аккуратный и вежливый арендатор.");

        trace.Write("UC-06 Жалоба");
        var complaintId = system.SubmitComplaint(tenantId, listingId, null, "Прошу проверить соответствие объявления правилам площадки.");
        system.RequestComplaintDetails(complaintId, moderatorId, "Уточнить, какие сведения требуют проверки.");
        system.ResolveComplaint(complaintId, moderatorId, "Нарушение не подтверждено", "Сведения проверены по материалам объявления.");

        var listing = listingStorage.Get(listingId);
        var request = rentalStorage.GetRequest(requestId);
        var finalAgreement = rentalStorage.GetAgreement(agreement.Id);
        var complaint = complaintStorage.Get(complaintId);
        if (listing.Status != ListingStatus.Rented
            || request.Status != RequestStatus.Rented
            || finalAgreement.Status != AgreementStatus.Completed
            || finalAgreement.Reviews.Count != 2
            || complaint.Status != ComplaintStatus.Resolved
            || request.Messages.Any(message => message.RequestId != request.Id))
            throw new InvalidOperationException("Сквозной сценарий завершился с некорректным состоянием.");

        return new ScenarioResult(
            database.Housings.Count,
            listing.Status,
            request.Status,
            finalAgreement.Status,
            request.Messages.Count,
            finalAgreement.Reviews.Count,
            complaint.Status);
    }
}

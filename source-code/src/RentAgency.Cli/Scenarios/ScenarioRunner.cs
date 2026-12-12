using System.Globalization;
using RentAgency.Cli.Application;
using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Cli.Scenarios;

public sealed class ScenarioRunner(TextWriter output)
{
    public void Run(int? scenario = null)
    {
        bool Show(int number) => scenario is null || scenario == number;
        void Print(int number, string title, string[] classes, params string[] lines)
        {
            if (!Show(number)) return;
            if (scenario is null && number > 1) output.WriteLine();
            output.WriteLine($"UC-{number:00} — {title}");
            output.WriteLine($"классы: {string.Join(", ", classes)}");
            foreach (var line in lines) output.WriteLine(line);
        }

        var trace = new ConsoleExecutionTrace(TextWriter.Null);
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

        var listingId = system.SubmitListing(ownerId, new ListingDraft(
            new HousingDraft("ул. Нахлебная, 10", "Светлая двухкомнатная квартира", "Без животных, залог за один месяц"),
            45_000m,
            2,
            54.5,
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            ["kitchen.jpg", "room.jpg"]));
        if (housingStorage.Filter(new HousingCriteria("Нахлебная")).Count != 1)
            throw new InvalidOperationException("HousingStorage не вернул сохранённое жильё.");

        var listing = listingStorage.Get(listingId);
        Print(1, "размещение объявления", [nameof(ListingService), nameof(Housing), nameof(Listing), nameof(HousingStorage), nameof(ListingStorage)],
            "владелец → система: передаёт данные квартиры (ул. Нахлебная, 10, 45000 ₽, 2 комнаты)",
            "система → ListingService: регистрирует жильё и объявление",
            "ListingService → HousingStorage: сохраняет жильё",
            "ListingService → ListingStorage: сохраняет объявление",
            $"система → владелец: объявление на модерации ({listing.StateName})");
        if (scenario == 1) return;
        if (scenario == 9)
        {
            RunComplaint();
            return;
        }

        var states = new List<string> { listing.StateName };
        if (!system.GetModerationQueue(moderatorId).Any(listing => listing.Id == listingId))
            throw new InvalidOperationException("Объявление не попало в очередь модерации.");
        system.ModerateListing(moderatorId, listingId, ModerationResult.ReturnedForRevision, "Добавить подробное описание и фотографию кухни.");
        states.Add(listing.StateName);
        var revisedDraft = new ListingDraft(
            new HousingDraft("ул. Нахлебная, 10", "Светлая двухкомнатная квартира после ремонта", "Без животных, залог за один месяц"),
            45_000m,
            2,
            54.5,
            DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2)),
            ["kitchen.jpg", "room.jpg", "balcony.jpg"]);
        system.ResubmitListing(ownerId, listingId, revisedDraft);
        states.Add(listing.StateName);
        if (!system.GetModerationQueue(moderatorId).Any(listing => listing.Id == listingId))
            throw new InvalidOperationException("Повторно отправленное объявление не попало в очередь модерации.");
        system.ModerateListing(moderatorId, listingId, ModerationResult.Approved);

        states.Add(listing.StateName);
        Print(2, "модерация объявления", [nameof(ListingService), nameof(Listing), nameof(ModerationDecision), nameof(ListingStatusChange)],
            "модератор → ListingService: запрашивает очередь модерации",
            "ListingService → ListingStorage: находит объявление в очереди",
            "модератор → система: возвращает объявление на доработку с замечаниями",
            "ListingService → Listing: записывает решение и изменение состояния",
            "владелец → система: исправляет и повторно отправляет объявление",
            "модератор → система: проверяет повторно и одобряет",
            "система → владелец: объявление опубликовано",
            "паттерн: state", $"контекст: {nameof(Listing)} — разрешённые действия зависят от состояния",
            string.Join(" → ", states));
        if (Show(2))
        {
            try
            {
                listing.Resubmit(revisedDraft, DateTime.UtcNow);
                throw new InvalidOperationException("опубликованное объявление не должно возвращаться на модерацию.");
            }
            catch (ConflictException)
            {
                output.WriteLine($"повторная отправка отклонена: {listing.StateName} (доступна только при доработке)");
            }
        }
        if (scenario == 2) return;
        if (Show(3)) RunSearch();
        if (scenario == 3) return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var requestId = system.SubmitRequest(tenantId, listingId,
            new CreateRentalRequest("Здравствуйте, хочу посмотреть квартиру.", today.AddDays(2), today.AddDays(32)));
        var request = rentalStorage.GetRequest(requestId);
        if (request.Status != RequestStatus.New) throw new InvalidOperationException("заявка не создана.");
        Print(4, "отклик на объявление", [nameof(RequestService), nameof(ListingService), nameof(RentalRequest), nameof(Message)],
            $"арендатор → система: отправляет отклик на 30 дней, сообщение: «{request.Messages[0].Text}»",
            "система → RequestService: передаёт отклик",
            "RequestService → ListingService: проверяет, что объявление опубликовано",
            "RequestService → RentalStorage: сохраняет заявку с первым сообщением",
            "система → арендатор: новая заявка создана");
        if (scenario == 4) return;

        system.StartDiscussion(requestId, ownerId);
        system.SendMessage(requestId, ownerId, "Вам удобно встретиться завтра?");
        system.SendMessage(requestId, tenantId, "Да, после 18:00.");
        var agreement = system.ProposeTerms(requestId, ownerId,
            new RentalTerms(today.AddDays(2), today.AddDays(32), 45_000m, 45_000m));
        if (request.Status != RequestStatus.InDiscussion || request.Messages.Any(message => message.RequestId != request.Id))
            throw new InvalidOperationException("заявка не перешла к обсуждению.");
        Print(5, "обсуждение заявки", [nameof(RequestService), nameof(RentalRequest), nameof(Message), nameof(RentalAgreement), nameof(RentalTerms)],
            "владелец → RequestService: начинает обсуждение заявки",
            $"владелец → RequestService: «{request.Messages[1].Text}»",
            $"арендатор → RequestService: «{request.Messages[2].Text}»",
            "владелец → система: предлагает цену и залог",
            $"RequestService → RentalAgreement: записывает версию условий {agreement.TermsVersion}",
            "результат: условия предложены — 45000 ₽ в месяц, залог 45000 ₽");
        if (scenario == 5) return;

        var previousState = listing.StateName;
        system.ConfirmTerms(agreement.Id, ownerId, agreement.TermsVersion);
        if (agreement.Status != AgreementStatus.Draft) throw new InvalidOperationException("одного подтверждения недостаточно для аренды.");
        system.ConfirmTerms(agreement.Id, tenantId, agreement.TermsVersion);
        if (agreement.Status != AgreementStatus.Confirmed || request.Status != RequestStatus.Rented || listing.Status != ListingStatus.Rented)
            throw new InvalidOperationException("аренда не подтверждена.");
        Print(6, "подтверждение аренды", [nameof(RequestService), nameof(ListingService), nameof(RentalRequest), nameof(RentalAgreement), nameof(Confirmation), nameof(Listing)],
            $"владелец → система: подтверждает версию условий {agreement.TermsVersion}",
            "система → владелец: ожидается подтверждение арендатора",
            $"арендатор → система: подтверждает ту же версию {agreement.TermsVersion}",
            "RequestService → ListingService: проверяет, что объявление ещё опубликовано",
            "RequestService → RentalRequest: подтверждает аренду после согласия обеих сторон",
            "RequestService → ListingService: отмечает объявление сданным",
            "результат: аренда подтверждена, объявление сдано", $"переход state: {previousState} → {listing.StateName}");
        if (scenario == 6) return;

        system.ConfirmCompletion(agreement.Id, tenantId);
        if (agreement.Status != AgreementStatus.Confirmed) throw new InvalidOperationException("одного подтверждения недостаточно для завершения.");
        system.ConfirmCompletion(agreement.Id, ownerId);
        if (agreement.Status != AgreementStatus.Completed) throw new InvalidOperationException("аренда не завершена.");
        Print(7, "завершение аренды", [nameof(RentalService), nameof(RentalAgreement), nameof(Confirmation)],
            "арендатор → система: подтверждает завершение",
            "RentalService → RentalAgreement: записывает подтверждение арендатора",
            "система → арендатор: ожидается подтверждение владельца",
            "владелец → система: подтверждает завершение",
            "RentalService → RentalAgreement: записывает второе подтверждение",
            "результат: аренда завершена");
        if (scenario == 7) return;

        system.LeaveReview(agreement.Id, tenantId, ownerId, "Квартира соответствовала описанию.");
        system.LeaveReview(agreement.Id, ownerId, tenantId, "Аккуратный и вежливый арендатор.");
        if (agreement.Reviews.Count != 2) throw new InvalidOperationException("не все отзывы сохранены.");
        Print(8, "отзыв", [nameof(RentalService), nameof(RentalAgreement), nameof(Review)],
            $"арендатор → система: «{agreement.Reviews[0].Text}»",
            "RentalService → RentalAgreement: проверяет завершение аренды и сохраняет отзыв арендатора",
            $"владелец → система: «{agreement.Reviews[1].Text}»",
            "RentalService → RentalAgreement: сохраняет отзыв владельца",
            $"результат: отзывов сохранено: {agreement.Reviews.Count}");
        if (scenario == 8) return;

        RunComplaint();

        void RunComplaint()
        {
            var complaintId = system.SubmitComplaint(tenantId, listingId, null, "Прошу проверить соответствие объявления правилам площадки.");
            system.RequestComplaintDetails(complaintId, moderatorId, "Уточнить, какие сведения требуют проверки.");
            system.ResolveComplaint(complaintId, moderatorId, "Нарушение не подтверждено", "Сведения проверены по материалам объявления.");
            var complaint = complaintStorage.Get(complaintId);
            if (complaint.Status != ComplaintStatus.Resolved) throw new InvalidOperationException("жалоба не рассмотрена.");
            Print(9, "подача и рассмотрение жалобы", [nameof(ComplaintService), nameof(ListingService), nameof(Complaint), nameof(ComplaintHandling)],
                "арендатор → система: подаёт жалобу на объявление",
                "ComplaintService → ListingService: проверяет, что объявление существует",
                "система → арендатор: жалоба зарегистрирована",
                "модератор → ComplaintService: запрашивает уточнение",
                "ComplaintService → Complaint: добавляет запрос в историю",
                "модератор → система: передаёт решение",
                "ComplaintService → Complaint: сохраняет решение и закрывает жалобу",
                $"результат: жалоба рассмотрена — {complaint.Handlings[^1].Decision?.ToLowerInvariant()}");
        }

        void RunSearch()
        {
            Print(3, "поиск жилья", [nameof(ListingService), nameof(ListingStorage), nameof(SearchCriteria), nameof(Listing),
                nameof(CheapestFirstStrategy), nameof(NewestFirstStrategy), nameof(MostRoomsFirstStrategy)]);
            var searchListings = new[]
            {
                AddPublishedListing(ownerId, "ул. Нахлебная, 2", 30_000m, 1,
                    listing.CreatedAt.AddDays(-2), housingStorage, listingStorage),
                AddPublishedListing(ownerId, "ул. Нахлебная, 30", 60_000m, 3,
                    listing.CreatedAt.AddDays(-1), housingStorage, listingStorage)
            };
            var expectedSearchIds = new[] { listingId, searchListings[0].Id, searchListings[1].Id };
            var criteria = new SearchCriteria("Нахлебная", 100_000m, 1);
            IListingSortStrategy[] strategies =
            [
                new CheapestFirstStrategy(),
                new NewestFirstStrategy(),
                new MostRoomsFirstStrategy()
            ];

            output.WriteLine("арендатор → система: задаёт критерии поиска");
            output.WriteLine("система → ListingService: передаёт критерии и выбранную сортировку");
            output.WriteLine("ListingService → ListingStorage: отбирает опубликованные объявления по критериям");
            output.WriteLine("ListingStorage → ListingService: возвращает подходящие объявления");
            output.WriteLine("паттерн: strategy");
            output.WriteLine($"контекст: {nameof(ListingService)}");
            output.WriteLine($"контракт: {nameof(IListingSortStrategy)}");
            output.WriteLine("критерии: адрес содержит «нахлебная», цена до 100000 ₽, комнат от 1");
            output.WriteLine("те же объявления, другой порядок:");
            foreach (var strategy in strategies)
            {
                var found = system.Search(criteria, strategy);
                if (found.Count != expectedSearchIds.Length
                    || expectedSearchIds.Any(id => found.All(item => item.Id != id)))
                    throw new InvalidOperationException("стратегия изменила состав результатов поиска.");

                var items = string.Join(" | ", found.Select(item =>
                    $"{database.Housings[item.HousingId].Address} — {item.Price.ToString(CultureInfo.InvariantCulture)} ₽, {item.Rooms} комн."));
                output.WriteLine($"{strategy.GetType().Name} ({strategy.DisplayName}): {items}");
            }
            output.WriteLine("система → арендатор: показывает отсортированные объявления");
        }
    }

    private static Listing AddPublishedListing(
        Guid ownerId,
        string address,
        decimal price,
        int rooms,
        DateTime createdAt,
        HousingStorage housingStorage,
        ListingStorage listingStorage)
    {
        var housingDraft = new HousingDraft(address, "Объявление для демонстрации сортировки", "Условия аренды");
        var housing = new Housing(Guid.NewGuid(), ownerId, housingDraft);
        housingStorage.Add(housing);
        var listing = new Listing(Guid.NewGuid(), ownerId, housing.Id,
            new ListingDraft(housingDraft, price, rooms, 50, DateOnly.FromDateTime(createdAt), []), createdAt);
        listing.Moderate(Guid.NewGuid(), ModerationResult.Approved, null, createdAt);
        listingStorage.Add(listing);
        return listing;
    }
}

using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Storage;

namespace RentAgency.Cli.Application;

public sealed class ListingService(
    HousingStorage housingStorage,
    IListingStorage listingStorage,
    IUserLookup users,
    IExecutionTrace trace) : IListingGateway
{
    public Guid Submit(Guid ownerId, ListingDraft draft)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(Submit)}");
        users.RequireRole(ownerId, UserRole.Owner);
        Validate(draft);

        var housing = new Housing(Guid.NewGuid(), ownerId, draft.Housing);
        housingStorage.Add(housing);
        var listing = new Listing(Guid.NewGuid(), ownerId, housing.Id, draft, DateTime.UtcNow);
        listingStorage.Add(listing);
        return listing.Id;
    }

    public Listing Resubmit(Guid ownerId, Guid listingId, ListingDraft revisedDraft)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(Resubmit)}");
        users.RequireRole(ownerId, UserRole.Owner);
        Validate(revisedDraft);
        var listing = listingStorage.Get(listingId);
        if (listing.OwnerId != ownerId) throw new ForbiddenException();
        if (listing.Status != ListingStatus.NeedsRevision)
            throw new ConflictException("На повторную модерацию можно отправить только объявление на доработке.");
        var housing = housingStorage.Get(listing.HousingId);
        if (housing.OwnerId != ownerId) throw new ForbiddenException();
        housing.Update(revisedDraft.Housing);
        listing.Resubmit(revisedDraft, DateTime.UtcNow);
        listingStorage.Save(listing);
        return listing;
    }

    public Listing Moderate(Guid moderatorId, Guid listingId, ModerationResult result, string? remarks)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(Moderate)}");
        users.RequireRole(moderatorId, UserRole.Moderator);
        var listing = listingStorage.Get(listingId);
        listing.Moderate(moderatorId, result, remarks, DateTime.UtcNow);
        listingStorage.Save(listing);
        return listing;
    }

    public IReadOnlyList<Listing> GetModerationQueue(Guid moderatorId)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(GetModerationQueue)}");
        users.RequireRole(moderatorId, UserRole.Moderator);
        return listingStorage.GetForModeration();
    }

    public IReadOnlyList<Listing> Search(SearchCriteria criteria, IListingSortStrategy strategy)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(Search)}");
        return strategy.Sort(listingStorage.SearchPublished(criteria));
    }

    public PublishedListingReference GetPublishedReference(Guid listingId)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(GetPublishedReference)}");
        var listing = listingStorage.Get(listingId);
        if (listing.Status != ListingStatus.Published) throw new ConflictException("Объявление недоступно для отклика.");
        return new PublishedListingReference(listing.Id, listing.OwnerId);
    }

    public void EnsureExists(Guid listingId)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(EnsureExists)}");
        _ = listingStorage.Get(listingId);
    }

    public void MarkRented(Guid listingId)
    {
        trace.Write($"CALL {nameof(ListingService)}.{nameof(MarkRented)}");
        var listing = listingStorage.Get(listingId);
        listing.MarkRented(DateTime.UtcNow);
        listingStorage.Save(listing);
    }

    private static void Validate(ListingDraft draft)
    {
        if (string.IsNullOrWhiteSpace(draft.Housing.Address)
            || string.IsNullOrWhiteSpace(draft.Housing.Description)
            || string.IsNullOrWhiteSpace(draft.Housing.RentalTerms))
            throw new ValidationException("Заполните адрес, описание и условия сдачи.");
        if (draft.Price <= 0 || draft.Rooms <= 0 || draft.Area <= 0)
            throw new ValidationException("Цена, количество комнат и площадь должны быть положительными.");
        if (draft.PhotoNames.Any(string.IsNullOrWhiteSpace))
            throw new ValidationException("Имя фотографии не может быть пустым.");
    }
}

public sealed class RequestService(
    RentalStorage rentalStorage,
    IListingGateway listings,
    IUserLookup users,
    IExecutionTrace trace)
{
    public Guid Submit(Guid tenantId, Guid listingId, CreateRentalRequest input)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(Submit)}");
        users.RequireRole(tenantId, UserRole.Tenant);
        var listing = listings.GetPublishedReference(listingId);
        if (listing.OwnerId == tenantId) throw new ForbiddenException("Нельзя откликнуться на собственное объявление.");
        if (input.ProposedEnd <= input.ProposedStart || string.IsNullOrWhiteSpace(input.InitialMessage))
            throw new ValidationException("Укажите сообщение и корректный период аренды.");
        if (rentalStorage.ForListing(listingId).Any(r => r.TenantId == tenantId && r.Status is RequestStatus.New or RequestStatus.InDiscussion))
            throw new ConflictException("По этому объявлению уже есть активная заявка.");

        var request = new RentalRequest(Guid.NewGuid(), listing.ListingId, listing.OwnerId, tenantId, input, DateTime.UtcNow);
        rentalStorage.Add(request);
        return request.Id;
    }

    public RentalRequest GetRequest(Guid requestId, Guid participantId)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(GetRequest)}");
        var request = rentalStorage.GetRequest(requestId);
        if (!request.IsParticipant(participantId)) throw new ForbiddenException();
        return request;
    }

    public void StartDiscussion(Guid requestId, Guid ownerId)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(StartDiscussion)}");
        var request = rentalStorage.GetRequest(requestId);
        request.StartDiscussion(ownerId);
        rentalStorage.Save(request);
    }

    public void Reject(Guid requestId, Guid ownerId, string reason)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(Reject)}");
        var request = rentalStorage.GetRequest(requestId);
        request.Reject(ownerId, reason);
        rentalStorage.Save(request);
    }

    public void SendMessage(Guid requestId, Guid participantId, string text)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(SendMessage)}");
        var request = rentalStorage.GetRequest(requestId);
        request.AddMessage(participantId, text, DateTime.UtcNow);
        rentalStorage.Save(request);
    }

    public RentalAgreement ProposeTerms(Guid requestId, Guid participantId, RentalTerms terms)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(ProposeTerms)}");
        var request = rentalStorage.GetRequest(requestId);
        var agreement = request.ProposeTerms(participantId, terms, DateTime.UtcNow);
        rentalStorage.Save(request);
        return agreement;
    }

    public void ConfirmTerms(Guid agreementId, Guid participantId, int expectedVersion)
    {
        trace.Write($"CALL {nameof(RequestService)}.{nameof(ConfirmTerms)}");
        var agreement = rentalStorage.GetAgreement(agreementId);
        var request = rentalStorage.GetRequest(agreement.RequestId);
        if (!request.IsParticipant(participantId)) throw new ForbiddenException();

        var completesAgreement = agreement.Status == AgreementStatus.Draft
            && agreement.Confirmations.Count(c => c.Type == ConfirmationType.Terms && c.TermsVersion == expectedVersion) == 1;
        if (completesAgreement)
            _ = listings.GetPublishedReference(request.ListingId);

        request.ConfirmTerms(participantId, expectedVersion, DateTime.UtcNow);
        if (request.Status == RequestStatus.Rented)
        {
            listings.MarkRented(request.ListingId);
            foreach (var other in rentalStorage.ForListing(request.ListingId).Where(r => r.Id != request.Id))
            {
                other.MarkCompetingRequestRejected();
                rentalStorage.Save(other);
            }
        }
        rentalStorage.Save(request);
    }
}

public sealed class RentalService(RentalStorage rentalStorage, IExecutionTrace trace)
{
    public void ConfirmCompletion(Guid agreementId, Guid participantId)
    {
        trace.Write($"CALL {nameof(RentalService)}.{nameof(ConfirmCompletion)}");
        var agreement = rentalStorage.GetAgreement(agreementId);
        var request = rentalStorage.GetRequest(agreement.RequestId);
        if (!request.IsParticipant(participantId)) throw new ForbiddenException();
        agreement.ConfirmCompletion(participantId, request.OwnerId, request.TenantId, DateTime.UtcNow);
        rentalStorage.Save(agreement);
    }

    public Review LeaveReview(Guid agreementId, Guid authorId, Guid recipientId, string text)
    {
        trace.Write($"CALL {nameof(RentalService)}.{nameof(LeaveReview)}");
        var agreement = rentalStorage.GetAgreement(agreementId);
        var request = rentalStorage.GetRequest(agreement.RequestId);
        if (agreement.Status != AgreementStatus.Completed) throw new ConflictException("Оставить отзыв можно после подтверждения завершения обеими сторонами.");
        if (!request.IsParticipant(authorId) || request.OtherParticipant(authorId) != recipientId)
            throw new ForbiddenException("Отзыв можно оставить только о второй стороне аренды.");
        if (string.IsNullOrWhiteSpace(text)) throw new ValidationException("Текст отзыва не может быть пустым.");
        if (agreement.Reviews.FirstOrDefault(r => r.AuthorId == authorId) is { } existing) return existing;

        var review = new Review(Guid.NewGuid(), agreement.Id, authorId, recipientId, text.Trim(), DateTime.UtcNow);
        agreement.Reviews.Add(review);
        rentalStorage.Save(agreement);
        return review;
    }
}

public sealed class ComplaintService(
    ComplaintStorage complaintStorage,
    IListingGateway listings,
    IUserLookup users,
    IExecutionTrace trace)
{
    public Guid Submit(Guid reporterId, Guid? targetListingId, Guid? targetUserId, string description)
    {
        trace.Write($"CALL {nameof(ComplaintService)}.{nameof(Submit)}");
        var reporterRole = users.GetRole(reporterId);
        if (reporterRole == UserRole.Moderator) throw new ForbiddenException("Модератор не может подать жалобу от имени заявителя.");
        if ((targetListingId is null) == (targetUserId is null))
            throw new ValidationException("Укажите ровно одну цель жалобы: объявление или пользователя.");
        if (targetUserId == reporterId) throw new ValidationException("Нельзя пожаловаться на себя.");
        if (string.IsNullOrWhiteSpace(description)) throw new ValidationException("Опишите проблему.");
        if (targetListingId is { } listingId) listings.EnsureExists(listingId);
        if (targetUserId is { } userId) _ = users.GetRole(userId);

        var complaint = new Complaint(Guid.NewGuid(), reporterId, targetListingId, targetUserId, description, DateTime.UtcNow);
        complaintStorage.Add(complaint);
        return complaint.Id;
    }

    public void RequestDetails(Guid complaintId, Guid moderatorId, string details)
    {
        trace.Write($"CALL {nameof(ComplaintService)}.{nameof(RequestDetails)}");
        users.RequireRole(moderatorId, UserRole.Moderator);
        var complaint = complaintStorage.Get(complaintId);
        complaint.RequestDetails(moderatorId, details, DateTime.UtcNow);
        complaintStorage.Save(complaint);
    }

    public void Resolve(Guid complaintId, Guid moderatorId, string decision, string? rationale = null)
    {
        trace.Write($"CALL {nameof(ComplaintService)}.{nameof(Resolve)}");
        users.RequireRole(moderatorId, UserRole.Moderator);
        var complaint = complaintStorage.Get(complaintId);
        complaint.Resolve(moderatorId, decision, rationale, DateTime.UtcNow);
        complaintStorage.Save(complaint);
    }
}

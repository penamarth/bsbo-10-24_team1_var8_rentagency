namespace RentAgency.Cli.Domain;

public enum UserRole { Owner, Tenant, Moderator }

public sealed record User(Guid Id, string Name, UserRole Role);

public interface IUserLookup
{
    UserRole GetRole(Guid userId);
    void RequireRole(Guid userId, UserRole role);
}

public sealed record PublishedListingReference(Guid ListingId, Guid OwnerId);

public interface IListingGateway
{
    PublishedListingReference GetPublishedReference(Guid listingId);
    void EnsureExists(Guid listingId);
    void MarkRented(Guid listingId);
}

public enum ListingStatus { OnModeration, NeedsRevision, Rejected, Published, Rented }
public enum ModerationResult { Approved, ReturnedForRevision, Rejected }
public enum RequestStatus { New, InDiscussion, Rejected, Rented }
public enum AgreementStatus { Draft, Confirmed, Completed }
public enum ConfirmationType { Terms, Completion }
public enum ComplaintStatus { Open, Resolved }

public sealed record HousingDraft(string Address, string Description, string RentalTerms);

public sealed record ListingDraft(
    HousingDraft Housing,
    decimal Price,
    int Rooms,
    double Area,
    DateOnly AvailableFrom,
    IReadOnlyList<string> PhotoNames);

public sealed record HousingCriteria(string? AddressContains);

public sealed record SearchCriteria(string? AddressContains, decimal? MaximumPrice, int? MinimumRooms);

public sealed class Housing(Guid id, Guid ownerId, HousingDraft draft)
{
    public Guid Id { get; } = id;
    public Guid OwnerId { get; } = ownerId;
    public string Address { get; private set; } = draft.Address;
    public string Description { get; private set; } = draft.Description;
    public string RentalTerms { get; private set; } = draft.RentalTerms;

    public void Update(HousingDraft draft)
    {
        Address = draft.Address;
        Description = draft.Description;
        RentalTerms = draft.RentalTerms;
    }
}

public sealed class Listing
{
    public Guid Id { get; }
    public Guid HousingId { get; }
    public Guid OwnerId { get; }
    public decimal Price { get; private set; }
    public int Rooms { get; private set; }
    public double Area { get; private set; }
    public DateOnly AvailableFrom { get; private set; }
    public ListingStatus Status { get; private set; }
    public DateTime CreatedAt { get; }
    public DateTime? PublishedAt { get; private set; }
    public int Version { get; private set; }
    public List<ListingPhoto> Photos { get; } = [];
    public List<ModerationDecision> Decisions { get; } = [];
    public List<ListingStatusChange> StatusHistory { get; } = [];

    public Listing(Guid id, Guid ownerId, Guid housingId, ListingDraft draft, DateTime createdAt)
    {
        Id = id;
        OwnerId = ownerId;
        HousingId = housingId;
        Price = draft.Price;
        Rooms = draft.Rooms;
        Area = draft.Area;
        AvailableFrom = draft.AvailableFrom;
        CreatedAt = createdAt;
        Status = ListingStatus.OnModeration;
        Photos.AddRange(draft.PhotoNames.Select(name => new ListingPhoto(Guid.NewGuid(), id, name)));
        ChangeStatus(ListingStatus.OnModeration, createdAt);
    }

    public void Moderate(Guid moderatorId, ModerationResult result, string? remarks, DateTime now)
    {
        if (Status is not (ListingStatus.OnModeration or ListingStatus.NeedsRevision))
            throw new ConflictException("Объявление уже обработано.");
        if (result != ModerationResult.Approved && string.IsNullOrWhiteSpace(remarks))
            throw new ValidationException("Укажите замечания или причину отказа.");

        var status = result switch
        {
            ModerationResult.Approved => ListingStatus.Published,
            ModerationResult.ReturnedForRevision => ListingStatus.NeedsRevision,
            ModerationResult.Rejected => ListingStatus.Rejected,
            _ => throw new ArgumentOutOfRangeException(nameof(result))
        };

        Decisions.Add(new ModerationDecision(Guid.NewGuid(), Id, moderatorId, result, remarks?.Trim(), now));
        ChangeStatus(status, now);
    }

    public void Resubmit(ListingDraft draft, DateTime now)
    {
        if (Status != ListingStatus.NeedsRevision)
            throw new ConflictException("На повторную модерацию можно отправить только объявление на доработке.");

        Price = draft.Price;
        Rooms = draft.Rooms;
        Area = draft.Area;
        AvailableFrom = draft.AvailableFrom;
        Photos.Clear();
        Photos.AddRange(draft.PhotoNames.Select(name => new ListingPhoto(Guid.NewGuid(), Id, name)));
        ChangeStatus(ListingStatus.OnModeration, now);
    }

    public void MarkRented(DateTime now)
    {
        if (Status != ListingStatus.Published)
            throw new ConflictException("Сдать можно только опубликованное объявление.");

        ChangeStatus(ListingStatus.Rented, now);
    }

    private void ChangeStatus(ListingStatus status, DateTime now)
    {
        Status = status;
        Version++;
        StatusHistory.Add(new ListingStatusChange(Guid.NewGuid(), Id, status, now));
        if (status == ListingStatus.Published && PublishedAt is null)
            PublishedAt = now;
    }
}

public sealed record ListingPhoto(Guid Id, Guid ListingId, string FileName);
public sealed record ModerationDecision(Guid Id, Guid ListingId, Guid ModeratorId, ModerationResult Result, string? Remarks, DateTime DecidedAt);
public sealed record ListingStatusChange(Guid Id, Guid ListingId, ListingStatus Status, DateTime ChangedAt);

public sealed record CreateRentalRequest(string InitialMessage, DateOnly ProposedStart, DateOnly ProposedEnd);
public sealed record RentalTerms(DateOnly Start, DateOnly End, decimal MonthlyPrice, decimal Deposit);
public sealed record Message(Guid Id, Guid RequestId, Guid AuthorId, string Text, DateTime SentAt);
public sealed record Confirmation(Guid Id, Guid AgreementId, Guid ParticipantId, ConfirmationType Type, int? TermsVersion, DateTime ConfirmedAt);
public sealed record Review(Guid Id, Guid AgreementId, Guid AuthorId, Guid RecipientId, string Text, DateTime CreatedAt);

public sealed class RentalRequest
{
    public Guid Id { get; }
    public Guid ListingId { get; }
    public Guid OwnerId { get; }
    public Guid TenantId { get; }
    public DateOnly ProposedStart { get; }
    public DateOnly ProposedEnd { get; }
    public RequestStatus Status { get; private set; } = RequestStatus.New;
    public string? RejectionReason { get; private set; }
    public DateTime CreatedAt { get; }
    public List<Message> Messages { get; } = [];
    public RentalAgreement? Agreement { get; private set; }

    public RentalRequest(Guid id, Guid listingId, Guid ownerId, Guid tenantId, CreateRentalRequest request, DateTime now)
    {
        Id = id;
        ListingId = listingId;
        OwnerId = ownerId;
        TenantId = tenantId;
        ProposedStart = request.ProposedStart;
        ProposedEnd = request.ProposedEnd;
        CreatedAt = now;
        Messages.Add(new Message(Guid.NewGuid(), id, tenantId, request.InitialMessage.Trim(), now));
    }

    public bool IsParticipant(Guid userId) => userId == OwnerId || userId == TenantId;
    public Guid OtherParticipant(Guid userId) => userId == OwnerId ? TenantId : OwnerId;

    public void StartDiscussion(Guid ownerId)
    {
        if (ownerId != OwnerId) throw new ForbiddenException();
        if (Status != RequestStatus.New) throw new ConflictException("Заявка уже обработана.");
        Status = RequestStatus.InDiscussion;
    }

    public void Reject(Guid ownerId, string reason)
    {
        if (ownerId != OwnerId) throw new ForbiddenException();
        if (Status is not (RequestStatus.New or RequestStatus.InDiscussion))
            throw new ConflictException("Заявку нельзя отклонить в текущем статусе.");
        RejectionReason = reason.Trim();
        Status = RequestStatus.Rejected;
    }

    public void AddMessage(Guid authorId, string text, DateTime now)
    {
        if (!IsParticipant(authorId)) throw new ForbiddenException();
        if (Status != RequestStatus.InDiscussion) throw new ConflictException("Переписка доступна во время обсуждения заявки.");
        if (string.IsNullOrWhiteSpace(text)) throw new ValidationException("Сообщение не может быть пустым.");
        Messages.Add(new Message(Guid.NewGuid(), Id, authorId, text.Trim(), now));
    }

    public RentalAgreement ProposeTerms(Guid participantId, RentalTerms terms, DateTime now)
    {
        if (!IsParticipant(participantId)) throw new ForbiddenException();
        if (Status != RequestStatus.InDiscussion) throw new ConflictException("Сначала начните обсуждение заявки.");
        if (terms.End <= terms.Start || terms.MonthlyPrice <= 0 || terms.Deposit < 0)
            throw new ValidationException("Проверьте даты, стоимость и залог.");

        if (Agreement is null)
            Agreement = new RentalAgreement(Guid.NewGuid(), Id, terms, now);
        else
            Agreement.ProposeTerms(terms, now);

        return Agreement;
    }

    public bool ConfirmTerms(Guid participantId, int expectedVersion, DateTime now)
    {
        if (!IsParticipant(participantId)) throw new ForbiddenException();
        if (Agreement is null) throw new NotFoundException("Договорённость не найдена.");
        var confirmed = Agreement.ConfirmTerms(participantId, expectedVersion, now);
        if (Agreement.Status == AgreementStatus.Confirmed)
            Status = RequestStatus.Rented;
        return confirmed;
    }

    public void MarkCompetingRequestRejected()
    {
        if (Status is RequestStatus.New or RequestStatus.InDiscussion)
        {
            Status = RequestStatus.Rejected;
            RejectionReason = "Объявление сдано по другой заявке.";
        }
    }
}

public sealed class RentalAgreement
{
    public Guid Id { get; }
    public Guid RequestId { get; }
    public RentalTerms Terms { get; private set; }
    public int TermsVersion { get; private set; } = 1;
    public AgreementStatus Status { get; private set; } = AgreementStatus.Draft;
    public DateTime CreatedAt { get; }
    public DateTime? ConfirmedAt { get; private set; }
    public DateTime? CompletedAt { get; private set; }
    public List<Confirmation> Confirmations { get; } = [];
    public List<Review> Reviews { get; } = [];

    public RentalAgreement(Guid id, Guid requestId, RentalTerms terms, DateTime now)
    {
        Id = id;
        RequestId = requestId;
        Terms = terms;
        CreatedAt = now;
    }

    public void ProposeTerms(RentalTerms terms, DateTime now)
    {
        if (Status != AgreementStatus.Draft) throw new ConflictException("Подтверждённые условия нельзя менять.");
        Terms = terms;
        TermsVersion++;
        Confirmations.RemoveAll(c => c.Type == ConfirmationType.Terms);
    }

    public bool ConfirmTerms(Guid participantId, int expectedVersion, DateTime now)
    {
        if (Status != AgreementStatus.Draft) throw new ConflictException("Условия уже подтверждены.");
        if (expectedVersion != TermsVersion) throw new ConflictException("Условия изменились; подтвердите актуальную версию.");
        if (Confirmations.Any(c => c.Type == ConfirmationType.Terms && c.ParticipantId == participantId && c.TermsVersion == expectedVersion))
            return false;

        Confirmations.Add(new Confirmation(Guid.NewGuid(), Id, participantId, ConfirmationType.Terms, expectedVersion, now));
        if (Confirmations.Count(c => c.Type == ConfirmationType.Terms && c.TermsVersion == TermsVersion) == 2)
        {
            Status = AgreementStatus.Confirmed;
            ConfirmedAt = now;
        }
        return true;
    }

    public void ConfirmCompletion(Guid participantId, Guid ownerId, Guid tenantId, DateTime now)
    {
        if (Status is not (AgreementStatus.Confirmed or AgreementStatus.Completed))
            throw new ConflictException("Аренда ещё не подтверждена.");
        if (Confirmations.Any(c => c.Type == ConfirmationType.Completion && c.ParticipantId == participantId)) return;

        Confirmations.Add(new Confirmation(Guid.NewGuid(), Id, participantId, ConfirmationType.Completion, null, now));
        var completedBy = Confirmations.Where(c => c.Type == ConfirmationType.Completion).Select(c => c.ParticipantId).ToHashSet();
        if (completedBy.Contains(ownerId) && completedBy.Contains(tenantId))
        {
            Status = AgreementStatus.Completed;
            CompletedAt = now;
        }
    }
}

public sealed class Complaint
{
    public Guid Id { get; }
    public Guid ReporterId { get; }
    public Guid? TargetListingId { get; }
    public Guid? TargetUserId { get; }
    public string Description { get; }
    public ComplaintStatus Status { get; private set; } = ComplaintStatus.Open;
    public DateTime SubmittedAt { get; }
    public List<ComplaintHandling> Handlings { get; } = [];

    public Complaint(Guid id, Guid reporterId, Guid? targetListingId, Guid? targetUserId, string description, DateTime now)
    {
        Id = id;
        ReporterId = reporterId;
        TargetListingId = targetListingId;
        TargetUserId = targetUserId;
        Description = description.Trim();
        SubmittedAt = now;
    }

    public void RequestDetails(Guid moderatorId, string details, DateTime now)
    {
        if (Status == ComplaintStatus.Resolved) throw new ConflictException("Жалоба уже рассмотрена.");
        if (string.IsNullOrWhiteSpace(details)) throw new ValidationException("Укажите, какие уточнения нужны.");
        Handlings.Add(new ComplaintHandling(Guid.NewGuid(), Id, moderatorId, details.Trim(), null, null, now));
    }

    public void Resolve(Guid moderatorId, string decision, string? rationale, DateTime now)
    {
        if (Status == ComplaintStatus.Resolved) throw new ConflictException("Жалоба уже рассмотрена.");
        if (string.IsNullOrWhiteSpace(decision)) throw new ValidationException("Укажите решение.");
        Status = ComplaintStatus.Resolved;
        Handlings.Add(new ComplaintHandling(Guid.NewGuid(), Id, moderatorId, null, decision.Trim(), rationale?.Trim(), now));
    }
}

public sealed record ComplaintHandling(Guid Id, Guid ComplaintId, Guid ModeratorId, string? RequestedDetails, string? Decision, string? Rationale, DateTime HandledAt);

public class DomainException(string message) : Exception(message);
public sealed class ForbiddenException(string message = "Недостаточно прав.") : DomainException(message);
public sealed class NotFoundException(string message) : DomainException(message);
public sealed class ValidationException(string message) : DomainException(message);
public sealed class ConflictException(string message) : DomainException(message);

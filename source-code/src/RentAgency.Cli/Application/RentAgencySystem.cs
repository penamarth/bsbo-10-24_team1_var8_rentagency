using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;

namespace RentAgency.Cli.Application;

public sealed class RentAgencySystem(
    ListingService listings,
    RequestService requests,
    RentalService rentals,
    ComplaintService complaints,
    IExecutionTrace trace)
{
    public Guid SubmitListing(Guid ownerId, ListingDraft draft)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(SubmitListing)}");
        return listings.Submit(ownerId, draft);
    }

    public void ResubmitListing(Guid ownerId, Guid listingId, ListingDraft revisedDraft)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(ResubmitListing)}");
        listings.Resubmit(ownerId, listingId, revisedDraft);
    }

    public void ModerateListing(Guid moderatorId, Guid listingId, ModerationResult result, string? remarks = null)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(ModerateListing)}");
        listings.Moderate(moderatorId, listingId, result, remarks);
    }

    public IReadOnlyList<Listing> GetModerationQueue(Guid moderatorId)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(GetModerationQueue)}");
        return listings.GetModerationQueue(moderatorId);
    }

    public IReadOnlyList<Listing> Search(SearchCriteria criteria, IListingSortStrategy strategy)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(Search)}");
        return listings.Search(criteria, strategy);
    }

    public Guid SubmitRequest(Guid tenantId, Guid listingId, CreateRentalRequest input)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(SubmitRequest)}");
        return requests.Submit(tenantId, listingId, input);
    }

    public void StartDiscussion(Guid requestId, Guid ownerId)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(StartDiscussion)}");
        requests.StartDiscussion(requestId, ownerId);
    }

    public void RejectRequest(Guid requestId, Guid ownerId, string reason)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(RejectRequest)}");
        requests.Reject(requestId, ownerId, reason);
    }

    public void SendMessage(Guid requestId, Guid participantId, string text)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(SendMessage)}");
        requests.SendMessage(requestId, participantId, text);
    }

    public RentalAgreement ProposeTerms(Guid requestId, Guid participantId, RentalTerms terms)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(ProposeTerms)}");
        return requests.ProposeTerms(requestId, participantId, terms);
    }

    public void ConfirmTerms(Guid agreementId, Guid participantId, int expectedVersion)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(ConfirmTerms)}");
        requests.ConfirmTerms(agreementId, participantId, expectedVersion);
    }

    public void ConfirmCompletion(Guid agreementId, Guid participantId)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(ConfirmCompletion)}");
        rentals.ConfirmCompletion(agreementId, participantId);
    }

    public Review LeaveReview(Guid agreementId, Guid authorId, Guid recipientId, string text)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(LeaveReview)}");
        return rentals.LeaveReview(agreementId, authorId, recipientId, text);
    }

    public Guid SubmitComplaint(Guid reporterId, Guid? targetListingId, Guid? targetUserId, string description)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(SubmitComplaint)}");
        return complaints.Submit(reporterId, targetListingId, targetUserId, description);
    }

    public void RequestComplaintDetails(Guid complaintId, Guid moderatorId, string details)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(RequestComplaintDetails)}");
        complaints.RequestDetails(complaintId, moderatorId, details);
    }

    public void ResolveComplaint(Guid complaintId, Guid moderatorId, string decision, string? rationale = null)
    {
        trace.Write($"CALL {nameof(RentAgencySystem)}.{nameof(ResolveComplaint)}");
        complaints.Resolve(complaintId, moderatorId, decision, rationale);
    }
}

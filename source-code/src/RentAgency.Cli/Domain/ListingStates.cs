namespace RentAgency.Cli.Domain;

public sealed partial class Listing
{
    private abstract class ListingState(ListingStatus status)
    {
        public ListingStatus Status { get; } = status;

        public virtual ListingState Moderate(ModerationResult result, string? remarks) =>
            throw new ConflictException("Объявление уже обработано.");

        public virtual ListingState Resubmit() =>
            throw new ConflictException("На повторную модерацию можно отправить только объявление на доработке.");

        public virtual ListingState MarkRented() =>
            throw new ConflictException("Сдать можно только опубликованное объявление.");
    }

    private abstract class ModeratableState(ListingStatus status) : ListingState(status)
    {
        public override ListingState Moderate(ModerationResult result, string? remarks)
        {
            if (result != ModerationResult.Approved && string.IsNullOrWhiteSpace(remarks))
                throw new ValidationException("Укажите замечания или причину отказа.");

            return result switch
            {
                ModerationResult.Approved => new PublishedState(),
                ModerationResult.ReturnedForRevision => new NeedsRevisionState(),
                ModerationResult.Rejected => new RejectedState(),
                _ => throw new ArgumentOutOfRangeException(nameof(result))
            };
        }
    }

    private sealed class OnModerationState() : ModeratableState(ListingStatus.OnModeration);

    private sealed class NeedsRevisionState() : ModeratableState(ListingStatus.NeedsRevision)
    {
        public override ListingState Resubmit() => new OnModerationState();
    }

    private sealed class PublishedState() : ListingState(ListingStatus.Published)
    {
        public override ListingState MarkRented() => new RentedState();
    }

    private sealed class RejectedState() : ListingState(ListingStatus.Rejected);
    private sealed class RentedState() : ListingState(ListingStatus.Rented);
}

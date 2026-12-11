using RentAgency.Cli;

namespace RentAgency.Tests.Integration;

public class RentalJourneyTests
{
    [Fact]
    public void CliRunsAllSixUseCasesAndPrintsTheRealCallTrace()
    {
        using var output = new StringWriter();

        var exitCode = Program.Run(output);
        var text = output.ToString();

        Assert.Equal(0, exitCode);
        Assert.Contains("UC-01 Размещение жилья и объявления", text);
        Assert.Contains("UC-02 Модерация объявления", text);
        Assert.Contains("UC-03 Поиск и заявка", text);
        Assert.Contains("UC-04 Обсуждение и согласование", text);
        Assert.Contains("UC-05 Завершение и отзывы", text);
        Assert.Contains("UC-06 Жалоба", text);
        Assert.Contains("HousingStorage.Add", text);
        Assert.Contains("ListingService.Resubmit", text);
        Assert.Contains("ListingStorage.SearchPublished", text);
        Assert.Contains("ListingService.GetModerationQueue", text);
        Assert.Contains("ListingStorage.GetForModeration", text);
        Assert.Contains("ListingService.Moderate", text);
        Assert.Contains("RequestService.SendMessage", text);
        Assert.Contains("Listing: Сдано", text);
        Assert.Contains("Заявка: Сдано", text);
        Assert.Contains("Договорённость: Завершена", text);
        Assert.Contains("Отзывов: 2", text);
        Assert.Contains("Жалоба: Рассмотрена", text);

        var callsInOrder = new[]
        {
            "CALL RentAgencySystem.SubmitListing",
            "CALL ListingService.Submit",
            "CALL UserDirectory.RequireRole",
            "CALL UserDirectory.Get",
            "CALL HousingStorage.Add",
            "CALL ListingStorage.Add",
            "CALL ListingService.GetModerationQueue",
            "CALL ListingStorage.GetForModeration",
            "CALL ListingService.Moderate",
            "CALL ListingService.Resubmit",
            "CALL ListingStorage.SearchPublished",
            "CALL RequestService.Submit",
            "CALL RentalStorage.ForListing",
            "CALL RentalStorage.Add",
            "CALL RequestService.StartDiscussion",
            "CALL RequestService.SendMessage",
            "CALL RequestService.ProposeTerms",
            "CALL RequestService.ConfirmTerms",
            "CALL ListingService.MarkRented",
            "CALL RentalService.ConfirmCompletion",
            "CALL RentalService.LeaveReview",
            "CALL ComplaintService.Submit",
            "CALL ComplaintService.RequestDetails",
            "CALL ComplaintService.Resolve"
        };
        var previousPosition = -1;
        foreach (var call in callsInOrder)
        {
            var position = text.IndexOf(call, previousPosition + 1, StringComparison.Ordinal);
            Assert.True(position > previousPosition, $"Expected {call} after the previous call.");
            previousPosition = position;
        }
    }
}

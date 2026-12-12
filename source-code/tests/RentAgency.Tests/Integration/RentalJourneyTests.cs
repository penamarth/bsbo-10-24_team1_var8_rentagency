using RentAgency.Cli;

namespace RentAgency.Tests.Integration;

public class RentalJourneyTests
{
    [Fact]
    public void CliShowsAllNineScenariosInOrder()
    {
        using var output = new StringWriter();
        Assert.Equal(0, Program.Run(output));
        var text = output.ToString();

        Assert.DoesNotContain("CALL ", text);
        Assert.Equal(Enumerable.Range(1, 9).Select(number => $"UC-{number:00}"),
            text.Split('\n').Where(line => line.StartsWith("UC-", StringComparison.Ordinal)).Select(line => line[..5]));
        Assert.DoesNotContain("Итог сквозного сценария", text);
        Assert.Contains("паттерн: strategy", text);
        Assert.Contains("контекст: ListingService", text);
        Assert.Contains("контракт: IListingSortStrategy", text);
        Assert.Contains("критерии: адрес содержит «нахлебная», цена до 100000 ₽, комнат от 1", text);
        Assert.Contains("CheapestFirstStrategy (сначала дешевле): ул. Нахлебная, 2 — 30000 ₽, 1 комн. | ул. Нахлебная, 10 — 45000 ₽, 2 комн. | ул. Нахлебная, 30 — 60000 ₽, 3 комн.", text);
        Assert.Contains("NewestFirstStrategy (сначала новые): ул. Нахлебная, 10 — 45000 ₽, 2 комн. | ул. Нахлебная, 30 — 60000 ₽, 3 комн. | ул. Нахлебная, 2 — 30000 ₽, 1 комн.", text);
        Assert.Contains("MostRoomsFirstStrategy (больше комнат): ул. Нахлебная, 30 — 60000 ₽, 3 комн. | ул. Нахлебная, 10 — 45000 ₽, 2 комн. | ул. Нахлебная, 2 — 30000 ₽, 1 комн.", text);
        Assert.Contains("паттерн: state", text);
        Assert.Contains("OnModerationState → NeedsRevisionState → OnModerationState → PublishedState", text);
        Assert.Contains("повторная отправка отклонена", text);
        Assert.Contains("PublishedState → RentedState", text);
    }

    [Theory]
    [InlineData("01", "Housing", "ListingService → HousingStorage", "объявление на модерации")]
    [InlineData("02", "ModerationDecision", "ListingService → ListingStorage", "паттерн: state")]
    [InlineData("03", "SearchCriteria", "ListingService → ListingStorage", "паттерн: strategy")]
    [InlineData("04", "RentalRequest", "RequestService → ListingService", "новая заявка")]
    [InlineData("05", "Message", "RequestService → RentalAgreement", "условия предложены")]
    [InlineData("06", "RentalAgreement", "RequestService → ListingService", "объявление сдано")]
    [InlineData("07", "Confirmation", "RentalService → RentalAgreement", "аренда завершена")]
    [InlineData("08", "Review", "RentalService → RentalAgreement", "отзывов сохранено: 2")]
    [InlineData("09", "Complaint", "ComplaintService → Complaint", "жалоба рассмотрена")]
    public void CliRunsOnlyTheSelectedScenario(string id, string className, string handoff, string result)
    {
        using var output = new StringWriter();
        Assert.Equal(0, Program.Run(output, "--scenario", id));
        var text = output.ToString();
        var heading = Assert.Single(text.Split('\n'), line => line.StartsWith("UC-", StringComparison.Ordinal));
        Assert.StartsWith($"UC-{id}", heading);
        var classes = Assert.Single(text.Split('\n'), line => line.StartsWith("классы: ", StringComparison.Ordinal));
        Assert.Contains(className, classes["классы: ".Length..].Trim().Split(", ", StringSplitOptions.None));
        var handoffPosition = text.IndexOf(handoff, StringComparison.Ordinal);
        Assert.True(handoffPosition >= 0, $"шаг диаграммы не показан: {handoff}");
        Assert.True(text.IndexOf(result, StringComparison.Ordinal) > handoffPosition);
        Assert.DoesNotContain("CALL ", text);
    }

    [Fact]
    public void CliSupportsExplicitAllAndRejectsUnknownNumbers()
    {
        using var implicitAll = new StringWriter();
        using var explicitAll = new StringWriter();
        using var invalid = new StringWriter();
        Assert.Equal(0, Program.Run(implicitAll));
        Assert.Equal(0, Program.Run(explicitAll, "--all"));
        Assert.Equal(implicitAll.ToString(), explicitAll.ToString());
        Assert.Equal(2, Program.Run(invalid, "--scenario", "10"));
        Assert.Contains("01–09", invalid.ToString());
    }
}

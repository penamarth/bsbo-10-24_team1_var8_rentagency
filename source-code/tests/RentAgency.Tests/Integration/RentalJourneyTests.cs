using RentAgency.Cli;

namespace RentAgency.Tests.Integration;

public class RentalJourneyTests
{
    [Fact]
    public void CliShowsOnlyStrategyAndState()
    {
        using var output = new StringWriter();
        Assert.Equal(0, Program.Run(output));
        var text = output.ToString();

        Assert.DoesNotContain("CALL ", text);
        Assert.DoesNotContain("UC-", text);
        Assert.DoesNotContain("Итог сквозного сценария", text);
        Assert.Contains("паттерн: strategy", text);
        Assert.Contains("контекст: ListingService", text);
        Assert.Contains("контракт: IListingSortStrategy", text);
        Assert.Contains("критерии: адрес содержит «нахлебная», цена до 100000 ₽, комнат от 1", text);
        Assert.Contains("CheapestFirstStrategy (сначала дешевле): ул. Нахлебная, 2 — 30000 ₽, 1 комн. | ул. Нахлебная, 10 — 45000 ₽, 2 комн. | ул. Нахлебная, 30 — 60000 ₽, 3 комн.", text);
        Assert.Contains("NewestFirstStrategy (сначала новые): ул. Нахлебная, 10 — 45000 ₽, 2 комн. | ул. Нахлебная, 30 — 60000 ₽, 3 комн. | ул. Нахлебная, 2 — 30000 ₽, 1 комн.", text);
        Assert.Contains("MostRoomsFirstStrategy (больше комнат): ул. Нахлебная, 30 — 60000 ₽, 3 комн. | ул. Нахлебная, 10 — 45000 ₽, 2 комн. | ул. Нахлебная, 2 — 30000 ₽, 1 комн.", text);
        Assert.Contains("паттерн: state", text);
        Assert.Contains("OnModerationState → NeedsRevisionState → OnModerationState → PublishedState → RentedState", text);
        Assert.Contains("повторная отправка отклонена", text);
    }
}

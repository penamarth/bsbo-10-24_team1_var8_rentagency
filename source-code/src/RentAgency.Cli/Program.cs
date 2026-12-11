using RentAgency.Cli.Domain;
using RentAgency.Cli.Infrastructure;
using RentAgency.Cli.Scenarios;

namespace RentAgency.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            Console.Error.WriteLine("Аргументы не поддерживаются; запустите сценарий без параметров.");
            return 2;
        }

        return Run(Console.Out);
    }

    public static int Run(TextWriter output)
    {
        try
        {
            var result = new ScenarioRunner(new ConsoleExecutionTrace(output)).Run();
            output.WriteLine();
            output.WriteLine("Итог сквозного сценария:");
            output.WriteLine($"Жилья в хранилище: {result.HousingCount}");
            output.WriteLine($"Listing: {result.ListingStatus.ToRussian()}");
            output.WriteLine($"Заявка: {result.RequestStatus.ToRussian()}");
            output.WriteLine($"Договорённость: {result.AgreementStatus.ToRussian()}");
            output.WriteLine($"Сообщений: {result.MessageCount}");
            output.WriteLine($"Отзывов: {result.ReviewCount}");
            output.WriteLine($"Жалоба: {result.ComplaintStatus.ToRussian()}");
            output.WriteLine("Сценарий выполнен успешно.");
            return 0;
        }
        catch (DomainException exception)
        {
            output.WriteLine($"Ошибка сценария: {exception.Message}");
            return 1;
        }
        catch (InvalidOperationException exception)
        {
            output.WriteLine($"Ошибка проверки сценария: {exception.Message}");
            return 1;
        }
    }
}

internal static class RussianStatusText
{
    public static string ToRussian(this ListingStatus status) => status switch
    {
        ListingStatus.OnModeration => "На модерации",
        ListingStatus.NeedsRevision => "На доработке",
        ListingStatus.Rejected => "Отклонено",
        ListingStatus.Published => "Опубликовано",
        ListingStatus.Rented => "Сдано",
        _ => status.ToString()
    };

    public static string ToRussian(this RequestStatus status) => status switch
    {
        RequestStatus.New => "Новая",
        RequestStatus.InDiscussion => "Обсуждение",
        RequestStatus.Rejected => "Отклонена",
        RequestStatus.Rented => "Сдано",
        _ => status.ToString()
    };

    public static string ToRussian(this AgreementStatus status) => status switch
    {
        AgreementStatus.Draft => "Черновик",
        AgreementStatus.Confirmed => "Подтверждена",
        AgreementStatus.Completed => "Завершена",
        _ => status.ToString()
    };

    public static string ToRussian(this ComplaintStatus status) => status switch
    {
        ComplaintStatus.Open => "Открыта",
        ComplaintStatus.Resolved => "Рассмотрена",
        _ => status.ToString()
    };
}

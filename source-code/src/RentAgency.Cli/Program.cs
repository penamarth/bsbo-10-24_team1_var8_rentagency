using RentAgency.Cli.Domain;
using RentAgency.Cli.Scenarios;

namespace RentAgency.Cli;

public static class Program
{
    public static int Main(string[] args) => Run(Console.Out, args);

    public static int Run(TextWriter output, params string[] args)
    {
        int? scenario = null;
        if (args is ["--scenario", var id] && int.TryParse(id, out var number) && number is >= 1 and <= 9)
            scenario = number;
        else if (args is not ([] or ["--all"]))
        {
            output.WriteLine("запуск: --scenario <01–09> или --all (без аргументов — все сценарии)");
            return 2;
        }

        try
        {
            new ScenarioRunner(output).Run(scenario);
            return 0;
        }
        catch (DomainException exception)
        {
            output.WriteLine($"ошибка сценария: {exception.Message}");
            return 1;
        }
        catch (InvalidOperationException exception)
        {
            output.WriteLine($"ошибка проверки сценария: {exception.Message}");
            return 1;
        }
    }
}

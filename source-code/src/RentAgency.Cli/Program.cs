using RentAgency.Cli.Domain;
using RentAgency.Cli.Scenarios;

namespace RentAgency.Cli;

public static class Program
{
    public static int Main(string[] args)
    {
        if (args.Length > 0)
        {
            Console.Error.WriteLine("аргументы не поддерживаются; запустите сценарий без параметров.");
            return 2;
        }

        return Run(Console.Out);
    }

    public static int Run(TextWriter output)
    {
        try
        {
            new ScenarioRunner(output).Run();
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

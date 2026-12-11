namespace RentAgency.Cli.Infrastructure;

public interface IExecutionTrace
{
    void Write(string entry);
}

public sealed class ConsoleExecutionTrace(TextWriter output) : IExecutionTrace
{
    public void Write(string entry) => output.WriteLine(entry);
}

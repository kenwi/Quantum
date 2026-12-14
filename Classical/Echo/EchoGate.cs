namespace Classical.Echo;

/// <summary>
/// Tiny classical gate: output echoes the typed input.
/// </summary>
public class EchoGate<T>(T? input = default)
{
    public T? Input
    {
        get;
        set
        {
            field = value;
            Console.WriteLine($"Set Input to {value}");
        }
    } = input;

    public virtual T? Output
    {
        get
        {
            Console.WriteLine($"Output value is {Input}");
            return Input;
        }
    }
}

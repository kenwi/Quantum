using Classical.Echo;

namespace Classical.And;

/// <summary>
/// Classical AND over boolean-like integer inputs (nonzero = true).
/// </summary>
public sealed class AndGate : EchoGate<int[]>
{
    public override int[]? Output => Input switch
    {
        null or { Length: 0 } => LogAndReturn([], "(empty)"),
        var bits when bits.All(x => x != 0) => LogAndReturn([1], "1"),
        _ => LogAndReturn([0], "0")
    };

    private static int[] LogAndReturn(int[] result, string label)
    {
        Console.WriteLine($"Output value is {label}");
        return result;
    }
}

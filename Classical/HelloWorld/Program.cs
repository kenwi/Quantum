using Classical.And;
using Classical.Echo;

namespace Classical.HelloWorld;

internal static class Program
{
    private static void Main()
    {
        var echo = new EchoGate<int> { Input = 1 };
        _ = echo.Output;

        var andGate = new AndGate { Input = [1, 1] };
        _ = andGate.Output;

        andGate.Input = [1, 0];
        _ = andGate.Output;
    }
}

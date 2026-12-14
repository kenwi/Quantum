using System.Diagnostics;
using System.Text.Json;
using Quantum;
using Rayforge;
using Rayforge.Desktop;
using Raylib_cs;

// On a tiling WM, a normal window is often only half the monitor. Screenshots and
// explicit fullscreen test runs must cover the full display so media matches real use.
bool fullscreen = EnvFlag("QUANTUM_FULLSCREEN") ||
                  !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("QUANTUM_SCREENSHOT"));

int width = 1440;
int height = 900;
ConfigFlags flags = ConfigFlags.VSyncHint;

if (fullscreen)
{
    flags |= ConfigFlags.FullscreenMode;
    if (!TryReadHyprlandMonitorSize(out width, out height))
    {
        // Sensible fallback when hyprctl is unavailable; FullscreenMode still uses the display.
        width = 1920;
        height = 1200;
    }
}
else
{
    flags |= ConfigFlags.ResizableWindow;
}

DesktopRunner.Run<QuantumGame>(new GameOptions
{
    Title = "Quantum",
    Width = width,
    Height = height,
    ScaleMode = CanvasScaleMode.Fit,
    AssetMode = AssetMode.Bundled,
    EnableAudio = false,
    TargetFps = 60,
    ConfigFlags = flags,
});

static bool EnvFlag(string name)
{
    string? value = Environment.GetEnvironmentVariable(name);
    return value is not null &&
           (value == "1" ||
            value.Equals("true", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("yes", StringComparison.OrdinalIgnoreCase));
}

static bool TryReadHyprlandMonitorSize(out int width, out int height)
{
    width = 0;
    height = 0;
    try
    {
        using var process = Process.Start(new ProcessStartInfo
        {
            FileName = "hyprctl",
            Arguments = "monitors -j",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        if (process is null)
        {
            return false;
        }

        string json = process.StandardOutput.ReadToEnd();
        process.WaitForExit(2000);
        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
        {
            return false;
        }

        JsonElement monitor = root[0];
        foreach (JsonElement candidate in root.EnumerateArray())
        {
            if (candidate.TryGetProperty("focused", out JsonElement focused) &&
                focused.ValueKind == JsonValueKind.True)
            {
                monitor = candidate;
                break;
            }
        }

        if (!monitor.TryGetProperty("width", out JsonElement w) ||
            !monitor.TryGetProperty("height", out JsonElement h))
        {
            return false;
        }

        width = w.GetInt32();
        height = h.GetInt32();
        return width > 0 && height > 0;
    }
    catch
    {
        return false;
    }
}

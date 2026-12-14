using Quantum;
using Rayforge;
using Rayforge.Desktop;

DesktopRunner.Run<QuantumGame>(new GameOptions
{
    Title = "Quantum",
    Width = 1440,
    Height = 900,
    ScaleMode = CanvasScaleMode.Fit,
    AssetMode = AssetMode.Bundled,
    EnableAudio = false,
    TargetFps = 60,
});

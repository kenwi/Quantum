using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Quantum;
using Quantum.Web;
using Rayforge;
using Rayforge.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddRayforge<QuantumGame>(options =>
{
    options.Title = "Quantum";
    options.Width = 1440;
    options.Height = 900;
    options.ScaleMode = CanvasScaleMode.Fit;
    options.AssetMode = AssetMode.Bundled;
    options.EnableAudio = false;
    options.RequireUserGesture = false;
});

await builder.Build().RunAsync();

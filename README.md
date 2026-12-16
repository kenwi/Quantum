# Quantum.Visualizer

Educational C# qubit simulator with a portable 3D [Rayforge](https://github.com/kenwi/Rayforge) / [Raylib](https://raylib.com) visualizer. The same `Quantum.Game` library drives a native desktop window and a Blazor WebAssembly page.

A qubit is modeled as

```text
|psi> = alpha|0> + beta|1>
```

with complex amplitudes (normalized so `|alpha|^2 + |beta|^2 = 1`), single-qubit gates, and Born-rule measurement. The 3D view builds Bloch spheres and probability columns from those live amplitudes - not hand-authored scenes per example.

## Requirements

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)
- Local Rayforge packages at `../Rayforge/nuget-local` (from that checkout: `./scripts/pack.sh`)
- A display for the desktop host
- `wasm-tools` for the web host: `dotnet workload install wasm-tools`

`NuGet.config` points at the local Rayforge feed (template-style package references, not framework project references).

## Structure (Rayforge template)

```text
Quantum.Game/       net11.0 library: simulator slices + 3D viz (Rayforge.Core + Raylib-cs)
Quantum.Desktop/    desktop host: GameOptions + DesktopRunner
Quantum.Web/        Blazor WebAssembly host: GameOptions + AddRayforge
Quantum.Cli/        text hello-world demos
Classical/          classical companion gates
Assets/             shared source assets (copied by Assets.props)
Assets.props        asset plumbing for both hosts
Quantum.slnx        solution
```

`Quantum.Game` may use `Rayforge.Core` and `Raylib-cs` only. It must not reference Blazor, JS interop, `Rayforge.Web`, or `Rayforge.Desktop`. Use `Context.IsBrowser` for platform differences; do not add `#if BROWSER`.

HUD titles, buttons, the footer, and lesson popups use Source Sans 3 Regular and Semibold (Paul D. Hunt, Adobe). Standalone `|0>` and `|1>` labels use Source Code Pro Regular at the popup body size. Both families are under the SIL Open Font License 1.1, with Reserved Font Name "Source". The license text and the copyright notice ship in `Assets/fonts/` next to the files.

### Vertical slices inside `Quantum.Game/`

| Slice | Folder | Responsibility |
|-------|--------|----------------|
| Amplitudes | `Amplitudes/` | Complex amplitudes |
| Qubits | `Qubits/` | Single-qubit state, Bloch helpers, Born measure |
| Gates | `Gates/` | `IGate`, Pauli-X, Pauli-Y, Pauli-Z, Hadamard, phase S, CNOT |
| Register | `Register/` | Product register, a 4-amplitude state vector, and a three-qubit vector for teleportation |
| Demos | `Demos/` | Educational tour over live state |
| State / Render | `State/`, `Render/` | Bloch mapping, HUD, hover explainers, UI scale |

## Run

```bash
dotnet restore Quantum.slnx
dotnet run --project Quantum.Desktop   # 3D visualizer (primary)
dotnet run --project Quantum.Web       # browser host
dotnet run --project Quantum.Cli       # text demos
dotnet run --project Classical/Classical.csproj
```

The desktop host opens a 1440x900 window. The web host prints a DevServer URL.

### Tour controls

| Input | Action |
|-------|--------|
| SPACE / Pause button | Toggle AUTO play vs PAUSED (manual) |
| N / ] / Page Up / Next | Next example; stays paused |
| P / [ / Page Down / Prev | Previous example; stays paused |
| 1-9 | Jump to example (paused) |
| I / `i` chip | Toggle the plain-language popup for this example |
| H / Help chip | Toggle scrollable hotkey/controls popup |
| R | Reset tour to first example |
| U / Reload | Restore current example setup (drop edits) |

Auto-play shows a progress bar under the title. Each example stays on screen for 12 to 18 seconds, then advances. SPACE still pauses, and stepping or editing still enters manual mode.

Shared scrollable popup (ELI5 or Help): mouse wheel, Up/Down (or J/K), PgUp/PgDn, Home/End scroll; I/H or Esc closes. Only one popup is open at a time.

### Live value edits

| Input | Action |
|-------|--------|
| Theta / phi sliders | Set Bloch polar angle and relative phase; amplitudes update; 3D redraws |
| Q / E | Nudge theta |
| A / D | Nudge phi |
| Tab / Shift+Tab | Select register wire |
| X / M | Apply Pauli-X or measure the selected wire |
| H gate button | Hadamard (keyboard H opens Help, not the gate) |
| S gate button | Quarter turn around Z (keyboard S saves a screenshot) |
| Red button | Red-axis question on both wires of an entangled pair |
| Circuit button | Open the two-wire grid beside the 3D view. Drag H, X, or CX onto a cell. Each column shows the Bloch disks and pair chances so far, and the 3D scene draws a Bloch pair for that column. A click still cycles empty, H, and X. Clear empties the grid |
| Enter | Hide or show the circuit grid. A focused text field keeps the key |

### Camera and misc

| Input | Action |
|-------|--------|
| O | Toggle auto-orbit |
| Arrow keys | Look around |
| Shift+Up / Shift+Down | Move the camera closer or farther |
| F / HUD chip | Hide or show 2D HUD + hover tips (clean 3D view) |
| `+` / `-` (or keypad) | Scale UI content (45%-200%). The HUD texture always stretches over the full window |
| Ctrl+0 | Reset UI content scale to the default (65%) |
| Hover 3D parts | Educational tooltips when HUD is on |
| S | Screenshot |
| Esc | Close popup if open, otherwise quit |

HUD is drawn into a design-resolution RenderTexture and that texture is always stretched over the whole window (no letterbox, no centered inset). Default content scale is 65% so the overlay starts smaller on a full monitor. `+`/`-` change the design resolution that gets stretched, so widgets look larger or smaller while staying pinned to the screen edges. Mouse hit-testing follows that stretch. With HUD hidden, a small `F show UI` hint stays in the corner.

### Optional capture

`QUANTUM_SCREENSHOT` (and `QUANTUM_FULLSCREEN=1`) open the desktop host in **fullscreen** so the frame matches a full monitor. On a tiling WM a normal window is often only half the display.

```bash
QUANTUM_SCREENSHOT=/tmp/quantum.png QUANTUM_AUTO_QUIT=1 QUANTUM_START_STEP=3 \
  QUANTUM_FORCE_HOVER=StateVector \
  dotnet run --project Quantum.Desktop -c Release
```

Optional: `QUANTUM_UI_ZOOM=0.6` forces content zoom for UI scale checks (blit still fills the window).

## Deploy (web)

```bash
dotnet publish Quantum.Web -c Release -o artifacts/quantum
```

Serve `artifacts/quantum/wwwroot` with a static server that sends `application/wasm`. Do not hand-edit wasm flags; `Rayforge.Web` supplies them through `buildTransitive`.

`<base href="./" />` in `Quantum.Web/wwwroot/index.html` is what lets the same publish run at the site root and under the GitHub Pages project path `/Quantum.Visualizer/`.

The `pages` workflow (`.github/workflows/pages.yml`) publishes that `wwwroot` when `master` is pushed:

1. Pack Rayforge `0.1.0-preview.2` (the preview packages are not on nuget.org).
2. `dotnet publish Quantum.Web -c Release` with the .NET 11 SDK and `wasm-tools`.
3. Add `.nojekyll` so Pages keeps `_framework`, and a `404.html` that returns to `/Quantum.Visualizer/`.
4. Upload the site artifact and deploy it with `deploy-pages`.

GitHub Pages is already enabled for this repository with GitHub Actions as the source. The workflow does not create the site. Pull requests build the site and do not deploy it.

The site is <https://kenwi.github.io/Quantum.Visualizer/>.

## What the examples show

1. Pauli-X swaps `|0>` and `|1>`. On those sure states it matches a classical NOT. The fifty-fifty state `|+>` stays put.
2. Hadamard creates equal superposition; measurement collapses with the Born rule.
3. Hadamard twice returns the start. On `|1>`, the middle step is `|->`: same fifty-fifty chances as `|+>`, with the arrow on the opposite side of the equator.
4. A product-state register applies gates per wire and can measure each bit.

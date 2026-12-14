# Quantum

A small educational C# qubit simulator. It models a single qubit as

```text
|ψ⟩ = α|0⟩ + β|1⟩
```

with complex amplitudes α and β (normalized so `|α|² + |β|² = 1`), applies single-qubit gates, and measures with the Born rule.

## Requirements

- [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0)

## Vertical slices

Code is grouped by capability (not by technical layer):

| Slice | Folder | Responsibility |
|-------|--------|----------------|
| Amplitudes | `Amplitudes/` | Complex amplitudes (`record struct Complex`) |
| Qubits | `Qubits/` | Single-qubit state, Born-rule measure |
| Gates | `Gates/` | `IGate`, Pauli-X, Hadamard |
| Register | `Register/` | Product-state multi-qubit register |
| HelloWorld | `HelloWorld/` | Runnable demos + explanation |

Classical companion uses the same idea: `Classical/Echo`, `Classical/And`, `Classical/HelloWorld`.

## Run the hello-world

From the repository root:

```bash
dotnet run --project Quantum.csproj
```

Or build the whole solution (Quantum + Classical):

```bash
dotnet build Quantum.sln
dotnet run --project Quantum.csproj
```

## What the hello-world shows

`HelloWorld/Program.cs` walks through four short demos:

1. **Pauli-X (quantum NOT)** flips `|0⟩` to `|1⟩`.
2. **Hadamard** puts `|0⟩` into equal superposition; **measurement** collapses to 0 or 1.
3. **Hadamard twice** returns the original state (`H` is its own inverse).
4. A small **product-state register** applies gates per qubit and measures all bits.

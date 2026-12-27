# Contributing to kajarlabs.Framework

Thank you for your interest in contributing to `kajarlabs.Framework` (`libframework`). This guide covers the repository workflow, coding standards, architectural invariants, and verification steps required before opening a pull request.

All repository content — code, comments, documentation, commit messages, issues, and pull requests — must be written in **English**.

---

## Repository Layout

- `libs/` — Core framework and modular NuGet libraries (`IsAotCompatible`, XML documentation enabled):
  - `libs/framework` — `kajarlabs.Framework` (platform, timing, threading, I/O, graphics, scene graph, input, text, audio, bindables, DI)
  - `libs/code-analysis` — `kajarlabs.Framework.CodeAnalysis` (Roslyn source generators and analyzers for `[Cached]`, `[Resolved]`, and `[TestSceneRegistry]`)
  - `libs/transforms` — `kajarlabs.Framework.Scene.Transforms` (easing, interpolation, transform timelines and sequences)
  - `libs/ui` — `kajarlabs.Framework.UI` (`ScreenStack`, flow containers, buttons, scroll containers, `TextBox`)
  - `libs/testing` — `kajarlabs.Framework.Testing` (`TestScene`, `ManualInputTestScene`, `TestSceneClock`, headless runner)
  - `libs/testing-browser` — `kajarlabs.Framework.Testing.Browser` (interactive visual test browser)
  - `libs/testing-xunit` — `kajarlabs.Framework.Testing.Xunit` (xUnit v3 adapter for running `TestScene` suites under `dotnet test`)
- `tests/` — xUnit v3 test suites (`InternalsVisibleTo` is preconfigured for `kajarlabs.Framework.Tests`).
- `samples/` — Runnable sample apps, including `samples/aot-smoke` used for NativeAOT smoke verification.
- `scripts/` — Verification scripts (`check.ps1` / `check.sh`) and shader compilation scripts (`compile-shaders.ps1` / `compile-shaders.sh`).
- `Directory.Build.props` / `Directory.Packages.props` — Shared MSBuild settings (`net11.0`, Roslyn analyzers) and Central Package Management.

---

## Issue & Pull Request Workflow

1. **Start from an issue**: Every change should correspond to a tracked GitHub issue. Open or comment on an issue before implementing new features or architectural changes.
   - When creating an issue, populate **Type** (`Task`, `Feature`, or `Bug`), **Priority**, **Milestone** (when applicable), and **Relationships** (`Blocked by` / `Blocking`).
2. **Branch naming**: Create a branch off `develop` using `<type>/<issue-number>-<short-slug>`:
   - Examples: `feat/129-drawable-get-containing-input-manager`, `fix/194-pending-async-load-cts-dispose-race`, `docs/111-contributing-guidelines`, `chore/132-organize-samples-out-of-program`.
3. **Atomic Conventional Commits**:
   - Use [Conventional Commits](https://www.conventionalcommits.org/): `feat`, `fix`, `docs`, `ci`, `chore`, `test`, `refactor` (append `!` for breaking public API changes, e.g. `feat!:`).
   - Keep commits small, logical, and cohesive (for example: core abstraction, implementation, tests, samples/docs) rather than bundling unrelated changes into one monolithic commit.
4. **Target `develop`**: All pull requests must target `develop` (`gh pr create --base develop`). Keep one issue per PR whenever possible. Never push directly to `develop` or force-push a shared branch.
5. **PR template & linking**: Follow [`.github/pull_request_template.md`](.github/pull_request_template.md) and include `Closes #<issue-number>` in the description.
6. **Labels**: Apply labels defined in [`.github/labels.yml`](.github/labels.yml) (never create ad-hoc labels):
   - Exactly **one primary label**: `feature`, `fix`, `docs`, `ci`, `chore`, or `dependencies`.
   - Add `breaking-change` when introducing a breaking public API change.
   - Add all relevant `area:*` labels (required for `feature`, `fix`, `ci`, or `chore` touching code or build configuration).

---

## Code Style & Static Analysis

Build-time quality gates are strictly enforced across the entire solution ([`Directory.Build.props`](Directory.Build.props) and [`.editorconfig`](.editorconfig)):

- `TreatWarningsAsErrors=true`
- `CodeAnalysisTreatWarningsAsErrors=true`
- `EnforceCodeStyleInBuild=true`
- `AnalysisLevel=latest`, `AnalysisMode=Recommended`, `Nullable=enable`

### Naming & Formatting Conventions (`.editorconfig`)

- **Line endings & encoding**: UTF-8 with `CRLF` for `*.cs` and MSBuild XML files, `LF` for Markdown and scripts.
- **Public / internal / protected members**: `PascalCase` (enforced as error).
- **Private fields, methods, properties, events, local functions**: `camelCase`.
- **Private & local `const` / `static readonly` fields**: `all_lower_snake_case`.
- **Public / internal / protected `const` / `static readonly` fields**: `ALL_UPPER_SNAKE_CASE`.
- **Sealed by default**: Mark concrete classes `sealed` unless intentionally designed as an extensible base class (`Drawable`, `CompositeDrawable`, `Container`, `DrawNode`, `Game`, `GameHost`, `Storage`, `Bindable<T>`).

### Formatting & Warning Suppressions

- To verify formatting locally, run `./scripts/check.ps1` (Windows) or `./scripts/check.sh` (Linux/macOS).
- To apply formatting fixes, run `dotnet format` with `Configuration=Release` to match CI:
  ```bash
  Configuration=Release dotnet format --no-restore
  ```
  Always review `git diff` after running `dotnet format` to ensure source-generated `[Cached]` fields are not mistakenly flagged or removed.
- **Never suppress compiler, analyzer, trim (`IL2xxx`), or AOT (`IL3xxx`) warnings without a written justification** explaining why the suppression is sound.

---

## Architecture, NativeAOT & Native Interop Rules

### NativeAOT & Trimming (`IsAotCompatible`)

All runtime libraries under `libs/` are `IsAotCompatible` and must pass NativeAOT publishing and execution via `samples/aot-smoke`:

- **No runtime reflection** (`System.Reflection`), `dynamic`, `Expression.Compile`, or `System.Reflection.Emit` on runtime hot paths.
- Use compile-time source generators instead:
  - `[Cached]` / `[Resolved]` on `partial` `Drawable` and `Game` types (`kajarlabs.Framework.CodeAnalysis`)
  - `[TestScene]` / `[TestSceneRegistry]` for compile-time test scene discovery
  - `[LoggerMessage]` for structured zero-allocation logging
  - `[LibraryImport]` (never `[DllImport]`) for direct P/Invoke bindings

### Low-Allocation Hot Paths

Per-frame paths (`Game.Update`/`Draw`, `Drawable` invalidation/traversal/draw-node generation, `GpuQuadBatcher`, `SdlGpuRenderer`, `InputManager`, `Scheduler.Update`) must avoid hidden heap allocations:

- No LINQ, boxing, per-frame closures/delegates, or `IEnumerable<T>` / `IReadOnlyList<T>` interface enumeration.
- Prefer `Span<T>`, `ReadOnlySpan<T>`, `params ReadOnlySpan<T>`, bounded `stackalloc`, reusable pre-allocated buffers, or `ArrayPool<T>.Shared` (always returning rented arrays on success, exception, and disposal).
- Keep GPU/math/input snapshots unmanaged-compatible `readonly struct`s with `[StructLayout(LayoutKind.Sequential)]` and `IEquatable<T>`.

### `SDL3-CS` Native Boundary

- All `SDL3-CS` calls and types must stay strictly `internal` inside platform/GPU adapters.
- **No `SDL3` type may appear in any `public` or `protected` API signature.**
- Never widen an `internal` type to `public` solely to test it (`InternalsVisibleTo` is already configured for test assemblies).

### Dependency Management & Third-Party Attribution

- **Central Package Management (CPM)**: All NuGet package versions live exclusively in [`Directory.Packages.props`](Directory.Packages.props). Never add `Version="..."` attributes in `.csproj` files.
- **Third-party code & assets**: Any code adapted from `osu!framework` must retain its original copyright header and be registered in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md). Any newly added third-party library or bundled asset must also be recorded in `THIRD-PARTY-NOTICES.md`.

---

## Testing & Verification

- **Framework**: xUnit v3 (`Microsoft.Testing.Platform`).
- **Host tests**: Any test requiring a `GameHost` must use `HeadlessGameHost` (with `ManualClock` / stubbed backends where appropriate).
- **Isolation**: Tests must be isolated and share no mutable global state (create unique temp directories and clean them up in `Dispose()`).
- **Full local verification** (required before opening a PR):

  ```powershell
  # Windows
  ./scripts/check.ps1
  ```

  ```bash
  # Linux / macOS
  ./scripts/check.sh
  ```

  The verification script runs restore, Release build (0 warnings), `dotnet format --verify-no-changes`, all xUnit v3 test suites, NativeAOT publish and execution of `samples/aot-smoke`, and `dotnet pack`.

- **Shader changes**: Whenever HLSL shader sources change, recompile the embedded shader bytecode before committing:

  ```powershell
  # Windows
  ./scripts/compile-shaders.ps1
  ```

  ```bash
  # Linux / macOS
  ./scripts/compile-shaders.sh
  ```

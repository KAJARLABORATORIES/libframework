# kajarlabs.Framework.Testing.Xunit

xUnit v3 adapter for running runner-agnostic `kajarlabs.Framework.Testing` `TestScene` suites directly under `dotnet test`.

## Highlights

- **Write once, run headless or visually** — execute the exact same `TestScene` classes in CI via `dotnet test` (using `HeadlessGameHost`) and interactively in `kajarlabs.Framework.Testing.Browser`.
- **Simple `[TestSceneFact]` / `TestSceneTestRunner` integration** — surfaces step names and failure diagnostics cleanly in xUnit v3 test runners.

## Installation

```bash
dotnet add package kajarlabs.Framework.Testing.Xunit
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)

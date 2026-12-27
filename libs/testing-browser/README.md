# kajarlabs.Framework.Testing.Browser

Interactive visual `TestBrowserGame` runner built on `kajarlabs.Framework.UI` and `kajarlabs.Framework.Testing` for browsing, filtering, and stepping through `TestScene` suites live.

## Highlights

- **Live visual runner** — inspect rendered `TestScene` drawables in real time with search/filter sidebar, step controls, clock rate adjustment, and interactive toggle/slider steps.
- **NativeAOT-compatible** — consumes compile-time generated `TestSceneRegistry` catalogs with zero reflection.

## Installation

```bash
dotnet add package kajarlabs.Framework.Testing.Browser
```

## Quick Start

```csharp
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Testing.Browser;

using var host = new GameHost(new HostOptions { WindowTitle = "Visual Tests" });
using var browser = new TestBrowserGame(MyTestRegistry.CreateRegistry());
host.Run(browser);
```

## Documentation & Links

- [Documentation Portal](https://learn.kajar.dev/framework/)
- [API Reference](https://learn.kajar.dev/framework/api/)
- [Source Repository](https://github.com/KAJARLABORATORIES/libframework)

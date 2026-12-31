#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_root"

export DOTNET_NOLOGO=1
export DOTNET_CLI_TELEMETRY_OPTOUT=1

packages_dir="artifacts/packages"
rid=""

while [[ $# -gt 0 ]]; do
  case "$1" in
    --packages-dir)
      packages_dir="$2"
      shift 2
      ;;
    --rid)
      rid="$2"
      shift 2
      ;;
    *)
      echo "Unknown option: $1" >&2
      exit 1
      ;;
  esac
done

if [[ -z "$rid" ]]; then
  os="$(uname -s)"
  arch="$(uname -m)"
  case "$arch" in
    x86_64|amd64) arch="x64" ;;
    aarch64|arm64) arch="arm64" ;;
  esac
  case "$os" in
    Linux) rid="linux-$arch" ;;
    Darwin) rid="osx-$arch" ;;
    MINGW*|MSYS*|CYGWIN*) rid="win-$arch" ;;
    *)
      echo "Unsupported OS '$os'; pass --rid explicitly." >&2
      exit 1
      ;;
  esac
fi

if [[ "$packages_dir" != /* ]]; then
  packages_dir="$repo_root/$packages_dir"
fi

if [[ ! -d "$packages_dir" ]]; then
  echo "Packages directory not found: $packages_dir. Run 'dotnet pack -c Release -o artifacts/packages' first." >&2
  exit 1
fi

packages_dir="$(cd "$packages_dir" && pwd)"

echo "==> Stage 1: Inspecting .nupkg and .snupkg metadata, assets, and symbols"
package_version="$(python3 - "$packages_dir" <<'PY'
import os, re, sys, zipfile, xml.etree.ElementTree as ET

pkg_dir = sys.argv[1]
core_matches = [
    (os.path.getmtime(os.path.join(pkg_dir, name)), m.group(1))
    for name in os.listdir(pkg_dir)
    if (m := re.match(r"^kajarlabs\.Framework\.([0-9]+\.[0-9]+\.[0-9]+.*)\.nupkg$", name))
]
if not core_matches:
    sys.exit(f"Could not find kajarlabs.Framework.<version>.nupkg in {pkg_dir}")

core_matches.sort(key=lambda item: item[0], reverse=True)
version = core_matches[0][1]
expected = [
    "kajarlabs.Framework",
    "kajarlabs.Framework.Scene.Transforms",
    "kajarlabs.Framework.UI",
    "kajarlabs.Framework.DevTools",
    "kajarlabs.Framework.DevTools.Mcp",
    "kajarlabs.Framework.Testing",
    "kajarlabs.Framework.Testing.Browser",
    "kajarlabs.Framework.Testing.Xunit",
]

for pkg_id in expected:
    nupkg = os.path.join(pkg_dir, f"{pkg_id}.{version}.nupkg")
    snupkg = os.path.join(pkg_dir, f"{pkg_id}.{version}.snupkg")
    if not os.path.isfile(nupkg):
        sys.exit(f"Missing package: {nupkg}")
    if not os.path.isfile(snupkg):
        sys.exit(f"Missing symbol package: {snupkg}")

    with zipfile.ZipFile(nupkg, "r") as zf:
        names = set(zf.namelist())
        required = {"icon.png", "README.md", f"lib/net11.0/{pkg_id}.dll", f"lib/net11.0/{pkg_id}.xml"}
        if pkg_id == "kajarlabs.Framework":
            required |= {"THIRD-PARTY-NOTICES.md", "analyzers/dotnet/cs/kajarlabs.Framework.CodeAnalysis.dll"}
        missing = required - names
        if missing:
            sys.exit(f"{pkg_id}: missing required entries in {nupkg}: {sorted(missing)}")

        nuspec_name = f"{pkg_id}.nuspec"
        if nuspec_name not in names:
            sys.exit(f"{pkg_id}: missing {nuspec_name}")

        root = ET.fromstring(zf.read(nuspec_name))
        ns = {"n": root.tag.split("}")[0].lstrip("{")} if "}" in root.tag else {}
        def find_text(path):
            el = root.find(path, ns)
            return el.text.strip() if el is not None and el.text else ""

        if find_text("n:metadata/n:icon") != "icon.png":
            sys.exit(f"{pkg_id}: expected <icon>icon.png</icon>")
        if find_text("n:metadata/n:readme") != "README.md":
            sys.exit(f"{pkg_id}: expected <readme>README.md</readme>")
        if not find_text("n:metadata/n:tags"):
            sys.exit(f"{pkg_id}: missing <tags> metadata")

        repo_el = root.find("n:metadata/n:repository", ns)
        if repo_el is None or repo_el.attrib.get("type") != "git" or not repo_el.attrib.get("commit"):
            sys.exit(f"{pkg_id}: missing SourceLink <repository type='git' commit='...' /> metadata")

        for dep in root.findall("n:metadata/n:dependencies/n:group/n:dependency", ns):
            dep_id = dep.attrib.get("id", "")
            exclude = dep.attrib.get("exclude", "")
            if dep_id == "kajarlabs.Framework.CodeAnalysis":
                sys.exit(f"{pkg_id}: leaked non-packable dependency kajarlabs.Framework.CodeAnalysis")
            if dep_id.startswith("kajarlabs.Framework") and dep_id != "kajarlabs.Framework.NativeLibraries.Audio":
                if "Analyzers" in exclude:
                    sys.exit(f"{pkg_id}: internal dependency '{dep_id}' excludes Analyzers (exclude='{exclude}')")

    with zipfile.ZipFile(snupkg, "r") as szf:
        pdb_path = f"lib/net11.0/{pkg_id}.pdb"
        if pdb_path not in szf.namelist():
            sys.exit(f"{pkg_id}: missing {pdb_path} in {snupkg}")
        magic = szf.read(pdb_path)[:4]
        if magic != b"BSJB":
            sys.exit(f"{pkg_id}: PDB in {snupkg} is not a valid Portable PDB (magic={magic!r})")

    print(f"  OK: {pkg_id}.{version} (.nupkg + .snupkg)", file=sys.stderr)

print(version)
PY
)"

xunit_v3_version="$(python3 - "$repo_root/Directory.Packages.props" <<'PY'
import sys, xml.etree.ElementTree as ET
root = ET.parse(sys.argv[1]).getroot()
el = root.find(".//XunitV3Version")
if el is None or not el.text:
    sys.exit("Could not read XunitV3Version from Directory.Packages.props")
print(el.text.strip())
PY
)"

temp_root="$(mktemp -d "${TMPDIR:-/tmp}/kajarlabs-pkg-verify.XXXXXX")"
trap 'rm -rf "$temp_root"' EXIT

cp "$repo_root/global.json" "$temp_root/global.json"

cat > "$temp_root/nuget.config" <<EOF
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-libframework" value="$packages_dir" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
EOF

export NUGET_PACKAGES="$temp_root/nuget-cache"

echo "==> Stage 2: External NativeAOT consumer (satellite-only packages, $rid)"
aot_dir="$temp_root/AotSatelliteConsumer"
mkdir -p "$aot_dir"

cat > "$aot_dir/AotSatelliteConsumer.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <PublishAot>true</PublishAot>
    <TrimmerSingleWarn>false</TrimmerSingleWarn>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="kajarlabs.Framework.UI" Version="$package_version" />
    <PackageReference Include="kajarlabs.Framework.Scene.Transforms" Version="$package_version" />
    <PackageReference Include="kajarlabs.Framework.Testing" Version="$package_version" />
    <PackageReference Include="kajarlabs.Framework.Testing.Browser" Version="$package_version" />
    <PackageReference Include="kajarlabs.Framework.DevTools.Mcp" Version="$package_version" />
  </ItemGroup>
</Project>
EOF

cat > "$aot_dir/Program.cs" <<'CSHARP'
using System.Numerics;
using kajarlabs.Framework;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.DevTools;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Scene.Transforms;
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.UI;

var registry = ExternalAotRegistry.CreateRegistry();
if (registry.Scenes.Count != 1)
    throw new InvalidOperationException($"Expected 1 generated TestScene, got {registry.Scenes.Count}.");

var testResult = HeadlessTestSceneRunner.Run(registry.Scenes[0]);
if (!testResult.Succeeded || testResult.PassedSteps != 2)
    throw new InvalidOperationException($"External TestScene failed: {testResult.FailureException}");

using var host = new HeadlessGameHost();
using var session = new DevToolsSession(host);
using var game = new ExternalConsumerGame(host, session);
host.RunFrames(game, 200);

if (!game.Verified)
    throw new InvalidOperationException("ExternalConsumerGame did not complete verification.");

if (host.Renderer.LastFrameQuadCount < 1)
    throw new InvalidOperationException($"Expected rendered quads >= 1, got {host.Renderer.LastFrameQuadCount}.");

Console.WriteLine($"External NativeAOT consumer verified (quads={host.Renderer.LastFrameQuadCount}, scenes={registry.Scenes.Count}).");
return 0;

internal sealed record ConsumerToken(string Value);

internal sealed partial class ExternalConsumerGame : Game
{
    private readonly HeadlessGameHost host;
    private readonly DevToolsSession session;

    [Cached]
    private readonly ConsumerToken token = new("from-nuget");

    private ConsumerChild? child;
    private Box? animatedBox;
    private int frames;

    public ExternalConsumerGame(HeadlessGameHost host, DevToolsSession session)
    {
        this.host = host;
        this.session = session;
    }

    public bool Verified { get; private set; }

    protected override void Load()
    {
        child = new ConsumerChild();
        animatedBox = new Box
        {
            Size = new Vector2(64f, 64f),
            Color = Color4.CYAN,
        };

        var flow = new FillFlowContainer
        {
            Direction = FillDirection.Vertical,
            Spacing = new Vector2(0f, 8f),
            AutoSizeAxes = Axes.Both,
        };

        flow.Add(new SpriteText { Text = "kajarlabs.Framework NuGet Smoke" });
        flow.Add(new Button { Size = new Vector2(140f, 36f), Text = "Click" });
        flow.Add(new SliderBar<float> { Size = new Vector2(140f, 24f) });
        flow.Add(new ToggleSwitch());
        flow.Add(animatedBox);
        flow.Add(child);

        Root.Add(flow);
        animatedBox.MoveTo(new Vector2(40f, 0f), 100, Easing.OutQuint);
    }

    protected override void Update()
    {
        frames++;
        if (frames < 8)
            return;

        if (child?.ResolvedToken.Value != "from-nuget")
            throw new InvalidOperationException("Transitive [Cached]/[Resolved] dependency injection failed.");

        if (session.Host != Host)
            throw new InvalidOperationException("DevToolsSession host mismatch.");

        if (host.Renderer.LastFrameQuadCount < 1)
        {
            Thread.Sleep(1);
            return;
        }

        Verified = true;
        host.Exit();
    }
}

internal sealed partial class ConsumerChild : Drawable
{
    [Resolved]
    public ConsumerToken ResolvedToken { get; private set; } = null!;
}

[TestScene(Name = "External Packaging Smoke", Group = "Packaging")]
internal sealed partial class ExternalPackagingScene : TestScene
{
    private int count;

    public ExternalPackagingScene()
    {
        AddStep("increment", () => count++);
        AddAssert("count is 1", () => TestAssert.Equal(1, count));
    }
}

[TestSceneRegistry]
internal static partial class ExternalAotRegistry;
CSHARP

aot_out="$temp_root/aot-out"
dotnet publish "$aot_dir/AotSatelliteConsumer.csproj" -c Release -r "$rid" -o "$aot_out"
exe=""
if [[ "$rid" == win-* ]]; then
  exe=".exe"
fi
"$aot_out/AotSatelliteConsumer$exe"

echo "==> Stage 3: External xUnit v3 consumer (kajarlabs.Framework.Testing.Xunit only)"
xunit_dir="$temp_root/XunitSatelliteConsumer"
mkdir -p "$xunit_dir"

cat > "$xunit_dir/XunitSatelliteConsumer.csproj" <<EOF
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
    <TestingPlatformDotnetTestSupport>true</TestingPlatformDotnetTestSupport>
  </PropertyGroup>
  <ItemGroup>
    <Using Include="Xunit" />
  </ItemGroup>
  <ItemGroup>
    <PackageReference Include="kajarlabs.Framework.Testing.Xunit" Version="$package_version" />
    <PackageReference Include="xunit.v3.mtp-v2" Version="$xunit_v3_version" />
  </ItemGroup>
</Project>
EOF

cat > "$xunit_dir/ExternalSceneTests.cs" <<'CSHARP'
using kajarlabs.Framework.Testing;
using kajarlabs.Framework.Testing.Xunit;

[assembly: AssemblyFixture(typeof(HeadlessTestHostFixture))]

namespace ExternalXunitConsumer;

public sealed class ExternalSceneTests : TestSceneTestBase
{
    public ExternalSceneTests(HeadlessTestHostFixture fixture, ITestOutputHelper output)
        : base(fixture, output)
    {
    }

    [Fact]
    public void TransitiveRegistryAndRunnerWorkFromTestingXunitPackageOnly()
    {
        var registry = ExternalXunitRegistry.CreateRegistry();
        Assert.Single(registry.Scenes);

        var result = RunTestScene<ExternalXunitScene>();
        Assert.True(result.Succeeded);
        Assert.Equal(2, result.PassedSteps);
    }
}

[TestScene(Name = "External xUnit Scene", Group = "Packaging")]
internal sealed partial class ExternalXunitScene : TestScene
{
    private int value;

    public ExternalXunitScene()
    {
        AddStep("set value", () => value = 42);
        AddAssert("value is 42", () => TestAssert.Equal(42, value));
    }
}

[TestSceneRegistry]
internal static partial class ExternalXunitRegistry;
CSHARP

(cd "$xunit_dir" && dotnet test -c Release)

echo "All packed NuGet package verifications passed."

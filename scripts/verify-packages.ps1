param(
    [string]$PackagesDir = "artifacts/packages",
    [string]$Rid = ""
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
Push-Location $repoRoot

$tempRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("kajarlabs-pkg-verify-" + [System.Guid]::NewGuid().ToString("N"))

try {
    $env:DOTNET_NOLOGO = "1"
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

    if ([string]::IsNullOrWhiteSpace($Rid)) {
        $arch = [System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
        if ($IsLinux) {
            $Rid = "linux-$arch"
        } elseif ($IsMacOS) {
            $Rid = "osx-$arch"
        } else {
            $Rid = "win-$arch"
        }
    }

    $resolvedPackagesDir = if ([System.IO.Path]::IsPathRooted($PackagesDir)) {
        $PackagesDir
    } else {
        Join-Path $repoRoot $PackagesDir
    }

    if (-not (Test-Path $resolvedPackagesDir)) {
        throw "Packages directory not found: $resolvedPackagesDir. Run 'dotnet pack -c Release -o artifacts/packages' first."
    }

    $resolvedPackagesDir = (Resolve-Path $resolvedPackagesDir).Path

    # Detect package version from kajarlabs.Framework.<version>.nupkg
    $corePkg = Get-ChildItem -Path $resolvedPackagesDir -Filter "kajarlabs.Framework.*.nupkg" |
        Where-Object { $_.Name -match '^kajarlabs\.Framework\.([0-9]+\.[0-9]+\.[0-9]+.*)\.nupkg$' } |
        Sort-Object LastWriteTimeUtc -Descending |
        Select-Object -First 1

    if ($null -eq $corePkg) {
        throw "Could not find kajarlabs.Framework.<version>.nupkg in $resolvedPackagesDir."
    }

    [void]($corePkg.Name -match '^kajarlabs\.Framework\.([0-9]+\.[0-9]+\.[0-9]+.*)\.nupkg$')
    $packageVersion = $Matches[1]
    Write-Host "==> Verifying kajarlabs.Framework packages version $packageVersion ($Rid)" -ForegroundColor Cyan

    # Read XunitV3Version from Directory.Packages.props
    [xml]$packagesProps = Get-Content (Join-Path $repoRoot "Directory.Packages.props")
    $xunitV3Version = $packagesProps.Project.PropertyGroup.XunitV3Version
    if ([string]::IsNullOrWhiteSpace($xunitV3Version)) {
        throw "Could not read XunitV3Version from Directory.Packages.props."
    }

    $expectedPackages = @(
        "kajarlabs.Framework",
        "kajarlabs.Framework.Scene.Transforms",
        "kajarlabs.Framework.UI",
        "kajarlabs.Framework.DevTools",
        "kajarlabs.Framework.DevTools.Mcp",
        "kajarlabs.Framework.Testing",
        "kajarlabs.Framework.Testing.Browser",
        "kajarlabs.Framework.Testing.Xunit"
    )

    Write-Host "==> Stage 1: Inspecting .nupkg and .snupkg metadata, assets, and symbols" -ForegroundColor Cyan
    Add-Type -AssemblyName System.IO.Compression.FileSystem

    foreach ($pkgId in $expectedPackages) {
        $nupkgPath = Join-Path $resolvedPackagesDir "$pkgId.$packageVersion.nupkg"
        $snupkgPath = Join-Path $resolvedPackagesDir "$pkgId.$packageVersion.snupkg"

        if (-not (Test-Path $nupkgPath)) { throw "Missing package: $nupkgPath" }
        if (-not (Test-Path $snupkgPath)) { throw "Missing symbol package: $snupkgPath" }

        $zip = [System.IO.Compression.ZipFile]::OpenRead($nupkgPath)
        try {
            $entryNames = @($zip.Entries | ForEach-Object { $_.FullName })
            foreach ($required in @("icon.png", "README.md", "lib/net11.0/$pkgId.dll", "lib/net11.0/$pkgId.xml")) {
                if ($entryNames -notcontains $required) {
                    throw "${pkgId}: missing required entry '$required' in $nupkgPath"
                }
            }

            if ($pkgId -eq "kajarlabs.Framework") {
                foreach ($coreRequired in @("THIRD-PARTY-NOTICES.md", "analyzers/dotnet/cs/kajarlabs.Framework.CodeAnalysis.dll")) {
                    if ($entryNames -notcontains $coreRequired) {
                        throw "${pkgId}: missing required core entry '$coreRequired' in $nupkgPath"
                    }
                }
            }

            $nuspecEntry = $zip.Entries | Where-Object { $_.FullName -eq "$pkgId.nuspec" } | Select-Object -First 1
            if ($null -eq $nuspecEntry) { throw "${pkgId}: missing $pkgId.nuspec" }

            $reader = New-Object System.IO.StreamReader($nuspecEntry.Open())
            try {
                [xml]$nuspec = $reader.ReadToEnd()
            } finally {
                $reader.Dispose()
            }

            $meta = $nuspec.package.metadata
            if ($meta.icon -ne "icon.png") { throw "${pkgId}: expected <icon>icon.png</icon>, got '$($meta.icon)'" }
            if ($meta.readme -ne "README.md") { throw "${pkgId}: expected <readme>README.md</readme>, got '$($meta.readme)'" }
            if ([string]::IsNullOrWhiteSpace($meta.tags)) { throw "${pkgId}: missing <tags> metadata" }
            if ($meta.repository.type -ne "git" -or [string]::IsNullOrWhiteSpace($meta.repository.commit)) {
                throw "${pkgId}: missing SourceLink <repository type='git' commit='...' /> metadata"
            }

            $deps = @($meta.dependencies.group.dependency)
            foreach ($dep in $deps) {
                if ($null -eq $dep) { continue }
                if ($dep.id -eq "kajarlabs.Framework.CodeAnalysis") {
                    throw "${pkgId}: leaked non-packable dependency kajarlabs.Framework.CodeAnalysis"
                }
                if ($dep.id.StartsWith("kajarlabs.Framework") -and $dep.id -ne "kajarlabs.Framework.NativeLibraries.Audio") {
                    if ($dep.exclude -and $dep.exclude.Contains("Analyzers")) {
                        throw "${pkgId}: internal dependency '$($dep.id)' excludes Analyzers (exclude='$($dep.exclude)')"
                    }
                }
            }
        } finally {
            $zip.Dispose()
        }

        $szip = [System.IO.Compression.ZipFile]::OpenRead($snupkgPath)
        try {
            $pdbEntry = $szip.Entries | Where-Object { $_.FullName -eq "lib/net11.0/$pkgId.pdb" } | Select-Object -First 1
            if ($null -eq $pdbEntry) {
                throw "${pkgId}: missing lib/net11.0/$pkgId.pdb in $snupkgPath"
            }
            $pdbStream = $pdbEntry.Open()
            try {
                $magic = New-Object byte[] 4
                $read = $pdbStream.Read($magic, 0, 4)
                $sig = [System.Text.Encoding]::ASCII.GetString($magic, 0, $read)
                if ($sig -ne "BSJB") {
                    throw "${pkgId}: PDB in $snupkgPath is not a valid Portable PDB (magic='$sig')"
                }
            } finally {
                $pdbStream.Dispose()
            }
        } finally {
            $szip.Dispose()
        }

        Write-Host "  OK: $pkgId.$packageVersion (.nupkg + .snupkg)" -ForegroundColor Green
    }

    # Prepare isolated external consumer workspace outside the repository
    New-Item -ItemType Directory -Path $tempRoot -Force | Out-Null
    Copy-Item (Join-Path $repoRoot "global.json") (Join-Path $tempRoot "global.json")

    $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local-libframework" value="$resolvedPackagesDir" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
"@
    Set-Content -Path (Join-Path $tempRoot "nuget.config") -Value $nugetConfig -Encoding UTF8

    $isolatedCache = Join-Path $tempRoot "nuget-cache"
    $previousNuGetPackages = $env:NUGET_PACKAGES
    $env:NUGET_PACKAGES = $isolatedCache

    try {
        Write-Host "==> Stage 2: External NativeAOT consumer (satellite-only packages)" -ForegroundColor Cyan
        $aotDir = Join-Path $tempRoot "AotSatelliteConsumer"
        New-Item -ItemType Directory -Path $aotDir -Force | Out-Null

        $aotCsproj = @"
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
    <PackageReference Include="kajarlabs.Framework.UI" Version="$packageVersion" />
    <PackageReference Include="kajarlabs.Framework.Scene.Transforms" Version="$packageVersion" />
    <PackageReference Include="kajarlabs.Framework.Testing" Version="$packageVersion" />
    <PackageReference Include="kajarlabs.Framework.Testing.Browser" Version="$packageVersion" />
    <PackageReference Include="kajarlabs.Framework.DevTools.Mcp" Version="$packageVersion" />
  </ItemGroup>
</Project>
"@
        Set-Content -Path (Join-Path $aotDir "AotSatelliteConsumer.csproj") -Value $aotCsproj -Encoding UTF8

        $aotProgram = @'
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
'@
        Set-Content -Path (Join-Path $aotDir "Program.cs") -Value $aotProgram -Encoding UTF8

        $aotOut = Join-Path $tempRoot "aot-out"
        dotnet publish (Join-Path $aotDir "AotSatelliteConsumer.csproj") -c Release -r $Rid -o $aotOut
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        $exe = if ($Rid.StartsWith("win-")) { ".exe" } else { "" }
        & (Join-Path $aotOut "AotSatelliteConsumer$exe")
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        Write-Host "==> Stage 3: External xUnit v3 consumer (kajarlabs.Framework.Testing.Xunit only)" -ForegroundColor Cyan
        $xunitDir = Join-Path $tempRoot "XunitSatelliteConsumer"
        New-Item -ItemType Directory -Path $xunitDir -Force | Out-Null

        $xunitCsproj = @"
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
    <PackageReference Include="kajarlabs.Framework.Testing.Xunit" Version="$packageVersion" />
    <PackageReference Include="xunit.v3.mtp-v2" Version="$xunitV3Version" />
  </ItemGroup>
</Project>
"@
        Set-Content -Path (Join-Path $xunitDir "XunitSatelliteConsumer.csproj") -Value $xunitCsproj -Encoding UTF8

        $xunitTests = @'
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
'@
        Set-Content -Path (Join-Path $xunitDir "ExternalSceneTests.cs") -Value $xunitTests -Encoding UTF8

        Push-Location $xunitDir
        try {
            dotnet test -c Release
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        } finally {
            Pop-Location
        }
    } finally {
        $env:NUGET_PACKAGES = $previousNuGetPackages
    }

    Write-Host "All packed NuGet package verifications passed." -ForegroundColor Green
}
finally {
    Pop-Location
    if (Test-Path $tempRoot) {
        Remove-Item $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}

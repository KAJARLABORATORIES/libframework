using System.Numerics;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.UI;

namespace kajarlabs.Framework.Testing.Browser.Controls;

/// <summary>
/// Masked central viewport that mounts the active <see cref="TestScene"/> over a configurable backdrop.
/// </summary>
internal sealed class SceneViewport : Container
{
    private readonly Box backdrop;
    private readonly Container sceneHost;

    public SceneViewport(bool useContrastBackdrop)
    {
        RelativeSizeAxes = Axes.Both;
        Size = Vector2.One;
        Padding = new MarginPadding(BrowserTheme.SIDEBAR_WIDTH, BrowserTheme.TOOLBAR_HEIGHT, BrowserTheme.STEP_PANEL_WIDTH, 0f);
        Depth = 2f;

        var maskContainer = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Masking = true,
        };

        backdrop = new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Color = useContrastBackdrop ? BrowserTheme.VIEWPORT_CONTRAST_BG : BrowserTheme.VIEWPORT_DARK_BG,
            Depth = 1f,
        };

        sceneHost = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Depth = 0f,
        };

        maskContainer.AddRange([backdrop, sceneHost]);
        Add(maskContainer);
    }

    public void SetContrastBackdrop(bool useContrast)
        => backdrop.Color = useContrast ? BrowserTheme.VIEWPORT_CONTRAST_BG : BrowserTheme.VIEWPORT_DARK_BG;

    public void ClearScene()
        => sceneHost.Clear(disposeImmediately: true);

    public void MountScene(TestScene scene)
    {
        ArgumentNullException.ThrowIfNull(scene);
        sceneHost.Add(scene);
    }
}

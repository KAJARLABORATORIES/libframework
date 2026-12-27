using System.Numerics;
using System.Text;
using kajarlabs.Framework.Bindables;
using kajarlabs.Framework.DependencyInjection;
using kajarlabs.Framework.Input;
using kajarlabs.Framework.Numerics;
using kajarlabs.Framework.Platform;
using kajarlabs.Framework.Scene;
using kajarlabs.Framework.Text;

namespace kajarlabs.Framework.UI;

/// <summary>
/// A single-line interactive text input control supporting <see cref="Rune"/>-safe Unicode editing,
/// caret and selection navigation, horizontal auto-scrolling, <see cref="IClipboard"/> Cut/Copy/Paste,
/// and full OS IME pre-edit composition with candidate window positioning.
/// </summary>
public partial class TextBox : CompositeDrawable, IHasCurrentValue<string>
{
    private const float default_width = 240f;
    private const float default_height = 36f;
    private const float default_corner_radius = 6f;
    private const float default_caret_width = 2f;
    private const float default_border_thickness = 1.5f;
    private const float default_ime_underline_thickness = 2f;
    private const double caret_blink_half_period_ms = 500.0;
    private const double triple_click_time_ms = 400.0;
    private const float triple_click_distance = 10f;

    private readonly Action<ValueChangedEvent<string>> onCurrentValueChangedAction;
    private readonly Action<bool> onCurrentDisabledChangedAction;
    private readonly Container textViewport;
    private readonly Container textContent;
    private Container? defaultBorder;

    [Resolved(CanBeNull = true)]
    private IClipboard? resolvedClipboard;

    [Resolved(CanBeNull = true)]
    private GameWindow? resolvedWindow;

    [Resolved(CanBeNull = true)]
    private InputManager? resolvedInputManager;

    private Bindable<string> current;
    private string text = string.Empty;
    private int selectionAnchor;
    private bool isSyncingCurrent;

    private double caretBlinkTimer;
    private double lastDoubleClickTime = double.MinValue;
    private Vector2 lastDoubleClickPosition;
    private bool isPointerSelecting;
    private bool wasTripleClickOnMouseDown;

    private RectangleF? lastSentInputArea;
    private float lastSentCursorOffset;
    private bool visualLayoutDirty = true;
    private bool isCommitting;

    /// <summary>
    /// Initializes a new instance of the <see cref="TextBox"/> class.
    /// </summary>
    public TextBox()
    {
        Size = new Vector2(default_width, default_height);

        onCurrentValueChangedAction = onCurrentValueChanged;
        onCurrentDisabledChangedAction = onCurrentDisabledChanged;

        current = new Bindable<string>(string.Empty);
        attachCurrent(current);

        textViewport = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            Masking = true,
            Padding = MarginPadding.FromHorizontalVertical(8f, 4f),
            Depth = 2f,
        };

        textContent = new Container
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

        textViewport.Add(textContent);
        AddInternal(textViewport);

        Masking = true;
        CornerRadius = default_corner_radius;
        BorderThickness = default_border_thickness;
        syncDefaultBorderAndViewport();
    }

    /// <summary>
    /// Occurs when the user commits text (for example via <see cref="Key.Enter"/> or <see cref="CommitOnFocusLost"/>),
    /// passing <c>(sender, isNewText)</c>.
    /// </summary>
    public event Action<TextBox, bool>? OnCommit;

    /// <summary>
    /// Gets or sets the bindable holding the committed text value.
    /// </summary>
    public Bindable<string> Current
    {
        get => current;
        set
        {
            ArgumentNullException.ThrowIfNull(value);

            if (ReferenceEquals(current, value))
                return;

            detachCurrent(current);
            current = value;
            attachCurrent(current);
            syncFromCurrentValue(current.Value);
            UpdateVisualState();
        }
    }

    /// <summary>
    /// Gets or sets the current text value. <see langword="null"/> values are normalized to <see cref="string.Empty"/>,
    /// line breaks are stripped, and <see cref="LengthLimit"/> is enforced without splitting surrogate pairs.
    /// </summary>
    public string Text
    {
        get => text;
        set
        {
            var normalized = normalizeAndClampText(value);

            if (string.Equals(text, normalized, StringComparison.Ordinal))
                return;

            applyTextChange(normalized, newCaretIndex: normalized.Length, newAnchorIndex: normalized.Length, updateCurrentBindable: true);
        }
    }

    /// <summary>
    /// Gets or sets the placeholder text displayed when <see cref="Text"/> and <see cref="ImeCompositionText"/> are empty.
    /// </summary>
    public string PlaceholderText
    {
        get => field;
        set
        {
            var normalized = value ?? string.Empty;

            if (string.Equals(field, normalized, StringComparison.Ordinal))
                return;

            field = normalized;
            PlaceholderLabel?.Text = normalized;
            markVisualLayoutDirty();
        }
    } = string.Empty;

    /// <summary>
    /// Gets or sets the font used for both <see cref="Text"/> and <see cref="PlaceholderText"/>.
    /// </summary>
    public FontUsage Font
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            TextLabel?.Font = value;
            PlaceholderLabel?.Font = value;
            markVisualLayoutDirty();
        }
    } = FontUsage.DEFAULT;

    /// <summary>
    /// Gets or sets the interior padding separating the text viewport from the control bounds.
    /// </summary>
    public MarginPadding TextPadding
    {
        get => textViewport.Padding;
        set
        {
            if (textViewport.Padding == value)
                return;

            textViewport.Padding = value;
            markVisualLayoutDirty();
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether user edits to text are blocked while still allowing focus, selection, and copy.
    /// </summary>
    public bool ReadOnly
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;

            if (value)
                clearImeComposition();

            markVisualLayoutDirty();
            UpdateVisualState();
            syncTextInputArea();
        }
    }

    /// <summary>
    /// Gets or sets the optional maximum number of Unicode scalar values (<see cref="Rune"/>s) permitted in <see cref="Text"/>.
    /// </summary>
    public int? LengthLimit
    {
        get => field;
        set
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), value, "LengthLimit cannot be negative.");

            if (field == value)
                return;

            field = value;

            if (value is { } limit)
            {
                var clamped = truncateToRuneLimit(text, limit);

                if (!string.Equals(clamped, text, StringComparison.Ordinal))
                    applyTextChange(clamped, Math.Min(CaretIndex, clamped.Length), Math.Min(selectionAnchor, clamped.Length), updateCurrentBindable: !current.Disabled);
            }
        }
    }

    /// <summary>
    /// Gets or sets a value indicating whether losing focus automatically triggers <see cref="Commit(bool)"/>.
    /// Defaults to <see langword="false"/>.
    /// </summary>
    public bool CommitOnFocusLost { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether pressing <see cref="Key.Enter"/> releases keyboard focus after committing.
    /// Defaults to <see langword="true"/>.
    /// </summary>
    public bool ReleaseFocusOnCommit { get; set; } = true;

    /// <summary>
    /// Gets or sets the width of the blinking text caret in local units.
    /// </summary>
    public float CaretWidth
    {
        get => field;
        set
        {
            if (!float.IsFinite(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(nameof(value), value, "CaretWidth must be finite and positive.");

            if (field.Equals(value))
                return;

            field = value;
            markVisualLayoutDirty();
        }
    } = default_caret_width;

    /// <summary>
    /// Gets the current caret UTF-16 character index within <see cref="Text"/>.
    /// </summary>
    public int CaretIndex { get; private set; }

    /// <summary>
    /// Gets the inclusive start UTF-16 character index of the active selection within <see cref="Text"/>.
    /// </summary>
    public int SelectionStart => Math.Min(selectionAnchor, CaretIndex);

    /// <summary>
    /// Gets the exclusive end UTF-16 character index of the active selection within <see cref="Text"/>.
    /// </summary>
    public int SelectionEnd => Math.Max(selectionAnchor, CaretIndex);

    /// <summary>
    /// Gets the UTF-16 length of the active selection.
    /// </summary>
    public int SelectionLength => SelectionEnd - SelectionStart;

    /// <summary>
    /// Gets a value indicating whether a non-empty text range is currently selected.
    /// </summary>
    public bool HasSelection => selectionAnchor != CaretIndex;

    /// <summary>
    /// Gets the currently selected substring of <see cref="Text"/>, or <see cref="string.Empty"/> when nothing is selected.
    /// </summary>
    public string SelectedText
        => HasSelection ? text[SelectionStart..SelectionEnd] : string.Empty;

    /// <summary>
    /// Gets the active IME pre-edit composition string, or <see cref="string.Empty"/> when inactive.
    /// </summary>
    public string ImeCompositionText { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the UTF-16 start index of the active sub-selection within <see cref="ImeCompositionText"/>.
    /// </summary>
    public int ImeCompositionSelectionStart { get; private set; }

    /// <summary>
    /// Gets the UTF-16 length of the active sub-selection within <see cref="ImeCompositionText"/>.
    /// </summary>
    public int ImeCompositionSelectionLength { get; private set; }

    /// <summary>
    /// Gets a value indicating whether an IME pre-edit composition is currently active.
    /// </summary>
    public bool HasImeComposition => ImeCompositionText.Length > 0;

    /// <summary>
    /// Gets the current horizontal scroll offset of the inner text content in local units.
    /// </summary>
    public float ScrollOffset { get; private set; }

    /// <summary>
    /// Gets or sets the background color in the resting unfocused state.
    /// </summary>
    public Color4 BackgroundColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x161B22FF);

    /// <summary>
    /// Gets or sets the background color while this text box holds keyboard focus.
    /// </summary>
    public Color4 BackgroundFocusedColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x1C2128FF);

    /// <summary>
    /// Gets or sets the background color while <see cref="ReadOnly"/> or <see cref="Bindable{T}.Disabled"/> is <see langword="true"/>.
    /// </summary>
    public Color4 BackgroundReadOnlyColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x12161CFF);

    /// <summary>
    /// Gets or sets the border color when unfocused.
    /// </summary>
    public Color4 BorderUnfocusedColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x30363DFF);

    /// <summary>
    /// Gets or sets the border color while focused.
    /// </summary>
    public Color4 BorderFocusedColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x58A6FFFF);

    /// <summary>
    /// Gets or sets the text foreground color.
    /// </summary>
    public Color4 TextColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.WHITE;

    /// <summary>
    /// Gets or sets the placeholder foreground color.
    /// </summary>
    public Color4 PlaceholderColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x8B949EFF);

    /// <summary>
    /// Gets or sets the caret color.
    /// </summary>
    public Color4 CaretColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.WHITE;

    /// <summary>
    /// Gets or sets the selection highlight color.
    /// </summary>
    public Color4 SelectionColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x388BFD66);

    /// <summary>
    /// Gets or sets the underline color drawn beneath active IME pre-edit composition text.
    /// </summary>
    public Color4 ImeCompositionUnderlineColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x58A6FFFF);

    /// <summary>
    /// Gets or sets the highlight color for the active sub-selection inside an IME pre-edit composition.
    /// </summary>
    public Color4 ImeCompositionSelectionColor
    {
        get => field;
        set
        {
            if (field == value)
                return;

            field = value;
            UpdateVisualState();
        }
    } = Color4.FromRgba(0x58A6FF55);

    /// <inheritdoc />
    public override bool AcceptsFocus => true;

    /// <inheritdoc />
    public override bool RequestsTextInput => !ReadOnly && !current.Disabled;

    /// <summary>
    /// Gets the background drawable created by <see cref="CreateBackground"/> once loaded.
    /// </summary>
    protected internal Drawable? Background { get; private set; }

    /// <summary>
    /// Gets the border drawable created by <see cref="CreateBorder"/> once loaded.
    /// </summary>
    protected internal Drawable? Border { get; private set; }

    /// <summary>
    /// Gets the <see cref="SpriteText"/> rendering <see cref="Text"/> (and active IME composition) once loaded.
    /// </summary>
    protected internal SpriteText? TextLabel { get; private set; }

    /// <summary>
    /// Gets the <see cref="SpriteText"/> rendering <see cref="PlaceholderText"/> once loaded.
    /// </summary>
    protected internal SpriteText? PlaceholderLabel { get; private set; }

    /// <summary>
    /// Gets the caret drawable created by <see cref="CreateCaret"/> once loaded.
    /// </summary>
    protected internal Drawable? Caret { get; private set; }

    /// <summary>
    /// Gets the selection highlight drawable created by <see cref="CreateSelectionHighlight"/> once loaded.
    /// </summary>
    protected internal Drawable? SelectionHighlight { get; private set; }

    /// <summary>
    /// Gets the IME underline drawable created by <see cref="CreateImeUnderline"/> once loaded.
    /// </summary>
    protected internal Drawable? ImeUnderline { get; private set; }

    /// <summary>
    /// Gets the IME sub-selection highlight drawable created by <see cref="CreateImeSelectionHighlight"/> once loaded.
    /// </summary>
    protected internal Drawable? ImeSelectionHighlight { get; private set; }

    private bool canEdit => !ReadOnly && !current.Disabled;

    /// <summary>
    /// Selects all text in the box and moves the caret to the end.
    /// </summary>
    public void SelectAll()
    {
        clearImeComposition();
        setSelection(0, text.Length);
    }

    /// <summary>
    /// Collapses any active selection to the current caret position.
    /// </summary>
    public void ClearSelection()
        => setSelection(CaretIndex, CaretIndex);

    /// <summary>
    /// Moves the caret to <paramref name="charIndex"/> (clamped to a valid <see cref="Rune"/> boundary),
    /// optionally extending the selection from the existing anchor.
    /// </summary>
    public void MoveCaretTo(int charIndex, bool extendSelection = false)
    {
        var clamped = clampToRuneBoundary(text, charIndex);
        setSelection(extendSelection ? selectionAnchor : clamped, clamped);
    }

    /// <summary>
    /// Commits any pending IME composition, raises <see cref="OnCommit"/>, and optionally releases focus.
    /// </summary>
    public void Commit(bool newText = true)
    {
        if (isCommitting)
            return;

        isCommitting = true;

        try
        {
            if (HasImeComposition)
            {
                var committed = ImeCompositionText;
                clearImeComposition();
                insertTextAtSelection(committed);
            }

            OnCommit?.Invoke(this, newText);

            if (ReleaseFocusOnCommit && HasFocus && resolvedInputManager is not null && ReferenceEquals(resolvedInputManager.FocusedDrawable, this))
                resolvedInputManager.ChangeFocus(null);
        }
        finally
        {
            isCommitting = false;
        }
    }

    /// <summary>
    /// Copies <see cref="SelectedText"/> to the host <see cref="IClipboard"/> if a non-empty selection exists.
    /// </summary>
    /// <returns><see langword="true"/> if text was copied; otherwise <see langword="false"/>.</returns>
    public bool Copy()
    {
        if (!HasSelection || resolvedClipboard is null)
            return false;

        resolvedClipboard.SetText(SelectedText);
        return true;
    }

    /// <summary>
    /// Copies <see cref="SelectedText"/> to the host <see cref="IClipboard"/> and removes the selected range if editable.
    /// </summary>
    /// <returns><see langword="true"/> if text was cut; otherwise <see langword="false"/>.</returns>
    public bool Cut()
    {
        if (!HasSelection)
            return false;

        resolvedClipboard?.SetText(SelectedText);

        if (!canEdit)
            return false;

        clearImeComposition();
        deleteSelectionCore();
        return true;
    }

    /// <summary>
    /// Pastes sanitized single-line plain text from the host <see cref="IClipboard"/> at the current caret/selection.
    /// </summary>
    /// <returns><see langword="true"/> if text was inserted; otherwise <see langword="false"/>.</returns>
    public bool Paste()
    {
        if (!canEdit || resolvedClipboard is null)
            return false;

        var clipboardText = resolvedClipboard.GetText();

        if (string.IsNullOrEmpty(clipboardText))
            return false;

        clearImeComposition();
        return insertTextAtSelection(clipboardText);
    }

    /// <inheritdoc />
    protected override void Load()
    {
        base.Load();

        Background = CreateBackground();
        Background.Depth = 4f;
        AddInternal(Background);

        Border = CreateBorder();

        if (!ReferenceEquals(Border, defaultBorder))
            defaultBorder = null;

        if (Border is not null)
        {
            Border.Depth = 0f;
            AddInternal(Border);
        }

        syncDefaultBorderAndViewport();

        SelectionHighlight = CreateSelectionHighlight();
        SelectionHighlight.Depth = 3f;
        textContent.Add(SelectionHighlight);

        ImeSelectionHighlight = CreateImeSelectionHighlight();
        ImeSelectionHighlight.Depth = 2f;
        textContent.Add(ImeSelectionHighlight);

        PlaceholderLabel = CreatePlaceholderLabel();
        PlaceholderLabel.Depth = 1f;
        PlaceholderLabel.Text = PlaceholderText;
        PlaceholderLabel.Font = Font;
        textContent.Add(PlaceholderLabel);

        TextLabel = CreateTextLabel();
        TextLabel.Depth = 1f;
        TextLabel.Font = Font;
        textContent.Add(TextLabel);

        ImeUnderline = CreateImeUnderline();
        ImeUnderline.Depth = 0.5f;
        textContent.Add(ImeUnderline);

        Caret = CreateCaret();
        Caret.Depth = 0f;
        textContent.Add(Caret);

        markVisualLayoutDirty();
        syncVisualLayout();
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void LoadComplete()
    {
        base.LoadComplete();
        markVisualLayoutDirty();
        syncVisualLayout();
        UpdateVisualState();
    }

    /// <inheritdoc />
    protected override void Update()
    {
        base.Update();

        syncVisualLayout();

        if (Caret is not null)
        {
            var canShowCaret = HasFocus && canEdit && (!HasSelection || HasImeComposition);

            if (canShowCaret)
            {
                caretBlinkTimer += Math.Max(0.0, ElapsedFrameTime);

                if (caretBlinkTimer >= caret_blink_half_period_ms * 2.0)
                    caretBlinkTimer %= caret_blink_half_period_ms * 2.0;

                var blinkVisible = caretBlinkTimer < caret_blink_half_period_ms;
                var targetAlpha = blinkVisible ? 1f : 0f;

                if (!Caret.Alpha.Equals(targetAlpha))
                    Caret.Alpha = targetAlpha;
            }
            else if (Caret.Alpha != 0f)
            {
                Caret.Alpha = 0f;
            }
        }

        syncTextInputArea();
    }

    /// <summary>
    /// Creates the background drawable for this text box.
    /// </summary>
    protected virtual Drawable CreateBackground()
        => new Box
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
        };

    /// <summary>
    /// Creates the optional border outline drawable for this text box, or <see langword="null"/> to omit it.
    /// </summary>
    protected virtual Drawable? CreateBorder()
    {
        var border = new Container
        {
            RelativeSizeAxes = Axes.Both,
            Size = Vector2.One,
            CornerRadius = CornerRadius,
            BorderThickness = BorderThickness,
            BorderColor = Color4.WHITE,
            MaskingSmoothness = MaskingSmoothness,
        };

        defaultBorder = border;
        return border;
    }

    /// <summary>
    /// Creates the <see cref="SpriteText"/> used to render the text and active IME composition.
    /// </summary>
    protected virtual SpriteText CreateTextLabel()
        => new()
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

    /// <summary>
    /// Creates the <see cref="SpriteText"/> used to render <see cref="PlaceholderText"/>.
    /// </summary>
    protected virtual SpriteText CreatePlaceholderLabel()
        => new()
        {
            Anchor = Anchor.CentreLeft,
            Origin = Anchor.CentreLeft,
        };

    /// <summary>
    /// Creates the caret indicator drawable.
    /// </summary>
    protected virtual Drawable CreateCaret()
        => new Box
        {
            Width = CaretWidth,
        };

    /// <summary>
    /// Creates the selection highlight drawable.
    /// </summary>
    protected virtual Drawable CreateSelectionHighlight()
        => new Box();

    /// <summary>
    /// Creates the underline drawable displayed beneath active IME pre-edit composition text.
    /// </summary>
    protected virtual Drawable CreateImeUnderline()
        => new Box
        {
            Height = default_ime_underline_thickness,
        };

    /// <summary>
    /// Creates the highlight drawable for the active sub-selection inside an IME pre-edit composition.
    /// </summary>
    protected virtual Drawable CreateImeSelectionHighlight()
        => new Box();

    /// <summary>
    /// Updates colors of visual child components in response to focus, read-only, or color property changes.
    /// </summary>
    protected virtual void UpdateVisualState()
    {
        Background?.Color = !canEdit
            ? BackgroundReadOnlyColor
            : HasFocus
                ? BackgroundFocusedColor
                : BackgroundColor;

        Border?.Color = HasFocus ? BorderFocusedColor : BorderUnfocusedColor;
        TextLabel?.Color = TextColor;
        PlaceholderLabel?.Color = PlaceholderColor;
        Caret?.Color = CaretColor;
        SelectionHighlight?.Color = SelectionColor;
        ImeUnderline?.Color = ImeCompositionUnderlineColor;
        ImeSelectionHighlight?.Color = ImeCompositionSelectionColor;
    }

    /// <summary>
    /// Forwards the current viewport text input candidate area and cursor offset to <see cref="GameWindow.SetTextInputArea"/>.
    /// </summary>
    protected virtual void UpdateTextInputArea(RectangleF? area, float cursorOffset)
        => resolvedWindow?.SetTextInputArea(area, cursorOffset);

    /// <inheritdoc />
    protected override void OnInvalidate(Invalidation invalidation, InvalidationSource source)
    {
        base.OnInvalidate(invalidation, source);

        if (source == InvalidationSource.Self && (invalidation & Invalidation.DrawNode) != Invalidation.None)
            syncDefaultBorderAndViewport();

        if ((invalidation & (Invalidation.Geometry | Invalidation.Layout | Invalidation.DrawInfo)) != Invalidation.None)
            markVisualLayoutDirty();
    }

    private void syncDefaultBorderAndViewport()
    {
        if (textViewport is not null)
        {
            textViewport.CornerRadius = CornerRadius;
            textViewport.MaskingSmoothness = MaskingSmoothness;
        }

        if (defaultBorder is not null)
        {
            defaultBorder.CornerRadius = CornerRadius;
            defaultBorder.BorderThickness = BorderThickness;
            defaultBorder.MaskingSmoothness = MaskingSmoothness;
        }
    }

    /// <inheritdoc />
    protected override void OnFocus(FocusEvent e)
    {
        base.OnFocus(e);
        resetCaretBlink();
        UpdateVisualState();
        syncTextInputArea();
    }

    /// <inheritdoc />
    protected override void OnFocusLost(FocusLostEvent e)
    {
        base.OnFocusLost(e);
        isPointerSelecting = false;
        clearImeComposition();

        if (CommitOnFocusLost && !isCommitting)
            Commit(newText: true);

        UpdateVisualState();
        syncTextInputArea();
    }

    /// <inheritdoc />
    protected override bool OnMouseDown(MouseDownEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        clearImeComposition();
        resetCaretBlink();

        if (Time - lastDoubleClickTime <= triple_click_time_ms
            && Vector2.DistanceSquared(e.ScreenSpaceMousePosition, lastDoubleClickPosition) <= triple_click_distance * triple_click_distance)
        {
            wasTripleClickOnMouseDown = true;
            lastDoubleClickTime = double.MinValue;
            isPointerSelecting = false;
            SelectAll();
            return true;
        }

        wasTripleClickOnMouseDown = false;
        var hitIndex = getCharIndexAtScreenPosition(e.ScreenSpaceMousePosition);
        isPointerSelecting = true;

        if (e.ShiftPressed)
            setSelection(selectionAnchor, hitIndex);
        else
            setSelection(hitIndex, hitIndex);

        return true;
    }

    /// <inheritdoc />
    protected override bool OnMouseMove(MouseMoveEvent e)
    {
        if (!isPointerSelecting)
            return false;

        var hitIndex = getCharIndexAtScreenPosition(e.ScreenSpaceMousePosition);
        setSelection(selectionAnchor, hitIndex);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDragStart(DragStartEvent e)
    {
        if (e.Button != MouseButton.Left || !isPointerSelecting)
            return false;

        var hitIndex = getCharIndexAtScreenPosition(e.ScreenSpaceMousePosition);
        setSelection(selectionAnchor, hitIndex);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnDrag(DragEvent e)
    {
        if (!isPointerSelecting)
            return false;

        var hitIndex = getCharIndexAtScreenPosition(e.ScreenSpaceMousePosition);
        setSelection(selectionAnchor, hitIndex);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnMouseUp(MouseUpEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        isPointerSelecting = false;
        return true;
    }

    /// <inheritdoc />
    protected override void OnDragEnd(DragEndEvent e)
    {
        isPointerSelecting = false;
    }

    /// <inheritdoc />
    protected override bool OnClick(ClickEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        if (wasTripleClickOnMouseDown)
        {
            wasTripleClickOnMouseDown = false;
            return true;
        }

        return true;
    }

    /// <inheritdoc />
    protected override bool OnDoubleClick(DoubleClickEvent e)
    {
        if (e.Button != MouseButton.Left)
            return false;

        clearImeComposition();
        isPointerSelecting = false;
        var hitIndex = getCharIndexAtScreenPosition(e.ScreenSpaceMousePosition);
        selectWordAt(hitIndex);
        lastDoubleClickTime = Time;
        lastDoubleClickPosition = e.ScreenSpaceMousePosition;
        return true;
    }

    /// <inheritdoc />
    protected override bool OnTextInput(TextInputEvent e)
    {
        if (!HasFocus || !canEdit)
            return false;

        clearImeComposition();
        insertTextAtSelection(e.Text);
        return true;
    }

    /// <inheritdoc />
    protected override bool OnTextEditing(TextEditingEvent e)
    {
        if (!HasFocus || !canEdit)
            return false;

        if (e.Text.Length == 0)
        {
            clearImeComposition();
            return true;
        }

        ImeCompositionText = e.Text;
        ImeCompositionSelectionStart = e.Start;
        ImeCompositionSelectionLength = e.Length;
        resetCaretBlink();
        markVisualLayoutDirty();
        syncVisualLayout();
        syncTextInputArea();
        return true;
    }

    /// <inheritdoc />
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (!HasFocus)
            return false;

        var modifiers = e.Modifiers;
        var primary = modifiers.HasPrimaryShortcut;
        var wordModifier = modifiers.HasWordNavigationModifier;
        var shift = modifiers.HasShift;

        if (HasImeComposition)
        {
            if (e.Key == Key.Escape)
            {
                clearImeComposition();
                return true;
            }

            // Let the OS IME own navigation/editing keys while a pre-edit composition is open.
            return false;
        }

        if (primary && !modifiers.HasAlt)
        {
            switch (e.Key)
            {
                case Key.A:
                    SelectAll();
                    return true;

                case Key.C:
                    Copy();
                    return true;

                case Key.X:
                    Cut();
                    return true;

                case Key.V:
                    Paste();
                    return true;
            }
        }

        switch (e.Key)
        {
            case Key.Left:
                navigateLeft(wordModifier, shift);
                return true;

            case Key.Right:
                navigateRight(wordModifier, shift);
                return true;

            case Key.Home:
                MoveCaretTo(0, extendSelection: shift);
                return true;

            case Key.End:
                MoveCaretTo(text.Length, extendSelection: shift);
                return true;

            case Key.Backspace:
                handleBackspace(wordModifier);
                return true;

            case Key.Delete:
                handleDelete(wordModifier);
                return true;

            case Key.Enter:
            case Key.KeypadEnter:
                if (!e.Repeat)
                    Commit(newText: true);
                return true;

            case Key.Escape:
                if (!e.Repeat && resolvedInputManager is not null && ReferenceEquals(resolvedInputManager.FocusedDrawable, this))
                    resolvedInputManager.ChangeFocus(null);
                return true;

            default:
                return false;
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            detachCurrent(current);
            OnCommit = null;
            clearSentTextInputArea();
        }

        base.Dispose(disposing);
    }

    private void attachCurrent(Bindable<string> target)
    {
        target.BindValueChanged(onCurrentValueChangedAction);
        target.BindDisabledChanged(onCurrentDisabledChangedAction);
    }

    private void detachCurrent(Bindable<string> target)
    {
        target.ValueChanged -= onCurrentValueChangedAction;
        target.DisabledChanged -= onCurrentDisabledChangedAction;
    }

    private void onCurrentValueChanged(ValueChangedEvent<string> change)
    {
        if (isSyncingCurrent)
            return;

        syncFromCurrentValue(change.NewValue);
    }

    private void onCurrentDisabledChanged(bool disabled)
    {
        if (disabled)
            clearImeComposition();

        markVisualLayoutDirty();
        UpdateVisualState();
        syncTextInputArea();
    }

    private void syncFromCurrentValue(string? incoming)
    {
        clearImeComposition();
        var normalized = normalizeAndClampText(incoming);
        text = normalized;
        var clampedCaret = Math.Min(CaretIndex, normalized.Length);
        var clampedAnchor = Math.Min(selectionAnchor, normalized.Length);
        CaretIndex = clampToRuneBoundary(normalized, clampedCaret);
        selectionAnchor = clampToRuneBoundary(normalized, clampedAnchor);
        resetCaretBlink();
        markVisualLayoutDirty();
        syncVisualLayout();
    }

    private string normalizeAndClampText(string? value)
    {
        var sanitized = sanitizeSingleLine(value);

        if (LengthLimit is { } limit)
            sanitized = truncateToRuneLimit(sanitized, limit);

        return sanitized;
    }

    private void applyTextChange(string newText, int newCaretIndex, int newAnchorIndex, bool updateCurrentBindable)
    {
        text = newText;
        CaretIndex = clampToRuneBoundary(newText, newCaretIndex);
        selectionAnchor = clampToRuneBoundary(newText, newAnchorIndex);
        resetCaretBlink();

        if (updateCurrentBindable && !current.Disabled && !string.Equals(current.Value, newText, StringComparison.Ordinal))
        {
            isSyncingCurrent = true;

            try
            {
                current.Value = newText;
            }
            finally
            {
                isSyncingCurrent = false;
            }
        }

        markVisualLayoutDirty();
        syncVisualLayout();
        syncTextInputArea();
    }

    private bool insertTextAtSelection(string? rawInput)
    {
        if (!canEdit)
            return false;

        var sanitized = sanitizeInputString(rawInput);

        if (sanitized.Length == 0)
            return false;

        var selStart = SelectionStart;
        var selEnd = SelectionEnd;

        if (LengthLimit is { } limit)
        {
            var prefixRunes = countRunes(text.AsSpan(0, selStart));
            var suffixRunes = countRunes(text.AsSpan(selEnd));
            var remainingRunes = Math.Max(0, limit - (prefixRunes + suffixRunes));
            sanitized = truncateToRuneLimit(sanitized, remainingRunes);

            if (sanitized.Length == 0 && !HasSelection)
                return false;
        }

        var nextText = string.Concat(text.AsSpan(0, selStart), sanitized, text.AsSpan(selEnd));
        var nextCaret = selStart + sanitized.Length;
        applyTextChange(nextText, nextCaret, nextCaret, updateCurrentBindable: true);
        return true;
    }

    private void deleteSelectionCore()
    {
        var selStart = SelectionStart;
        var selEnd = SelectionEnd;
        var nextText = string.Concat(text.AsSpan(0, selStart), text.AsSpan(selEnd));
        applyTextChange(nextText, selStart, selStart, updateCurrentBindable: true);
    }

    private void handleBackspace(bool wordModifier)
    {
        if (!canEdit)
            return;

        if (HasSelection)
        {
            deleteSelectionCore();
            return;
        }

        if (CaretIndex <= 0)
            return;

        var deleteFrom = wordModifier
            ? getPreviousWordStart(text, CaretIndex)
            : getPreviousRuneStart(text, CaretIndex);

        var nextText = string.Concat(text.AsSpan(0, deleteFrom), text.AsSpan(CaretIndex));
        applyTextChange(nextText, deleteFrom, deleteFrom, updateCurrentBindable: true);
    }

    private void handleDelete(bool wordModifier)
    {
        if (!canEdit)
            return;

        if (HasSelection)
        {
            deleteSelectionCore();
            return;
        }

        if (CaretIndex >= text.Length)
            return;

        var deleteTo = wordModifier
            ? getNextWordEnd(text, CaretIndex)
            : getNextRuneEnd(text, CaretIndex);

        var nextText = string.Concat(text.AsSpan(0, CaretIndex), text.AsSpan(deleteTo));
        applyTextChange(nextText, CaretIndex, CaretIndex, updateCurrentBindable: true);
    }

    private void navigateLeft(bool wordModifier, bool extendSelection)
    {
        if (!extendSelection && HasSelection && !wordModifier)
        {
            var start = SelectionStart;
            setSelection(start, start);
            return;
        }

        var target = wordModifier
            ? getPreviousWordStart(text, CaretIndex)
            : getPreviousRuneStart(text, CaretIndex);

        MoveCaretTo(target, extendSelection);
    }

    private void navigateRight(bool wordModifier, bool extendSelection)
    {
        if (!extendSelection && HasSelection && !wordModifier)
        {
            var end = SelectionEnd;
            setSelection(end, end);
            return;
        }

        var target = wordModifier
            ? getNextWordEnd(text, CaretIndex)
            : getNextRuneEnd(text, CaretIndex);

        MoveCaretTo(target, extendSelection);
    }

    private void setSelection(int anchorIndex, int caretIndex)
    {
        var clampedAnchor = clampToRuneBoundary(text, anchorIndex);
        var clampedCaret = clampToRuneBoundary(text, caretIndex);

        if (selectionAnchor == clampedAnchor && CaretIndex == clampedCaret)
            return;

        selectionAnchor = clampedAnchor;
        CaretIndex = clampedCaret;
        resetCaretBlink();
        markVisualLayoutDirty();
        syncVisualLayout();
        syncTextInputArea();
    }

    private void selectWordAt(int charIndex)
    {
        if (text.Length == 0)
        {
            setSelection(0, 0);
            return;
        }

        var (start, end) = getWordBoundsAt(text, charIndex);
        setSelection(start, end);
    }

    private void clearImeComposition()
    {
        if (ImeCompositionText.Length == 0 && ImeCompositionSelectionStart == 0 && ImeCompositionSelectionLength == 0)
            return;

        ImeCompositionText = string.Empty;
        ImeCompositionSelectionStart = 0;
        ImeCompositionSelectionLength = 0;
        markVisualLayoutDirty();
        syncVisualLayout();
        syncTextInputArea();
    }

    private void resetCaretBlink()
    {
        caretBlinkTimer = 0.0;
    }

    private void markVisualLayoutDirty()
    {
        visualLayoutDirty = true;
    }

    private void syncVisualLayout()
    {
        if (!visualLayoutDirty || TextLabel is null)
            return;

        visualLayoutDirty = false;

        var hasIme = HasImeComposition;
        var displayedText = hasIme
            ? string.Concat(text.AsSpan(0, SelectionStart), ImeCompositionText, text.AsSpan(SelectionEnd))
            : text;

        if (!string.Equals(TextLabel.Text, displayedText, StringComparison.Ordinal))
            TextLabel.Text = displayedText;

        var lineHeight = TextLabel.LineHeight > 0f ? TextLabel.LineHeight : Font.Size;
        var textBounds = TextLabel.TextBounds;
        var viewportWidth = MathF.Max(0f, textViewport.DrawSize.X - textViewport.Padding.TotalHorizontal);

        textContent.Size = new Vector2(MathF.Max(viewportWidth, textBounds.X + CaretWidth), lineHeight);

        if (PlaceholderLabel is not null)
        {
            var showPlaceholder = displayedText.Length == 0 && PlaceholderText.Length > 0;
            PlaceholderLabel.Alpha = showPlaceholder ? 1f : 0f;
        }

        var displayedCaretIndex = hasIme
            ? SelectionStart + Math.Clamp(ImeCompositionSelectionStart + ImeCompositionSelectionLength, 0, ImeCompositionText.Length)
            : CaretIndex;

        var caretX = TextLabel.GetCaretX(displayedCaretIndex);

        if (Caret is not null)
        {
            Caret.X = caretX;
            Caret.Size = new Vector2(CaretWidth, lineHeight);
        }

        if (SelectionHighlight is not null)
        {
            if (!hasIme && HasSelection)
            {
                var startX = TextLabel.GetCaretX(SelectionStart);
                var endX = TextLabel.GetCaretX(SelectionEnd);
                SelectionHighlight.Alpha = 1f;
                SelectionHighlight.X = startX;
                SelectionHighlight.Size = new Vector2(MathF.Max(0f, endX - startX), lineHeight);
            }
            else
            {
                SelectionHighlight.Alpha = 0f;
            }
        }

        if (ImeUnderline is not null)
        {
            if (hasIme)
            {
                var imeStartX = TextLabel.GetCaretX(SelectionStart);
                var imeEndX = TextLabel.GetCaretX(SelectionStart + ImeCompositionText.Length);
                ImeUnderline.Alpha = 1f;
                ImeUnderline.X = imeStartX;
                ImeUnderline.Y = MathF.Max(0f, lineHeight - default_ime_underline_thickness);
                ImeUnderline.Size = new Vector2(MathF.Max(0f, imeEndX - imeStartX), default_ime_underline_thickness);
            }
            else
            {
                ImeUnderline.Alpha = 0f;
            }
        }

        if (ImeSelectionHighlight is not null)
        {
            if (hasIme && ImeCompositionSelectionLength > 0)
            {
                var subStart = SelectionStart + Math.Clamp(ImeCompositionSelectionStart, 0, ImeCompositionText.Length);
                var subEnd = SelectionStart + Math.Clamp(ImeCompositionSelectionStart + ImeCompositionSelectionLength, 0, ImeCompositionText.Length);
                var subStartX = TextLabel.GetCaretX(subStart);
                var subEndX = TextLabel.GetCaretX(subEnd);
                ImeSelectionHighlight.Alpha = 1f;
                ImeSelectionHighlight.X = subStartX;
                ImeSelectionHighlight.Size = new Vector2(MathF.Max(0f, subEndX - subStartX), lineHeight);
            }
            else
            {
                ImeSelectionHighlight.Alpha = 0f;
            }
        }

        updateHorizontalScroll(caretX, textBounds.X, viewportWidth);
    }

    private void updateHorizontalScroll(float caretX, float textWidth, float viewportWidth)
    {
        var maxScroll = MathF.Max(0f, textWidth + CaretWidth - viewportWidth);
        var nextOffset = Math.Clamp(ScrollOffset, 0f, maxScroll);

        if (caretX - nextOffset < 0f)
            nextOffset = caretX;
        else if (caretX + CaretWidth - nextOffset > viewportWidth)
            nextOffset = MathF.Max(0f, caretX + CaretWidth - viewportWidth);

        nextOffset = Math.Clamp(nextOffset, 0f, maxScroll);
        ScrollOffset = nextOffset;

        var targetX = -nextOffset;

        if (!textContent.X.Equals(targetX))
            textContent.X = targetX;
    }

    private void syncTextInputArea()
    {
        if (!HasFocus || !canEdit || TextLabel is null)
        {
            clearSentTextInputArea();
            return;
        }

        var viewportBounds = textViewport.ScreenSpaceDrawQuad.AABB;

        if (viewportBounds.IsEmpty)
            return;

        var displayedCaretIndex = HasImeComposition
            ? SelectionStart + Math.Clamp(ImeCompositionSelectionStart + ImeCompositionSelectionLength, 0, ImeCompositionText.Length)
            : CaretIndex;

        var localCaretX = TextLabel.GetCaretX(displayedCaretIndex);
        var screenCaretX = TextLabel.ToScreenSpace(new Vector2(localCaretX, 0f)).X;
        var cursorOffset = Math.Clamp(screenCaretX - viewportBounds.X, 0f, viewportBounds.Width);

        if (lastSentInputArea == viewportBounds && lastSentCursorOffset.Equals(cursorOffset))
            return;

        lastSentInputArea = viewportBounds;
        lastSentCursorOffset = cursorOffset;
        UpdateTextInputArea(viewportBounds, cursorOffset);
    }

    private void clearSentTextInputArea()
    {
        if (lastSentInputArea is null)
            return;

        lastSentInputArea = null;
        lastSentCursorOffset = 0f;
        UpdateTextInputArea(null, 0f);
    }

    private int getCharIndexAtScreenPosition(Vector2 screenSpacePosition)
    {
        if (TextLabel is null || text.Length == 0)
            return 0;

        syncVisualLayout();

        if (!TextLabel.TryToLocalSpace(screenSpacePosition, out var localPoint))
            return CaretIndex;

        return clampToRuneBoundary(text, TextLabel.GetCharIndexAtX(localPoint.X));
    }

    private static string sanitizeSingleLine(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var span = value.AsSpan();

        if (span.IndexOfAny('\r', '\n') < 0)
            return value;

        return string.Create(span.Length, value, static (dest, src) =>
        {
            var write = 0;

            for (var i = 0; i < src.Length; i++)
            {
                var ch = src[i];

                if (ch is not ('\r' or '\n'))
                    dest[write++] = ch;
            }

            if (write < dest.Length)
                dest[write..].Clear();
        }).TrimEnd('\0');
    }

    private static string sanitizeInputString(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var hasFilteredChar = false;

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];

            if (ch is '\r' or '\n' || char.IsControl(ch))
            {
                hasFilteredChar = true;
                break;
            }
        }

        if (!hasFilteredChar)
            return value;

        var keptLength = 0;

        for (var i = 0; i < value.Length; i++)
        {
            var ch = value[i];

            if (ch is not ('\r' or '\n') && !char.IsControl(ch))
                keptLength++;
        }

        if (keptLength == 0)
            return string.Empty;

        return string.Create(keptLength, value, static (dest, src) =>
        {
            var write = 0;

            for (var i = 0; i < src.Length; i++)
            {
                var ch = src[i];

                if (ch is not ('\r' or '\n') && !char.IsControl(ch))
                    dest[write++] = ch;
            }
        });
    }

    private static int countRunes(ReadOnlySpan<char> span)
    {
        var count = 0;
        var index = 0;

        while (index < span.Length)
        {
            _ = decodeNextRune(span, ref index);
            count++;
        }

        return count;
    }

    private static string truncateToRuneLimit(string value, int maxRunes)
    {
        if (maxRunes <= 0 || value.Length == 0)
            return string.Empty;

        var span = value.AsSpan();
        var runeCount = 0;
        var index = 0;

        while (index < span.Length)
        {
            if (runeCount == maxRunes)
                return value[..index];

            _ = decodeNextRune(span, ref index);
            runeCount++;
        }

        return value;
    }

    private static int clampToRuneBoundary(string value, int index)
    {
        if (index <= 0 || value.Length == 0)
            return 0;

        if (index >= value.Length)
            return value.Length;

        if (char.IsLowSurrogate(value[index]) && char.IsHighSurrogate(value[index - 1]))
            return index - 1;

        return index;
    }

    private static int getPreviousRuneStart(string value, int index)
    {
        if (index <= 0)
            return 0;

        var prev = Math.Min(index, value.Length) - 1;

        if (prev > 0 && char.IsLowSurrogate(value[prev]) && char.IsHighSurrogate(value[prev - 1]))
            prev--;

        return prev;
    }

    private static int getNextRuneEnd(string value, int index)
    {
        if (index >= value.Length)
            return value.Length;

        var pos = Math.Max(0, index);
        _ = decodeNextRune(value.AsSpan(), ref pos);
        return pos;
    }

    private static int getPreviousWordStart(string value, int index)
    {
        var pos = clampToRuneBoundary(value, index);

        if (pos <= 0)
            return 0;

        var span = value.AsSpan();

        // Skip whitespace immediately preceding the caret.
        while (pos > 0)
        {
            var prev = getPreviousRuneStart(value, pos);
            var rune = decodeRuneAt(span, prev);

            if (!Rune.IsWhiteSpace(rune))
                break;

            pos = prev;
        }

        if (pos <= 0)
            return 0;

        var targetStart = getPreviousRuneStart(value, pos);
        var targetIsWord = isWordRune(decodeRuneAt(span, targetStart));
        pos = targetStart;

        while (pos > 0)
        {
            var prev = getPreviousRuneStart(value, pos);
            var rune = decodeRuneAt(span, prev);

            if (Rune.IsWhiteSpace(rune) || isWordRune(rune) != targetIsWord)
                break;

            pos = prev;
        }

        return pos;
    }

    private static int getNextWordEnd(string value, int index)
    {
        var pos = clampToRuneBoundary(value, index);

        if (pos >= value.Length)
            return value.Length;

        var span = value.AsSpan();

        while (pos < value.Length)
        {
            var next = pos;
            var rune = decodeNextRune(span, ref next);

            if (!Rune.IsWhiteSpace(rune))
                break;

            pos = next;
        }

        if (pos >= value.Length)
            return value.Length;

        var targetIsWord = isWordRune(decodeRuneAt(span, pos));

        while (pos < value.Length)
        {
            var next = pos;
            var rune = decodeNextRune(span, ref next);

            if (Rune.IsWhiteSpace(rune) || isWordRune(rune) != targetIsWord)
                break;

            pos = next;
        }

        return pos;
    }

    private static (int Start, int End) getWordBoundsAt(string value, int charIndex)
    {
        if (value.Length == 0)
            return (0, 0);

        var clamped = clampToRuneBoundary(value, charIndex);

        if (clamped == value.Length)
            clamped = getPreviousRuneStart(value, value.Length);

        var span = value.AsSpan();
        var anchorRune = decodeRuneAt(span, clamped);
        var kind = classifyRune(anchorRune);

        var start = clamped;

        while (start > 0)
        {
            var prev = getPreviousRuneStart(value, start);

            if (classifyRune(decodeRuneAt(span, prev)) != kind)
                break;

            start = prev;
        }

        var end = getNextRuneEnd(value, clamped);

        while (end < value.Length)
        {
            var next = end;
            var rune = decodeNextRune(span, ref next);

            if (classifyRune(rune) != kind)
                break;

            end = next;
        }

        return (start, end);
    }

    private static int classifyRune(Rune rune)
        => Rune.IsWhiteSpace(rune) ? 0 : isWordRune(rune) ? 1 : 2;

    private static bool isWordRune(Rune rune)
        => Rune.IsLetterOrDigit(rune) || rune.Value == '_';

    private static Rune decodeNextRune(ReadOnlySpan<char> span, ref int index)
    {
        var status = Rune.DecodeFromUtf16(span[index..], out var rune, out var charsConsumed);
        index += charsConsumed > 0 ? charsConsumed : 1;
        return status == System.Buffers.OperationStatus.Done ? rune : Rune.ReplacementChar;
    }

    private static Rune decodeRuneAt(ReadOnlySpan<char> span, int index)
    {
        var status = Rune.DecodeFromUtf16(span[index..], out var rune, out _);
        return status == System.Buffers.OperationStatus.Done ? rune : Rune.ReplacementChar;
    }
}

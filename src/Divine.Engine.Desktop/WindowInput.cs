using Divine.Engine.Input;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Common.Input;
using OpenTK.Windowing.Desktop;

namespace Divine.Engine.Desktop;

/// <summary>Translates callbacks on the window thread into update-scoped input.</summary>
internal sealed class WindowInput
{
    private readonly MogaWhite _theme = new();
    private readonly NativeWindow _window;

    public InputState State { get; } = new();
    public bool Captured => _window.CursorState == CursorState.Grabbed;

    public WindowInput(NativeWindow window)
    {
        _window = window;
        State.SetFocus(window.IsFocused);
        State.Move(new(window.MousePosition.X, window.MousePosition.Y));
        window.KeyDown += e =>
        {
            if (!e.IsRepeat)
                State.SetKey((Key)e.Key, true);
        };
        window.KeyUp += e => State.SetKey((Key)e.Key, false);
        window.MouseDown += e => State.SetButton((MouseButton)e.Button, true);
        window.MouseUp += e => State.SetButton((MouseButton)e.Button, false);
        window.MouseMove += e => State.Move(new(e.Position.X, e.Position.Y));
        window.MouseWheel += e => State.Scroll(new(e.Offset.X, e.Offset.Y));
        window.FocusedChanged += e =>
        {
            State.SetFocus(e.IsFocused);
            if (!e.IsFocused)
                SetCapture(false);
        };
    }

    public void SetCapture(bool capture)
    {
        capture &= State.IsFocused;
        if (Captured == capture)
            return;

        _window.CursorState = capture ? CursorState.Grabbed : CursorState.Normal;
        State.ResetMotion();
    }

    public void ApplyCursor(WindowCursor shape)
    {
        if (Captured)
            return;

        var cursor = _theme.GetFrame(shape);
        if (!ReferenceEquals(_window.Cursor, cursor))
            _window.Cursor = cursor;
    }

    public void Release()
    {
        SetCapture(false);
        _window.Cursor = MouseCursor.Default;
        State.SetFocus(false);
    }
}

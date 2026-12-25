using System.Numerics;

namespace Divine.Engine.Input;

/// <summary>Current state plus transitions observed during the latest event pump.</summary>
public sealed class ButtonState<T> where T : struct, Enum
{
    private readonly HashSet<T> _down = [];
    private readonly HashSet<T> _pressed = [];
    private readonly HashSet<T> _released = [];

    internal ButtonState() { }

    public bool IsDown(T button) => _down.Contains(button);
    public bool WasPressed(T button) => _pressed.Contains(button);
    public bool WasReleased(T button) => _released.Contains(button);

    internal void Set(T button, bool down)
    {
        if (down)
        {
            if (_down.Add(button))
                _pressed.Add(button);
        }
        else if (_down.Remove(button))
        {
            _released.Add(button);
        }
    }

    internal void BeginUpdate()
    {
        _pressed.Clear();
        _released.Clear();
    }

    internal void LoseFocus()
    {
        _pressed.Clear();
        _released.UnionWith(_down);
        _down.Clear();
    }
}

/// <summary>Live input for one window. Read on the application thread during InputUpdated.</summary>
public sealed class InputState
{
    private bool _hasPosition;

    internal InputState() { }

    public ButtonState<Key> Keyboard { get; } = new();
    public ButtonState<MouseButton> Mouse { get; } = new();
    public bool IsFocused { get; private set; }
    public Vector2 MousePosition { get; private set; }
    public Vector2 MouseDelta { get; private set; }
    public Vector2 ScrollDelta { get; private set; }

    internal void BeginUpdate()
    {
        Keyboard.BeginUpdate();
        Mouse.BeginUpdate();
        MouseDelta = ScrollDelta = Vector2.Zero;
    }

    internal void SetFocus(bool focused)
    {
        if (IsFocused == focused)
            return;

        IsFocused = focused;
        ResetMotion();
        if (!focused)
        {
            Keyboard.LoseFocus();
            Mouse.LoseFocus();
            ScrollDelta = Vector2.Zero;
        }
    }

    internal void SetKey(Key key, bool down)
    {
        if (IsFocused && key != Key.Unknown)
            Keyboard.Set(key, down);
    }

    internal void SetButton(MouseButton button, bool down)
    {
        if (IsFocused)
            Mouse.Set(button, down);
    }

    internal void ResetMotion()
    {
        _hasPosition = false;
        MouseDelta = Vector2.Zero;
    }

    internal void Move(Vector2 position)
    {
        if (!IsFocused)
            return;

        if (_hasPosition)
            MouseDelta += position - MousePosition;
        MousePosition = position;
        _hasPosition = true;
    }

    internal void Scroll(Vector2 offset)
    {
        if (IsFocused)
            ScrollDelta += offset;
    }
}

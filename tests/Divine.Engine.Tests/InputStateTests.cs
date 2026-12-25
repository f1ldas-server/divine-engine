using System.Numerics;
using Divine.Engine.Input;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class InputStateTests
{
    private static InputState Focused()
    {
        var input = new InputState();
        input.SetFocus(true);
        return input;
    }

    [TestMethod]
    public void KeyRepeatDoesNotCreateAnotherPress()
    {
        var input = Focused();
        input.SetKey(Key.W, true);
        Assert.IsTrue(input.Keyboard.WasPressed(Key.W));

        input.BeginUpdate();
        input.SetKey(Key.W, true);
        Assert.IsTrue(input.Keyboard.IsDown(Key.W));
        Assert.IsFalse(input.Keyboard.WasPressed(Key.W));

        input.SetKey(Key.W, false);
        Assert.IsTrue(input.Keyboard.WasReleased(Key.W));
        Assert.IsFalse(input.Keyboard.IsDown(Key.W));
        input.BeginUpdate();
        input.SetKey(Key.W, false);
        Assert.IsFalse(input.Keyboard.WasReleased(Key.W));
    }

    [TestMethod]
    public void QuickTapsKeepBothEdgesUntilTheNextUpdate()
    {
        var input = Focused();
        input.SetKey(Key.Space, true);
        input.SetButton(MouseButton.Right, true);
        input.SetButton(MouseButton.Left, true);
        input.SetKey(Key.Space, false);
        input.SetButton(MouseButton.Left, false);

        Assert.IsTrue(input.Keyboard.WasPressed(Key.Space));
        Assert.IsTrue(input.Keyboard.WasReleased(Key.Space));
        Assert.IsTrue(input.Mouse.WasPressed(MouseButton.Left));
        Assert.IsTrue(input.Mouse.WasReleased(MouseButton.Left));
        Assert.IsFalse(input.Mouse.IsDown(MouseButton.Left));

        input.BeginUpdate();
        Assert.IsFalse(input.Mouse.WasPressed(MouseButton.Left));
        Assert.IsFalse(input.Mouse.WasReleased(MouseButton.Left));
        Assert.IsTrue(input.Mouse.IsDown(MouseButton.Right));
    }

    [TestMethod]
    public void MovementAndScrollAccumulateThenReset()
    {
        var input = Focused();
        input.Move(new(30, 25));
        Assert.AreEqual(Vector2.Zero, input.MouseDelta);
        input.Move(new(38, 21));
        input.Move(new(34, 20));
        input.Scroll(new(1, 0.25f));
        input.Scroll(new(-2, 0.5f));
        Assert.AreEqual(new Vector2(4, -5), input.MouseDelta);
        Assert.AreEqual(new Vector2(-1, 0.75f), input.ScrollDelta);

        input.BeginUpdate();
        Assert.AreEqual(Vector2.Zero, input.MouseDelta);
        Assert.AreEqual(Vector2.Zero, input.ScrollDelta);
        Assert.AreEqual(new Vector2(34, 20), input.MousePosition);
    }

    [TestMethod]
    public void FocusLossReleasesHeldInputsAndIgnoresBackgroundEvents()
    {
        var input = Focused();
        input.SetKey(Key.A, true);
        input.SetButton(MouseButton.Button8, true);
        input.Move(new(5, 6));
        input.Scroll(Vector2.One);
        input.SetFocus(false);
        input.SetKey(Key.B, true);
        input.SetButton(MouseButton.Left, true);
        input.Scroll(Vector2.One);

        Assert.IsFalse(input.Keyboard.IsDown(Key.A));
        Assert.IsTrue(input.Keyboard.WasReleased(Key.A));
        Assert.IsFalse(input.Keyboard.WasPressed(Key.A));
        Assert.IsFalse(input.Mouse.IsDown(MouseButton.Button8));
        Assert.IsTrue(input.Mouse.WasReleased(MouseButton.Button8));
        Assert.IsFalse(input.Keyboard.IsDown(Key.B));
        Assert.IsFalse(input.Mouse.IsDown(MouseButton.Left));
        Assert.AreEqual(Vector2.Zero, input.ScrollDelta);

        input.BeginUpdate();
        input.SetFocus(true);
        input.Move(new(900, 600));
        Assert.AreEqual(Vector2.Zero, input.MouseDelta);
        Assert.IsFalse(input.Keyboard.WasReleased(Key.A));
    }

    [TestMethod]
    public void ResettingCaptureDiscardsWarpMotion()
    {
        var input = Focused();
        input.Move(Vector2.One);
        input.Move(new(3, 5));
        input.ResetMotion();
        input.Move(new(640, 360));
        Assert.AreEqual(Vector2.Zero, input.MouseDelta);
        input.Move(new(642, 357));
        Assert.AreEqual(new Vector2(2, -3), input.MouseDelta);
    }
}

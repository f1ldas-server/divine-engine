using System.Diagnostics;
using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Input;
using Divine.Engine.Physics;

internal sealed class PhysicsDemo(WindowApplication window) : IDisposable
{
    private readonly Stopwatch _clock = new();
    private PhysicsWorld? _world;
    private PhysicsView? _view;
    private TimeSpan _pending;
    private bool _paused;
    private float _yaw = 0.18f;
    private PhysicsDebugLayer _layers = PhysicsDebugLayer.All;

    public void ResetClock()
    {
        _pending = TimeSpan.Zero;
        _clock.Reset();
    }

    private void ResetScene()
    {
        _world?.Dispose();
        _world = new PhysicsWorld(TimeSpan.FromMilliseconds(10)) { Gravity = -9.81f * Vector3.UnitY };
        _world.CreateKinematicBody(new Vector3(0, -0.2f, 0), new BoxShape(15, 0.4f, 5));

        // A double pendulum with a fixed suspension point.
        var pivot = _world.CreateKinematicBody(new Vector3(-4.3f, 6, 0), new BoxShape(1.3f, 0.3f, 1));
        var first = _world.CreateDynamicBody(2, new SphereShape(0.58f), new Vector3(-5.9f, 4.8f, 0));
        var second = _world.CreateDynamicBody(1, new SphereShape(0.76f), new Vector3(-7.1f, 3.2f, 0));
        _world.CreateDistanceConstraint(pivot, first, 2);
        _world.CreateDistanceConstraint(first, second, 2);

        var block = new BoxShape(1.35f, 1, 1.35f);
        for (int row = 0; row < 4; row++)
            _world.CreateDynamicBody(1, block, new Vector3(0.45f, 0.5f + row * 1.55f, -0.3f));

        _world.CreateKinematicBody(new Vector3(4.5f, 0.45f, -0.45f), new BoxShape(4.5f, 0.9f, 2.8f));
        _world.CreateDynamicBody(1, new CylinderShape(0.7f, 2), new Vector3(3.5f, 3.4f, -0.45f));
        _world.CreateDynamicBody(1, new CapsuleShape(0.62f, 1.9f), new Vector3(5.5f, 5, -0.45f));
        _world.CreateDynamicBody(1, new SphereShape(0.63f), new Vector3(2.2f, 2.4f, 1.75f));
        ResetClock();
    }

    public void Update(InputState input)
    {
        if (_world is null || input.Keyboard.WasPressed(Key.R))
            ResetScene();

        var world = _world!;
        var elapsed = _clock.Elapsed;
        _clock.Restart();
        var keys = input.Keyboard;
        if (!input.IsFocused)
        {
            ResetClock();
            return;
        }
        if (keys.WasPressed(Key.V)) _layers ^= PhysicsDebugLayer.Velocity;
        if (keys.WasPressed(Key.J)) _layers ^= PhysicsDebugLayer.Constraint;
        if (keys.WasPressed(Key.C)) _layers ^= PhysicsDebugLayer.Contact;
        if (keys.WasPressed(Key.Left)) _yaw -= MathF.PI / 12;
        if (keys.WasPressed(Key.Right)) _yaw += MathF.PI / 12;
        if (keys.WasPressed(Key.Space))
        {
            _paused = !_paused;
            ResetClock();
        }
        if (keys.WasPressed(Key.N))
        {
            _paused = true;
            ResetClock();
            world.Step();
        }
        if (_paused || !_clock.IsRunning)
            return;

        // Limit catch-up after a stall. Rendering and camera controls never step the simulation.
        _pending += TimeSpan.FromTicks(Math.Min(elapsed.Ticks, TimeSpan.FromMilliseconds(100).Ticks));
        while (_pending >= world.StepDuration)
        {
            world.Step();
            _pending -= world.StepDuration;
        }
    }

    public void Draw(int width, int height)
    {
        _view ??= new PhysicsView(window);
        _view.Draw(_world!, _layers, _paused, _yaw, width, height);
    }

    public void Shutdown() => _view?.Dispose();
    public void Dispose() => _world?.Dispose();
}

using System.Diagnostics;
using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Input;
using Divine.Engine.Physics;

internal sealed class WaterDemo(WindowApplication window, bool local) : IDisposable
{
    internal static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(5);
    private readonly SphereDemo _planet = new(window);
    private readonly Stopwatch _clock = new();
    private readonly SplashView _view = new(window);
    private SampleCanvas? _canvas;
    private TimeSpan _pending;
    private bool _paused, _particles;
    private bool _local = local;
    private int _level = 2;
    private long _ticks;
    private Splash? _splash;

    public void ResetClock()
    {
        _pending = TimeSpan.Zero;
        _clock.Reset();
    }

    internal void Step()
    {
        if (_local)
            (_splash ??= new Splash()).Step();
        _ticks++;
    }

    internal void Drop() => (_splash ??= new Splash()).Drop();

    public void Update(InputState input)
    {
        var elapsed = _clock.Elapsed;
        _clock.Restart();
        if (!input.IsFocused)
        {
            ResetClock();
            return;
        }

        var keys = input.Keyboard;
        if (keys.WasPressed(Key.L))
        {
            _local = !_local;
            ResetClock();
        }
        if (keys.WasPressed(Key.R))
        {
            _splash?.Dispose();
            _splash = null;
            _particles = false;
            _level = 2;
            _ticks = 0;
            ResetClock();
        }
        if (_local)
        {
            _view.Update(input);
            if (keys.WasPressed(Key.P)) _particles = !_particles;
            if (keys.WasPressed(Key.Space)) Drop();
        }
        else
        {
            _planet.Update(input);
            if (keys.WasPressed(Key.Up)) _level = Math.Min(15, _level + 1);
            if (keys.WasPressed(Key.Down)) _level = Math.Max(-15, _level - 1);
        }

        if (keys.WasPressed(Key.Enter))
        {
            _paused = !_paused;
            ResetClock();
        }
        if (keys.WasPressed(Key.N))
        {
            _paused = true;
            ResetClock();
            Step();
        }
        if (_paused || !_clock.IsRunning)
            return;

        _pending += TimeSpan.FromTicks(Math.Min(elapsed.Ticks, 10 * Interval.Ticks));
        while (_pending >= Interval)
        {
            Step();
            _pending -= Interval;
        }
    }

    public void Draw(int width, int height)
    {
        float seconds = (float)(_ticks * Interval.TotalSeconds);
        _canvas ??= new SampleCanvas(window);
        const int mint = 0x53E6CC, white = 0xEBF4FF, muted = 0xA6BBD2, gold = 0xFFB756;
        if (_local)
        {
            _splash ??= new Splash();
            _view.Draw(width, height, seconds, _splash, _particles);
            _canvas.Text(66, 22, _particles ? "PARTICLE VIEW" : "LOCAL SPLASH", white, 3);
            _canvas.Text(355, 25, $"{_splash.Fluid.Positions.Length} PBF PARTICLES", mint);
            _canvas.Text(630, 25, _splash.Released ? "IN MOTION" : "READY", gold);
            _canvas.Text(40, 683, "L PLANET", mint);
            _canvas.Text(196, 683, "SPACE DROP", gold);
            _canvas.Text(375, 683, "P PARTICLES", _particles ? mint : white);
        }
        else
        {
            _planet.DrawScene(width, height, 100 + _level * 0.25f, seconds);
            _canvas.Text(66, 22, "PLANET OCEAN", white, 3);
            _canvas.Text(355, 25, $"SEA LEVEL {_level}", mint);
            _canvas.Text(630, 25, "T SUN", gold);
            _canvas.Text(40, 683, "L SPLASH", mint);
            _canvas.Text(196, 683, "UP DOWN SEA", white);
            _canvas.Text(375, 683, "H HORIZON", white);
        }
        _canvas.Stroke(new(40, 32), new(48, 32), mint, 22);
        _canvas.Text(850, 25, "DRAG ORBIT", muted);
        _canvas.Text(1020, 25, "WHEEL ZOOM", muted);
        _canvas.Text(564, 683, _paused ? "ENTER PLAY" : "ENTER PAUSE", _paused ? gold : white);
        _canvas.Text(750, 683, "N STEP", muted);
        _canvas.Text(900, 683, "R RESET", muted);
        _canvas.Text(1080, 683, "F8 EXIT", muted);
        _canvas.Flush(width, height);
    }

    public void Dispose()
    {
        _splash?.Dispose();
        _view.Dispose();
        _planet.Dispose();
        _canvas?.Dispose();
    }
}

internal sealed class Splash : IDisposable
{
    private static readonly Vector3 Start = new(0, 2, 0);
    private readonly PhysicsWorld _world = new(WaterDemo.Interval) { Gravity = -9.81f * Vector3.UnitY };
    public PositionBasedFluid Fluid { get; } = new(14, 5, 14, 0.22f, WaterDemo.Interval, refinementBudget: 48);
    public FluidSpray Spray { get; }
    public RippleField Ripples { get; } = new();
    public RigidBody Ball { get; }
    public bool Released { get; private set; }

    public Splash()
    {
        _world.CreateKinematicBody(new Vector3(0, Fluid.Min.Y - 0.2f, 0), new BoxShape(5, 0.4f, 5));
        Ball = _world.CreateDynamicBody(320, new SphereShape(0.65f), Start);
        Spray = new FluidSpray(Fluid, 384);
    }

    public void Drop()
    {
        Ball.Position = Start;
        Ball.LinearVelocity = default;
        Ball.AngularVelocity = default;
        Released = true;
    }

    public void Step()
    {
        if (Released)
            _world.Step();
        Fluid.Step(Released ? Ball : null);
        Spray.Step();
        Ripples.Step(Fluid);
    }

    public void Dispose() => _world.Dispose();
}

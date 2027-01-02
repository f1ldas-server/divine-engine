using System.Diagnostics;
using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Input;
using Divine.Engine.Rendering;

internal sealed class FlightDemo : IDisposable
{
    private const float SeaRadius = 100.5f, HomeYaw = 0.23f, HomePitch = 0.63f, Bearing = -0.94f;
    private const double Duration = 12;
    private readonly WindowApplication _window;
    private readonly SphereDemo _planet;
    private readonly PlanetApproach _path;
    private readonly Stopwatch _clock = new();
    private SampleCanvas? _canvas;
    private double _progress, _seconds;
    private double? _wheelTarget;
    private int _direction = 1;
    private bool _moving = true;
    private Quaternion _route = Quaternion.Identity;
    private float _look, _elevation;

    public FlightDemo(WindowApplication window)
    {
        _window = window;
        _planet = new SphereDemo(window);
        _path = new PlanetApproach(_planet.Terrain, 366, 0.64f, SeaRadius + OceanShader.MaxDisplacement);
    }

    public void ResetClock() => _clock.Reset();

    private void Reset()
    {
        _progress = _seconds = 0;
        _wheelTarget = null;
        _moving = false;
        _direction = 1;
        _route = Quaternion.Identity;
        _look = _elevation = 0;
        _planet.ResetSun();
    }

    public void Update(InputState input)
    {
        double elapsed = Math.Min(_clock.Elapsed.TotalSeconds, 0.1);
        _clock.Restart();
        if (!input.IsFocused)
        {
            ResetClock();
            return;
        }

        var keys = input.Keyboard;
        if (keys.WasPressed(Key.R))
        {
            Reset();
            return;
        }
        if (keys.WasPressed(Key.T)) _planet.CycleSun();
        if (keys.WasPressed(Key.Space))
        {
            _moving = !_moving;
            _wheelTarget = null;
        }
        if (keys.WasPressed(Key.V))
        {
            if (_progress is > 0 and < 1)
                _direction = -_direction;
            _moving = true;
            _wheelTarget = null;
        }

        int manual = (keys.IsDown(Key.W) ? 1 : 0) - (keys.IsDown(Key.S) ? 1 : 0);
        if (manual != 0)
        {
            _moving = false;
            _direction = manual;
            _wheelTarget = null;
        }
        else if (input.ScrollDelta.Y != 0)
        {
            _moving = false;
            _direction = Math.Sign(input.ScrollDelta.Y);
            _wheelTarget = Math.Clamp((_wheelTarget ?? _progress) + 0.04 * input.ScrollDelta.Y, 0, 1);
        }

        var move = new Vector2((keys.IsDown(Key.Right) ? 1 : 0) - (keys.IsDown(Key.Left) ? 1 : 0),
            (keys.IsDown(Key.Up) ? 1 : 0) - (keys.IsDown(Key.Down) ? 1 : 0));
        if (move != Vector2.Zero)
        {
            var pose = View();
            float speed = Math.Min(45, 2.5f + 0.4f * pose.Clearance);
            Steer(pose, Vector2.Normalize(move) * (speed * (float)elapsed / _path.Terrain.Radius));
        }
        if (input.Mouse.IsDown(MouseButton.Left))
        {
            // Rotate the destination in orbit and the local view close to the ground.
            float blend = LookBlend;
            var delta = input.MouseDelta * 0.004f;
            Steer(View(), new Vector2(-delta.X, delta.Y) * (1 - blend));
            _look += delta.X * blend;
            if (blend == 1) _look = MathF.IEEERemainder(_look, MathF.Tau);
            _elevation = Math.Clamp(_elevation - delta.Y * blend, -1.25f, 1.25f);
        }
        Advance(elapsed, manual);
    }

    internal void Advance(double elapsed, int manual = 0)
    {
        _seconds += elapsed;
        if (_wheelTarget is double target)
        {
            _progress += (target - _progress) * (1 - Math.Exp(-12 * elapsed));
            if (Math.Abs(target - _progress) < 0.0001)
            {
                _progress = target;
                _wheelTarget = null;
            }
        }
        else if (_moving || manual != 0)
        {
            double speed = manual == 0 ? 1 / Duration : 0.24;
            _progress = Math.Clamp(_progress + _direction * elapsed * speed, 0, 1);
        }

        if ((_progress == 1 && _direction == 1) || (_progress == 0 && _direction == -1))
        {
            _direction = -_direction;
            _moving = false;
        }
    }

    private float LookBlend => Math.Clamp(((float)_progress - 0.24f) / 0.42f, 0, 1);

    // Transport the entire route so reversing after a course change remains continuous.
    private void Steer(PlanetView view, Vector2 angles)
    {
        float angle = angles.Length();
        if (angle == 0) return;
        var radial = Vector3.Normalize(view.Position);
        var right = Vector3.Cross(view.Forward, view.Up);
        var axis = Vector3.Cross(radial, right) * angles.X - right * angles.Y;
        var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), angle);
        _route = Quaternion.Normalize(turn * _route);
    }

    private PlanetView View()
    {
        var east = new Vector3(MathF.Cos(HomeYaw), 0, -MathF.Sin(HomeYaw));
        var end = new Vector3(MathF.Cos(HomePitch) * MathF.Sin(HomeYaw), MathF.Sin(HomePitch),
            MathF.Cos(HomePitch) * MathF.Cos(HomeYaw));
        var north = Vector3.Cross(end, east);
        var heading = MathF.Cos(Bearing) * north + MathF.Sin(Bearing) * east;
        var view = _path.Sample((float)_progress, Vector3.Transform(end, _route), Vector3.Transform(heading, _route));
        float blend = LookBlend;
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.Normalize(view.Position), -_look * blend);
        var pitch = Quaternion.CreateFromAxisAngle(Vector3.Normalize(Vector3.Cross(view.Forward, view.Up)),
            _elevation * blend);
        var rotation = yaw * pitch;
        return view with
        {
            Forward = Vector3.Transform(view.Forward, rotation),
            Up = Vector3.Transform(view.Up, rotation)
        };
    }

    public void Draw(int width, int height)
    {
        var view = View();
        _planet.DrawScene(width, height, SeaRadius, (float)_seconds, view);
        _canvas ??= new SampleCanvas(_window);
        const int cyan = 0x68D5FF, white = 0xEBF4FF, muted = 0xA6BBD2, gold = 0xFFB756;
        string region = view.Clearance < 2 ? "SURFACE" :
            view.Position.Length() < _path.Terrain.Radius + 14 ? "ATMOSPHERE" : "SPACE";
        string altitude = view.Clearance >= 10 ? $"{view.Clearance:F0} M" : $"{view.Clearance * 100:F0} CM";
        float cursor = 715 + 280 * (float)_progress;
        _canvas.Stroke(new(40, 32), new(48, 32), cyan, 22);
        _canvas.Text(66, 22, "PLANET FLIGHT", white, 3);
        _canvas.Text(350, 25, region, cyan);
        _canvas.Text(540, 25, $"ALT {altitude}", white);
        _canvas.Stroke(new(715, 32), new(995, 32), 0x294058, 4);
        if (cursor > 715)
            _canvas.Stroke(new(715, 32), new(cursor, 32), cyan, 4);
        _canvas.Stroke(new(cursor, 24), new(cursor, 40), white, 5);
        _canvas.Text(1080, 25, $"T {_planet.SunName}", gold);
        string action = _moving ? "PAUSE" : _direction == 1 ? "DESCEND" : "ASCEND";
        _canvas.Text(40, 683, $"SPACE {action}", gold);
        _canvas.Text(234, 683, "V REVERSE", white);
        _canvas.Text(380, 683, "W S OR WHEEL", white);
        _canvas.Text(565, 683, _progress < 0.45 ? "DRAG ORBIT" : "DRAG LOOK", cyan);
        _canvas.Text(735, 683, "ARROWS MOVE", white);
        _canvas.Text(930, 683, "R RESET", muted);
        _canvas.Text(1100, 683, "F9 EXIT", muted);
        _canvas.Flush(width, height);
    }

    public void Dispose()
    {
        _canvas?.Dispose();
        _planet.Dispose();
    }
}

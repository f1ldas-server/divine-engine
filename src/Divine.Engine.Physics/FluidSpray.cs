using System.Numerics;

namespace Divine.Engine.Physics;

/// <summary>A visual water droplet. These tracers carry no solver mass.</summary>
public readonly record struct SprayDrop(Vector3 Position, Vector3 Velocity, float Radius);

/// <summary>Fixed-step spray and foam driven by the near-surface flow of a position-based fluid.</summary>
public sealed class FluidSpray
{
    private readonly PositionBasedFluid _fluid;
    private readonly SprayDrop[] _drops;
    private readonly float[] _foam;
    private int _count;
    private long _lastStep;
    private uint _state = 57;

    public ReadOnlySpan<SprayDrop> Drops => _drops.AsSpan(0, _count);
    public ReadOnlySpan<float> Foam => _foam.AsSpan(0, _fluid.Positions.Length);

    public FluidSpray(PositionBasedFluid fluid, int capacity)
    {
        ArgumentNullException.ThrowIfNull(fluid);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _fluid = fluid;
        _drops = new SprayDrop[capacity];
        _foam = new float[fluid.Capacity];
        _lastStep = fluid.StepCount;
    }

    private float RandomUnit()
    {
        _state = unchecked(1664525 * _state + 1013904223);
        return (_state >> 8) * (1f / 16777216);
    }

    /// <summary>Call once just after each fluid step. No rendering calls are required.</summary>
    public void Step()
    {
        if (_lastStep + 1 != _fluid.StepCount)
            throw new InvalidOperationException("Advance spray exactly once per fluid step.");
        _lastStep++;
        float dt = (float)_fluid.StepDuration.TotalSeconds;
        float spacing = _fluid.Spacing;
        for (int i = _count - 1; i >= 0; i--)
        {
            var drop = _drops[i];
            var v = drop.Velocity - dt * (9.81f * Vector3.UnitY + 0.35f * drop.Velocity);
            var p = drop.Position + dt * v;
            if (p.Y <= 0 && v.Y < 0)
                _drops[i] = _drops[--_count];
            else
                _drops[i] = drop with { Position = p, Velocity = v };
        }

        float decay = MathF.Exp(-dt * 2.4f);
        for (int i = 0; i < _fluid.Positions.Length; i++)
        {
            var p = _fluid.Positions[i];
            var v = _fluid.Velocities[i];
            _foam[i] *= decay;
            if (p.Y < -0.5f * spacing || v.Y <= 0.45f) continue;
            float crest = Math.Min(1, (v.Y - 0.45f) * 0.85f);
            _foam[i] = Math.Max(_foam[i], crest);
            if (_count == _drops.Length || p.Y < -0.1f * spacing || RandomUnit() > crest * dt * 13)
                continue;
            float size = spacing * (0.025f + RandomUnit() * 0.065f);
            var spread = new Vector3(RandomUnit() - 0.5f, 0.25f + RandomUnit(), RandomUnit() - 0.5f);
            var launch = v + spread * (2.1f * crest);
            _drops[_count++] = new SprayDrop(p + spread * (0.4f * spacing), launch, size);
        }
    }
}

using System.Numerics;

namespace Divine.Engine.Physics;

/// <summary>A bounded, fixed-step weakly compressible SPH water volume in local meters. Y is up.</summary>
public sealed class SphFluid
{
    private readonly Vector3[] _positions, _velocities, _accelerations;
    private readonly float[] _density;
    private readonly int[] _heads, _next;
    private readonly int _columns, _rows;
    private readonly float _h, _dt;
    private const float SoundSpeed = 11, Viscosity = 0.10f;
    private const float KernelRadius = 2;
    private const float Poly6 = 315 / (64 * MathF.PI * KernelRadius * KernelRadius * KernelRadius);
    private const float Spiky = 45 / (MathF.PI * KernelRadius * KernelRadius * KernelRadius);

    public float Spacing { get; }
    public float ParticleMass { get; }
    public TimeSpan StepDuration { get; }
    public Vector3 Min { get; }
    public Vector3 Max { get; }
    public long StepCount { get; private set; }
    public ReadOnlySpan<Vector3> Positions => _positions;
    public ReadOnlySpan<Vector3> Velocities => _velocities;

    /// <summary>Fill a box centered on X/Z up to Y = 0. Leave headroom for splashes.</summary>
    public SphFluid(int width, int layers, int depth, float spacing, TimeSpan stepDuration)
    {
        if (width is < 2 or > 128) throw new ArgumentOutOfRangeException(nameof(width));
        if (layers is < 1 or > 32) throw new ArgumentOutOfRangeException(nameof(layers));
        if (depth is < 2 or > 128) throw new ArgumentOutOfRangeException(nameof(depth));
        if (!(spacing >= 0.01f && spacing <= 1)) throw new ArgumentOutOfRangeException(nameof(spacing));
        Spacing = spacing;
        ParticleMass = 1000 * spacing * spacing * spacing;
        _h = KernelRadius * spacing;
        _dt = (float)stepDuration.TotalSeconds;
        if (!(_dt > 0 && _dt * SoundSpeed <= 0.25f * _h))
            throw new ArgumentOutOfRangeException(nameof(stepDuration), "Use a shorter fluid step for this spacing.");
        StepDuration = stepDuration;
        Min = new Vector3(-width * 0.5f, -layers, -depth * 0.5f) * spacing;
        Max = new Vector3(width * 0.5f, 20, depth * 0.5f) * spacing;
        int count = width * depth * layers;
        _positions = new Vector3[count];
        _velocities = new Vector3[count];
        _accelerations = new Vector3[count];
        _density = new float[count];
        _next = new int[count];
        // A one-cell border lets all 27 neighbor lookups use the same offsets.
        _columns = width / 2 + 3;
        _rows = (layers + 20) / 2 + 3;
        _heads = new int[_columns * _rows * (depth / 2 + 3)];
        int i = 0;
        for (int y = 0; y < layers; y++)
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
            _positions[i++] = Min + (new Vector3(x, y, z) + new Vector3(0.5f)) * spacing;
    }

    private int Cell(Vector3 position)
    {
        var c = (position - Min) / _h;
        return (int)c.X + 1 + _columns * ((int)c.Y + 1 + _rows * ((int)c.Z + 1));
    }

    /// <summary>
    /// Advance the fluid once, optionally exchanging normal impulses with a spherical body.
    /// The caller advances the body's world separately with the same step duration.
    /// </summary>
    public void Step(RigidBody? sphere = null)
    {
        if (sphere != null && sphere.Shape is not SphereShape)
            throw new ArgumentException("Expected a sphere collider.", nameof(sphere));
        var center = sphere?.Position ?? default;
        var bodyVelocity = sphere?.LinearVelocity ?? default;
        float contact = sphere?.Shape is SphereShape shape ? shape.Radius + Spacing * 0.45f : 0;
        float inverseMass = sphere?.Mass is float mass ? 1 / mass : 0;

        Array.Fill(_density, Poly6);
        Array.Fill(_accelerations, new Vector3(0, -9.81f, 0));
        // Density is stored relative to 1000 kg/m³. Both passes visit each unordered pair once.
        VisitPairs(false);
        // Approximate missing kernel support behind the walls and floor.
        for (int i = 0; i < _positions.Length; i++)
        {
            var d = Vector3.Min(_positions[i] - Min, Max - _positions[i]) / _h;
            _density[i] /= Support(d.X) * Support(d.Y) * Support(d.Z);
        }
        VisitPairs(true);

        Vector3 padding = new(0.45f * Spacing);
        Vector3 impulse = default;
        for (int i = 0; i < _positions.Length; i++)
        {
            var velocity = Limit(_velocities[i] + _dt * _accelerations[i]);
            var p = _positions[i] + _dt * velocity;
            var delta = p - center;
            if (contact > 0 && delta.LengthSquared() < contact * contact)
            {
                var normal = delta.LengthSquared() > 1e-12f ? Vector3.Normalize(delta) : Vector3.UnitY;
                p = center + normal * contact;
                float inward = Vector3.Dot(bodyVelocity - velocity, normal);
                if (inward > 0)
                {
                    var kick = normal * (inward / (1 / ParticleMass + inverseMass));
                    velocity += kick / ParticleMass;
                    bodyVelocity -= kick * inverseMass;
                    impulse -= kick;
                }
            }

            var bounded = Vector3.Clamp(p, Min + padding, Max - padding);
            if (bounded.X != p.X) velocity.X *= -0.18f;
            if (bounded.Y != p.Y) velocity.Y *= -0.08f;
            if (bounded.Z != p.Z) velocity.Z *= -0.18f;
            _positions[i] = bounded;
            _velocities[i] = Limit(velocity);
        }
        if (inverseMass > 0 && impulse != Vector3.Zero)
            sphere!.ApplyLinearImpulse(impulse);
        StepCount++;
    }

    private static float Support(float distance)
    {
        float w = Math.Max(0, 1 - distance);
        return 1 - 0.44f * w * w * w;
    }

    private static Vector3 Limit(Vector3 velocity) =>
        velocity.LengthSquared() > SoundSpeed * SoundSpeed ? Vector3.Normalize(velocity) * SoundSpeed : velocity;

    private void VisitPairs(bool forces)
    {
        Array.Fill(_heads, -1);
        float invH2 = 1 / (_h * _h);
        for (int i = 0; i < _positions.Length; i++)
        {
            int cell = Cell(_positions[i]);
            for (int z = -1; z <= 1; z++)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                int bin = cell + x + _columns * (y + _rows * z);
                for (int j = _heads[bin]; j >= 0; j = _next[j])
                {
                    var delta = _positions[i] - _positions[j];
                    float q2 = delta.LengthSquared() * invH2;
                    if (q2 >= 1)
                        continue;
                    if (!forces)
                    {
                        float w = 1 - q2;
                        float contribution = Poly6 * w * w * w;
                        _density[i] += contribution;
                        _density[j] += contribution;
                    }
                    else if (q2 > 1e-12f)
                    {
                        float q = MathF.Sqrt(q2);
                        float a = _density[i], b = _density[j];
                        float pressure = SoundSpeed * SoundSpeed * (Math.Max(0, a - 1) / (a * a) + Math.Max(0, b - 1) / (b * b));
                        var pair = delta * (pressure * (1 - q) / q) +
                            (_velocities[j] - _velocities[i]) * (2 * Viscosity / (a + b));
                        pair *= Spiky * (1 - q) * invH2;
                        _accelerations[i] += pair;
                        _accelerations[j] -= pair;
                    }
                }
            }
            _next[i] = _heads[cell];
            _heads[cell] = i;
        }
    }
}

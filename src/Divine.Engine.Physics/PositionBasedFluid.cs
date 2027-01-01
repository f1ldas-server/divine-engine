using System.Numerics;

namespace Divine.Engine.Physics;

/// <summary>A bounded position-based fluid with a free surface at Y = 0. Units are meters, kilograms and seconds.</summary>
public sealed class PositionBasedFluid
{
    private const float Gravity = 9.81f, Density = 1000;
    private const float Support = 1.6f;
    // Poly6 normalized on a cubic lattice at the initial particle spacing.
    private const float Axis = 1 - 1 / (Support * Support), Diagonal = 2 * Axis - 1;
    private const float Kernel = 1 / (1 + 6 * Axis * Axis * Axis + 12 * Diagonal * Diagonal * Diagonal);
    private readonly Vector3[] _positions, _velocities, _predicted, _gradient, _correction;
    private readonly float[] _volume, _density, _denominator, _lambda;
    private readonly int[] _heads, _next;
    private readonly int _columns, _rows;
    private readonly float _dt, _invH2;
    private int _count, _pairs;
    private Pair[] _neighbors;

    private struct Pair
    {
        public int A, B;
        public Vector3 Gradient;
        public float Weight;
    }

    public float Spacing { get; }
    public int Capacity => _positions.Length;
    public TimeSpan StepDuration { get; }
    public Vector3 Min { get; }
    public Vector3 Max { get; }
    public long StepCount { get; private set; }
    public ReadOnlySpan<Vector3> Positions => _positions.AsSpan(0, _count);
    public ReadOnlySpan<Vector3> Velocities => _velocities.AsSpan(0, _count);
    /// <summary>Volume as a fraction of a cell. Refined particles occupy one eighth of a cell.</summary>
    public ReadOnlySpan<float> VolumeFractions => _volume.AsSpan(0, _count);

    /// <summary>Reserve room for up to refinementBudget splits. Each split adds seven particles.</summary>
    public PositionBasedFluid(int width, int layers, int depth, float spacing, TimeSpan stepDuration,
        int refinementBudget = 0)
    {
        if (width is < 2 or > 64) throw new ArgumentOutOfRangeException(nameof(width));
        if (layers is < 1 or > 32) throw new ArgumentOutOfRangeException(nameof(layers));
        if (depth is < 2 or > 64) throw new ArgumentOutOfRangeException(nameof(depth));
        if (!(spacing >= 0.05f && spacing <= 1)) throw new ArgumentOutOfRangeException(nameof(spacing));
        if (refinementBudget is < 0 or > 4096) throw new ArgumentOutOfRangeException(nameof(refinementBudget));
        _dt = (float)stepDuration.TotalSeconds;
        if (_dt <= 0 || _dt > spacing / 16)
            throw new ArgumentOutOfRangeException(nameof(stepDuration));
        StepDuration = stepDuration;
        Spacing = spacing;
        _invH2 = 1 / (spacing * spacing * Support * Support);
        Min = new Vector3(-width * 0.5f, -layers, -depth * 0.5f) * spacing;
        Max = new Vector3(width * 0.5f, 20, depth * 0.5f) * spacing;
        int capacity = width * depth * layers + 7 * refinementBudget;
        _positions = new Vector3[capacity];
        _velocities = new Vector3[capacity];
        _predicted = new Vector3[capacity];
        _gradient = new Vector3[capacity];
        _correction = new Vector3[capacity];
        _volume = new float[capacity];
        _density = new float[capacity];
        _denominator = new float[capacity];
        _lambda = new float[capacity];
        _next = new int[capacity];
        _columns = width / 2 + 3;
        _rows = (layers + 20) / 2 + 3;
        _heads = new int[_columns * _rows * (depth / 2 + 3)];
        _neighbors = new Pair[capacity * 16];
        for (int y = 0; y < layers; y++)
        for (int z = 0; z < depth; z++)
        for (int x = 0; x < width; x++)
        {
            _positions[_count] = Min + (new Vector3(x, y, z) + new Vector3(0.5f)) * spacing;
            _volume[_count++] = 1;
        }
    }

    /// <summary>Advance after stepping the rigid world by the same duration. Supply one live sphere inside the tank.</summary>
    public void Step(RigidBody? sphere = null)
    {
        if (sphere != null && sphere.Shape is not SphereShape)
            throw new ArgumentException("Expected a sphere collider.", nameof(sphere));
        var center = sphere?.Position ?? default;
        float radius = sphere?.Shape is SphereShape shape ? shape.Radius : 0;
        if (sphere != null)
        {
            var velocity = sphere.LinearVelocity;
            if (!float.IsFinite(velocity.LengthSquared()) || !float.IsFinite(radius * radius))
                throw new ArgumentOutOfRangeException(nameof(sphere));
            if (!sphere.IsKinematic && Math.Abs(center.X) < Max.X && Math.Abs(center.Z) < Max.Z)
                ApplyWaterForces(sphere, center, radius, velocity);
            if (velocity.Y < -1 && center.Y < radius + Spacing && center.Y > 0)
                Refine(center, radius);
            if (velocity.Y < 0 && Math.Abs(center.Y) < radius)
                DisplaceSurface(center, radius, -velocity.Y);
        }

        for (int i = 0; i < _count; i++)
            _predicted[i] = _positions[i] + _dt * (_velocities[i] - Vector3.UnitY * (Gravity * _dt));
        ProjectBoundaries(center, radius);
        FindNeighbors();
        for (int iteration = 0; iteration < 3; iteration++)
        {
            ProjectDensity();
            ProjectBoundaries(center, radius);
        }
        for (int i = 0; i < _count; i++)
        {
            _velocities[i] = (_predicted[i] - _positions[i]) / _dt;
            _positions[i] = _predicted[i];
        }
        SmoothVelocities();
        StepCount++;
    }

    private void ApplyWaterForces(RigidBody sphere, Vector3 center, float radius, Vector3 velocity)
    {
        // A spherical cap gives displaced volume. Wet area scales drag and entry resistance.
        float h = Math.Clamp(radius - center.Y, 0, 2 * radius);
        if (h == 0 || center.Y + radius <= Min.Y)
            return;
        float Cap(float depth) => MathF.PI * depth * depth * (radius - depth / 3);
        float volume = Cap(h) - Cap(Math.Max(0, radius + Min.Y - center.Y));
        float section = MathF.PI * h * (2 * radius - h);
        float area = h < radius ? section : MathF.PI * radius * radius;
        // Measure the local current before displacing this step's water.
        float range = radius + 2 * Spacing;
        Vector3 flow = default;
        float total = 0;
        for (int i = 0; i < _count; i++)
        {
            if (Vector3.DistanceSquared(center, _positions[i]) > range * range) continue;
            flow += _volume[i] * _velocities[i];
            total += _volume[i];
        }
        var relative = total > 0 ? velocity - flow / total : velocity;
        // Approximate energy radiated into unresolved waves at the waterline.
        // Quadratic drag alone vanishes too quickly at low bobbing speeds.
        float radiation = 0.18f * Density * section * MathF.Sqrt(Gravity * radius);
        float drag = 0.5f * 0.55f * Density * area * relative.Length() + radiation;
        float entry = 0.48f * Density * section * MathF.Max(0, -velocity.Y);
        float mass = sphere.Mass!.Value;
        var buoyancy = Vector3.UnitY * (Density * volume * Gravity);
        // Implicit damping avoids reversing a light body in a single large drag impulse.
        float resistance = drag + entry;
        var impulse = buoyancy * _dt - (drag * relative + entry * velocity) * (_dt / (1 + resistance * _dt / mass));
        sphere.ApplyLinearImpulse(impulse);
    }

    // Unresolved flow at the waterline. Route the volume swept per second through
    // an annulus around the sphere, entraining the top layer in an outward jet.
    private void DisplaceSurface(Vector3 center, float radius, float speed)
    {
        float waterline = MathF.Sqrt(radius * radius - center.Y * center.Y);
        float flux = MathF.PI * waterline * waterline * speed;
        float width = Spacing * 1.15f;
        float jet = Math.Min(speed, flux / (MathF.PI * width * (2 * waterline + width)));
        for (int i = 0; i < _count; i++)
        {
            var p = _positions[i];
            if (p.Y < -Spacing || p.Y > Spacing) continue;
            var radial = new Vector3(p.X - center.X, 0, p.Z - center.Z);
            float distance = radial.Length();
            float gap = distance - waterline;
            if (distance < 1e-5f || gap < 0 || gap >= width) continue;
            var direction = 0.6f * radial / distance + 0.8f * Vector3.UnitY;
            // Sub-cell turbulence breaks up the sheet. Use a stable variation per parcel.
            uint hash = unchecked((uint)i * 2654435761u);
            float uptake = Math.Min(1, (36 + 72 * (hash >> 16) / 65535f) * _dt) * (1 - gap / width);
            float delta = Math.Max(0, jet - Vector3.Dot(direction, _velocities[i]));
            _velocities[i] += direction * (uptake * delta);
        }
    }

    private void Refine(Vector3 center, float radius)
    {
        int initial = _count;
        float reach = radius + 0.65f * Spacing;
        for (int i = 0; i < initial && _count + 7 <= _positions.Length; i++)
        {
            var p = _positions[i];
            var horizontal = new Vector2(p.X - center.X, p.Z - center.Z);
            if (_volume[i] != 1 || p.Y < -1.15f * Spacing || horizontal.LengthSquared() > reach * reach)
                continue;
            // Keep the center of mass and momentum of the parent cell.
            for (int k = 0; k < 8; k++)
            {
                int child = k == 0 ? i : _count++;
                var corner = new Vector3(k & 1, (k >> 1) & 1, (k >> 2) & 1);
                _positions[child] = p + (corner - new Vector3(0.5f)) * (0.5f * Spacing);
                _velocities[child] = _velocities[i];
                _volume[child] = 0.125f;
            }
        }
    }

    private void ProjectBoundaries(Vector3 center, float radius)
    {
        for (int i = 0; i < _count; i++)
        {
            float padding = (_volume[i] == 1 ? 0.48f : 0.24f) * Spacing;
            var p = _predicted[i];
            var delta = p - center;
            float contact = radius + padding;
            if (radius > 0 && delta.LengthSquared() < contact * contact)
            {
                var n = delta.LengthSquared() > 1e-12f ? Vector3.Normalize(delta) : Vector3.UnitY;
                p = center + n * contact;
            }
            _predicted[i] = Vector3.Clamp(p, Min + new Vector3(padding), Max - new Vector3(padding));
        }
    }

    private void FindNeighbors()
    {
        Array.Fill(_heads, -1);
        _pairs = 0;
        // The extra 0.4 spacing keeps nearby pairs available during the constraint iterations.
        float range = 2 * Spacing;
        for (int i = 0; i < _count; i++)
        {
            var p = _predicted[i];
            var c = (p - Min) / range;
            int cell = (int)c.X + 1 + _columns * ((int)c.Y + 1 + _rows * ((int)c.Z + 1));
            for (int z = -1; z <= 1; z++)
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                int bin = cell + x + _columns * (y + _rows * z);
                for (int j = _heads[bin]; j >= 0; j = _next[j])
                {
                    if (Vector3.DistanceSquared(p, _predicted[j]) >= range * range)
                        continue;
                    if (_pairs == _neighbors.Length)
                        Array.Resize(ref _neighbors, _pairs * 2);
                    _neighbors[_pairs++] = new Pair { A = i, B = j };
                }
            }
            _next[i] = _heads[cell];
            _heads[cell] = i;
        }
    }

    private static float WallSupport(float distance)
    {
        float w = Math.Clamp(1.5f - distance, 0, 1);
        const float plane = Kernel * (Axis * Axis * Axis + 4 * Diagonal * Diagonal * Diagonal);
        return 1 - plane * w * w;
    }

    private void ProjectDensity()
    {
        Array.Clear(_gradient, 0, _count);
        Array.Clear(_correction, 0, _count);
        Array.Clear(_denominator, 0, _count);
        for (int i = 0; i < _count; i++)
            _density[i] = Kernel * _volume[i];

        foreach (ref var pair in _neighbors.AsSpan(0, _pairs))
        {
            int i = pair.A, j = pair.B;
            var delta = _predicted[i] - _predicted[j];
            float w = 1 - delta.LengthSquared() * _invH2;
            if (w <= 0)
            {
                pair.Weight = 0;
                continue;
            }
            float weight = pair.Weight = Kernel * w * w * w;
            var g = pair.Gradient = delta * (-6 * Kernel * _invH2 * w * w);
            float gg = g.LengthSquared();
            _density[i] += weight * _volume[j];
            _density[j] += weight * _volume[i];
            _gradient[i] += g * _volume[j];
            _gradient[j] -= g * _volume[i];
            _denominator[i] += gg * _volume[j];
            _denominator[j] += gg * _volume[i];
        }
        for (int i = 0; i < _count; i++)
        {
            var p = _predicted[i];
            var d = Vector3.Min(p - Min, Max - p) / Spacing;
            float target = WallSupport(d.X) * WallSupport(d.Y) * WallSupport(d.Z);
            // Enforce compression only so the free surface can separate.
            float error = Math.Max(0, _density[i] - target);
            _lambda[i] = -error / (_gradient[i].LengthSquared() + _volume[i] * _denominator[i] + 0.6f * _invH2);
        }
        foreach (ref var pair in _neighbors.AsSpan(0, _pairs))
        {
            if (pair.Weight == 0) continue;
            int i = pair.A, j = pair.B;
            var correction = pair.Gradient * (_lambda[i] + _lambda[j]);
            _correction[i] += correction * _volume[j];
            _correction[j] -= correction * _volume[i];
        }
        for (int i = 0; i < _count; i++)
            _predicted[i] += 0.6f * _correction[i];
    }

    private void SmoothVelocities()
    {
        Array.Clear(_correction, 0, _count);
        foreach (ref var pair in _neighbors.AsSpan(0, _pairs))
        {
            int i = pair.A, j = pair.B;
            var exchange = (_velocities[j] - _velocities[i]) * (0.18f * pair.Weight);
            _correction[i] += exchange * _volume[j];
            _correction[j] -= exchange * _volume[i];
        }
        for (int i = 0; i < _count; i++)
        {
            var velocity = _velocities[i] + _correction[i];
            float maxSpeed = 0.45f * Spacing / _dt;
            _velocities[i] = velocity.LengthSquared() > maxSpeed * maxSpeed
                ? Vector3.Normalize(velocity) * maxSpeed : velocity;
        }
    }
}

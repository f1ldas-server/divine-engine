using Divine.Engine.Physics;

// Continue particle motion into the surrounding ocean with a damped 2D wave equation.
// This sample uses a 5 ms step, 14 cm cells and a propagation speed of 2.6 m/s.
internal sealed class RippleField
{
    public const int Size = 96;
    private const float Cell = 0.14f;
    public const float Width = Size * Cell;
    private readonly float[] _height = new float[Size * Size];
    private readonly float[] _velocity = new float[Size * Size];
    public ReadOnlySpan<float> Height => _height;

    public void Step(PositionBasedFluid fluid)
    {
        float dt = (float)fluid.StepDuration.TotalSeconds;
        float area = fluid.Spacing * fluid.Spacing / (Cell * Cell);
        for (int i = 0; i < fluid.Positions.Length; i++)
        {
            var p = fluid.Positions[i];
            float surface = 1 - Math.Abs(p.Y) / (1.3f * fluid.Spacing);
            if (surface <= 0) continue;
            float x = p.X / Cell + (Size - 1) * 0.5f;
            float y = p.Z / Cell + (Size - 1) * 0.5f;
            int k = (int)y * Size + (int)x;
            float u = x - (int)x, v = y - (int)y;
            float source = dt * 13 * surface * area * fluid.VolumeFractions[i] * fluid.Velocities[i].Y;
            _velocity[k] += source * (1 - u) * (1 - v);
            _velocity[k + 1] += source * u * (1 - v);
            _velocity[k + Size] += source * (1 - u) * v;
            _velocity[k + Size + 1] += source * u * v;
        }

        float coefficient = dt * 2.6f * 2.6f / (Cell * Cell);
        for (int y = 1; y < Size - 1; y++)
        for (int x = 1; x < Size - 1; x++)
        {
            int k = y * Size + x;
            float laplacian = _height[k - 1] + _height[k + 1] + _height[k - Size] + _height[k + Size] - 4 * _height[k];
            int edge = Math.Min(Math.Min(x, Size - 1 - x), Math.Min(y, Size - 1 - y));
            float damping = 1 - dt * (1.65f + 3 * Math.Max(0, 10 - edge));
            _velocity[k] = (_velocity[k] + coefficient * laplacian) * damping;
        }
        for (int k = 0; k < _height.Length; k++)
            _height[k] += dt * _velocity[k];
    }
}

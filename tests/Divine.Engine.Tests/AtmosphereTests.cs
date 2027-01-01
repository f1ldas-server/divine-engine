using System.Numerics;
using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Divine.Engine.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class AtmosphereTests
{
    private static PlanetAtmosphere Profile() =>
        new(100, 14, new Vector3(0.028f, 0.067f, 0.16f), 0.032f, 2.45f, 1.05f);

    [TestMethod]
    [DataRow(0f)]
    [DataRow(5f)]
    [DataRow(14f)]
    public void VerticalTransmissionMatchesIntegratedExponentialLayers(float altitude)
    {
        var air = Profile();
        double Depth(double scale) => scale * (Math.Exp(-altitude / scale) - Math.Exp(-air.Thickness / scale));
        float Expected(float coefficient) => (float)Math.Exp(
            -coefficient * Depth(air.RayleighScaleHeight) - air.Mie * Depth(air.MieScaleHeight));
        var actual = air.SunTransmittance(altitude, 1);
        Assert.AreEqual(Expected(air.Rayleigh.X), actual.X, 0.0005f);
        Assert.AreEqual(Expected(air.Rayleigh.Y), actual.Y, 0.0005f);
        Assert.AreEqual(Expected(air.Rayleigh.Z), actual.Z, 0.0005f);
    }

    [TestMethod]
    public void LongerSunPathsLoseBlueFirstAndAltitudeReducesExtinction()
    {
        var air = Profile();
        var noon = air.SunTransmittance(0, 1);
        var horizon = air.SunTransmittance(0, 0);
        var peak = air.SunTransmittance(5, 0);
        Assert.IsTrue(horizon.X > horizon.Y && horizon.Y > horizon.Z && horizon.Z > 0);
        Assert.IsTrue(horizon.X < noon.X && horizon.Y < noon.Y && horizon.Z < noon.Z);
        Assert.IsTrue(peak.X > horizon.X && peak.Y > horizon.Y && peak.Z > horizon.Z);
        Assert.IsLessThan(noon.Z / noon.X, horizon.Z / horizon.X);
    }

    [TestMethod]
    public void SunCanGrazeThePlanetFromAltitudeUntilThePlanetBlocksIt()
    {
        var air = Profile();
        Assert.AreEqual(Vector3.Zero, air.SunTransmittance(0, -0.01f));
        Assert.IsGreaterThan(0f, air.SunTransmittance(7, -0.34f).X);
        Assert.AreEqual(Vector3.Zero, air.SunTransmittance(7, -0.37f));
        Assert.AreEqual(Vector3.Zero, air.SunTransmittance(14, -1));
        Assert.AreEqual(Vector3.One, air.SunTransmittance(14, 0));
    }

    [TestMethod]
    public void EmptyShellIsTransparentAndAerosolsAloneAreNeutral()
    {
        var vacuum = new PlanetAtmosphere(100, 14, Vector3.Zero, 0, 2, 1);
        Assert.AreEqual(Vector3.One, vacuum.SunTransmittance(2, 0.5f));
        var haze = new PlanetAtmosphere(100, 14, Vector3.Zero, 0.1f, 2, 1);
        var light = haze.SunTransmittance(2, 0.5f);
        Assert.AreEqual(new Vector3(light.X), light);
        Assert.IsTrue(light.X > 0 && light.X < 1);
    }

    [TestMethod]
    public void InvalidProfilesAndSamplesFailBeforeGraphicsWork()
    {
        var air = Profile();
        foreach (float bad in new[] { -1f, 0, float.NaN, float.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(bad, 1, Vector3.One, 0, 2, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, bad, Vector3.One, 0, 2, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, 1, Vector3.One, 0, bad, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, 1, Vector3.One, 0, 2, bad));
        }
        foreach (float bad in new[] { -1f, float.NaN, float.PositiveInfinity })
        {
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, 1, new(0, bad, 0), 0, 2, 1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, 1, Vector3.One, bad, 2, 1));
        }
        foreach (float bad in new[] { -1f, 1f, float.NaN })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, 1, Vector3.One, 0, 2, 1, bad));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new PlanetAtmosphere(100, float.Epsilon, Vector3.One, 0, 2, 1));
        foreach (float bad in new[] { -1f, 15, float.NaN })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => air.SunTransmittance(bad, 1));
        foreach (float bad in new[] { -1.1f, 1.1f, float.NaN })
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => air.SunTransmittance(0, bad));
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.CreateAtmosphereMap(air));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void ShaderClipsRaysAndMatchesDirectAndViewTransmission()
    {
        var window = new WindowApplication("Atmosphere check", 320, 240);
        bool rendered = false;
        window.Rendering += (w, h) =>
        {
            using var shader = window.CreateShaderProgram("""
                #version 330 core
                layout(location = 0) in vec3 position;
                void main() { gl_Position = vec4(position, 1); }
                """, "#version 330 core\n" + AtmosphereMap.FragmentSource + "\n" + """
                uniform vec3 eye, ray, background, power;
                uniform float limit;
                out vec4 color;
                void main() {
                    vec3 sun = vec3(0,0,1);
                    vec3 value = limit < 0.0 ? divineSunTransmittance(eye, sun)
                        : divineAtmosphere(eye, ray, limit, sun, power, background);
                    color = vec4(value, 1);
                }
                """);
            using var triangle = window.CreateMesh(
                [new(new(-1,-1,0), default), new(new(3,-1,0), default), new(new(-1,3,0), default)], [0, 1, 2]);
            using var map = window.CreateAtmosphereMap(Profile());
            map.Bind(shader);
            Assert.ThrowsExactly<ArgumentException>(() => shader.SetVector3("limit", Vector3.Zero));
            Vector3 Read(Vector3 eye, Vector3 ray, float limit, Vector3 background, Vector3 power)
            {
                shader.SetVector3("eye", eye);
                shader.SetVector3("ray", ray);
                shader.SetFloat("limit", limit);
                shader.SetVector3("background", background);
                shader.SetVector3("power", power);
                triangle.Draw();
                var pixel = new byte[4];
                GL.ReadPixels(w / 2, h / 2, 1, 1, PixelFormat.Rgba, PixelType.UnsignedByte, pixel);
                return new Vector3(pixel[0], pixel[1], pixel[2]) / 255;
            }
            var up = Vector3.UnitZ;
            var ground = up * 100;
            var orbit = up * 300;
            var expected = map.Profile.SunTransmittance(0, 1);
            var zero = Vector3.Zero;
            var one = Vector3.One;
            Assert.AreEqual(0, Vector3.Distance(expected, Read(ground, up, -1, one, zero)), 0.005f);
            Assert.AreEqual(0, Vector3.Distance(expected, Read(ground, up, 100, one, zero)), 0.01f);
            Assert.AreEqual(0, Vector3.Distance(expected, Read(orbit, -up, 200, one, zero)), 0.01f);
            Assert.AreEqual(one, Read(orbit, -up, 180, one, one));
            Assert.AreEqual(one, Read(orbit, Vector3.UnitX, 800, one, one));
            Assert.AreEqual(zero, Read(orbit, up, 800, zero, one));
            var sky = Read(ground, Vector3.UnitX, 100, zero, one);
            Assert.IsTrue(sky.Z > sky.X && sky.X > 0);
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
            map.Dispose();
            Assert.ThrowsExactly<ObjectDisposedException>(() => map.Bind(shader));
            rendered = true;
            window.RequestStop();
        };
        GraphicsTestHost.Run(window);
        Assert.IsTrue(rendered);
    }
}

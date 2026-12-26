using Divine.Engine.Desktop;
using Divine.Engine.Desktop.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Desktop;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class ShaderProgramTests
{
    private const string Vertex = """
        #version 330 core
        out vec3 tint;
        void main() { tint = vec3(1.0); gl_Position = vec4(0.0, 0.0, 0.0, 1.0); }
        """;
    private const string Fragment = """
        #version 330 core
        in vec3 tint;
        uniform float intensity;
        out vec4 color;
        void main() { color = vec4(tint * intensity, 1.0); }
        """;

    [TestMethod]
    public void InvalidSourcesAreRejectedBeforeAccessingOpenGL()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<ArgumentNullException>(() => window.CreateShaderProgram(null!, Fragment));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateShaderProgram(Vertex, " "));
        Assert.ThrowsExactly<ArgumentException>(() => window.CreateShaderProgram(Vertex + '\0', Fragment));
    }

    [TestMethod]
    public void CreationRequiresALiveWindowContext()
    {
        var window = new WindowApplication("Test", 320, 240);
        Assert.ThrowsExactly<InvalidOperationException>(() => window.CreateShaderProgram(Vertex, Fragment));
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void FailedShadersAllowRecoveryAndProgramsReleaseBeforeContextShutdown()
    {
        var window = new WindowApplication("Shader check", 320, 240);
        ShaderProgram? program = null;
        int handle = 0;
        window.GraphicsInitialized += () =>
        {
            void ExpectFailure(string vertex, string fragment, string stage)
            {
                var error = Assert.ThrowsExactly<InvalidOperationException>(
                    () => window.CreateShaderProgram(vertex, fragment));
                StringAssert.Contains(error.Message, stage);
            }

            ExpectFailure("invalid", Fragment, "VertexShader compilation failed");
            ExpectFailure(Vertex, "invalid", "FragmentShader compilation failed");
            // Both stages compile, but shared uniforms must agree on their type.
            ExpectFailure("""
                #version 330 core
                uniform vec3 intensity;
                out vec3 tint;
                void main() { tint = intensity; gl_Position = vec4(0.0, 0.0, 0.0, 1.0); }
                """, Fragment, "program link failed");
            program = window.CreateShaderProgram(Vertex, Fragment);
        };
        window.Rendering += (_, _) =>
        {
            program!.SetFloat("intensity", 0.75f);
            handle = GL.GetInteger(GetPName.CurrentProgram);
            Assert.AreNotEqual(0, handle);
            GL.GetProgram(handle, GetProgramParameterName.AttachedShaders, out int attached);
            Assert.AreEqual(0, attached);
            GL.GetUniform(handle, GL.GetUniformLocation(handle, "intensity"), out float value);
            Assert.AreEqual(0.75f, value);
            Assert.ThrowsExactly<ArgumentException>(() => program.SetFloat("absent", 1f));
            using (var other = window.CreateShaderProgram(Vertex, Fragment))
            {
                other.Use();
                Assert.AreNotEqual(handle, GL.GetInteger(GetPName.CurrentProgram));
                program.Use();
            }
            Assert.AreEqual(handle, GL.GetInteger(GetPName.CurrentProgram));
            window.RequestStop();
        };
        window.GraphicsShutdown += () =>
        {
            program?.Dispose();
            Assert.IsFalse(GL.IsProgram(handle));
            Assert.AreEqual(ErrorCode.NoError, GL.GetError());
        };

        RunOnTestThread(window);
        Assert.AreNotEqual(0, handle);
        program!.Dispose();
        Assert.ThrowsExactly<ObjectDisposedException>(program.Use);
    }

    [TestMethod, TestCategory("GPU"), DoNotParallelize]
    public void PartialGraphicsInitializationStillReleasesResources()
    {
        var window = new WindowApplication("Shader cleanup check", 320, 240);
        ShaderProgram? program = null;
        window.GraphicsInitialized += () =>
        {
            program = window.CreateShaderProgram(Vertex, Fragment);
            window.CreateShaderProgram(Vertex, "invalid");
        };
        window.GraphicsShutdown += () => program?.Dispose();
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => RunOnTestThread(window));
        StringAssert.Contains(error.Message, "FragmentShader compilation failed");
        Assert.IsNotNull(program);
        Assert.ThrowsExactly<ObjectDisposedException>(program.Use);
    }

    private static void RunOnTestThread(WindowApplication window)
    {
        // VSTest invokes tests on worker threads. Keep each window on its creating
        // thread and restore the process-wide OpenTK check before other tests run.
        bool check = GLFWProvider.CheckForMainThread;
        try
        {
            GLFWProvider.CheckForMainThread = false;
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            window.Run(timeout.Token);
        }
        finally
        {
            GLFWProvider.CheckForMainThread = check;
        }
    }
}

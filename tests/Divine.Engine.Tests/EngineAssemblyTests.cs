using System.Reflection;
using System.Runtime.Versioning;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[assembly: Parallelize(Scope = ExecutionScope.MethodLevel)]

namespace Divine.Engine.Tests;

[TestClass]
public sealed class EngineAssemblyTests
{
    [TestMethod]
    public void EngineLoadsAsANet10Library()
    {
        var engine = Assembly.Load("Divine.Engine");
        var target = engine.GetCustomAttribute<TargetFrameworkAttribute>();

        Assert.IsNull(engine.EntryPoint);
        Assert.AreEqual(".NETCoreApp,Version=v10.0", target?.FrameworkName);
    }

    [TestMethod]
    public void EngineHasNoGameOrTestAssemblyDependencies()
    {
        var engine = Assembly.Load("Divine.Engine");

        foreach (var reference in engine.GetReferencedAssemblies())
        {
            var name = reference.Name!;
            Assert.IsFalse(name.StartsWith("Divine.Syntax", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Divine.Engine.Tests", StringComparison.OrdinalIgnoreCase)
                || name.StartsWith("Microsoft.VisualStudio.TestPlatform", StringComparison.OrdinalIgnoreCase),
                $"Unexpected engine dependency: {name}");
        }
    }
}

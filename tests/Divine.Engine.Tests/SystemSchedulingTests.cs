using Divine.Engine.Ecs;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class SystemSchedulingTests
{
    private sealed record Callback(Action<EntityRegistry, TimeSpan> Run) : IEcsSystem
    {
        public void Update(EntityRegistry registry, TimeSpan deltaTime) => Run(registry, deltaTime);
    }

    private readonly List<string> _calls = [];
    private readonly SystemGroup _systems = new EntityRegistry().Systems;

    private IEcsSystem Register(string name)
    {
        var system = new Callback((_, _) => _calls.Add(name));
        _systems.Add(system);
        return system;
    }

    private void CheckOrder(params string[] expected)
    {
        _calls.Clear();
        _systems.Update(TimeSpan.Zero);
        CollectionAssert.AreEqual(expected, _calls);
    }

    [TestMethod]
    public void EarliestReadyRegistrationWinsAcrossBranchesAndRepeatedUpdates()
    {
        var finish = Register("finish");
        var left = Register("left");
        var right = Register("right");
        var start = Register("start");
        Register("other");
        CheckOrder("finish", "left", "right", "start", "other");

        Assert.IsTrue(_systems.AddDependency(finish, right));
        Assert.IsTrue(_systems.AddDependency(finish, left));
        Assert.IsTrue(_systems.AddDependency(right, start));
        Assert.IsTrue(_systems.AddDependency(left, start));
        Assert.IsFalse(_systems.AddDependency(left, start));
        CheckOrder("start", "left", "right", "finish", "other");
        CheckOrder("start", "left", "right", "finish", "other");
    }

    [TestMethod]
    public void CyclesAreRejectedBeforeAnySystemRunsAndTheGroupRemainsEditable()
    {
        var a = Register("a");
        var b = Register("b");
        var c = Register("c");
        Register("independent");
        _systems.AddDependency(a, b);
        _systems.AddDependency(b, c);
        Assert.ThrowsExactly<InvalidOperationException>(() => _systems.AddDependency(a, a));
        Assert.ThrowsExactly<InvalidOperationException>(() => _systems.AddDependency(c, a));
        Assert.IsFalse(_systems.RemoveDependency(c, a));
        Assert.IsEmpty(_calls);
        CheckOrder("c", "b", "a", "independent");

        Assert.IsTrue(_systems.RemoveDependency(b, c));
        Assert.IsFalse(_systems.RemoveDependency(b, c));
        CheckOrder("b", "a", "c", "independent");
        Assert.IsTrue(_systems.AddDependency(c, a));
        CheckOrder("b", "a", "c", "independent");
    }

    [TestMethod]
    public void RemovingASystemClearsIncomingAndOutgoingRulesButKeepsOtherRules()
    {
        var a = Register("a");
        var b = Register("b");
        var c = Register("c");
        var d = Register("d");
        _systems.AddDependency(a, b);
        _systems.AddDependency(b, c);
        _systems.AddDependency(c, d);
        CheckOrder("d", "c", "b", "a");

        Assert.IsTrue(_systems.Remove(b));
        CheckOrder("a", "d", "c");
        _systems.Add(b);
        Assert.IsFalse(_systems.RemoveDependency(a, b));
        Assert.IsFalse(_systems.RemoveDependency(b, c));
        CheckOrder("a", "d", "c", "b");
        Assert.IsTrue(_systems.RemoveDependency(c, d));
        CheckOrder("a", "c", "d", "b");
    }

    [TestMethod]
    public void RulesUseInstanceIdentityAndBelongToOneGroup()
    {
        var first = new Callback((_, _) => _calls.Add("same"));
        var second = first with { };
        _systems.Add(first);
        var middle = Register("middle");
        _systems.Add(second);
        _systems.AddDependency(first, middle);
        _systems.AddDependency(middle, second);
        CheckOrder("same", "middle", "same");

        var other = new EntityRegistry().Systems;
        other.Add(first);
        other.Add(middle);
        other.Add(second);
        Assert.IsTrue(other.AddDependency(second, first));
        Assert.IsTrue(other.AddDependency(middle, second));
        _calls.Clear();
        other.Update(TimeSpan.Zero);
        CollectionAssert.AreEqual(new[] { "same", "same", "middle" }, _calls);
        CheckOrder("same", "middle", "same");
    }

    [TestMethod]
    public void BothEndpointsMustBeRegisteredInTheGroup()
    {
        var here = Register("here");
        var foreign = new Callback((_, _) => Assert.Fail("Unexpected callback."));
        new EntityRegistry().Systems.Add(foreign);
        Assert.ThrowsExactly<ArgumentNullException>(() => _systems.AddDependency(null!, here));
        Assert.ThrowsExactly<ArgumentNullException>(() => _systems.RemoveDependency(here, null!));
        Assert.ThrowsExactly<ArgumentException>(() => _systems.AddDependency(here, foreign));
        Assert.ThrowsExactly<ArgumentException>(() => _systems.AddDependency(foreign, here));
        Assert.ThrowsExactly<ArgumentException>(() => _systems.RemoveDependency(here, foreign));
        CheckOrder("here");
    }

    [TestMethod]
    public void RuleChangesDuringCallbacksAreRejectedAndFailureDoesNotRunDependents()
    {
        var last = Register("last");
        var error = new InvalidOperationException("Failed prerequisite.");
        var first = new Callback((_, _) => throw error);
        var guard = new Callback((_, _) =>
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => _systems.RemoveDependency(last, first));
            Assert.ThrowsExactly<InvalidOperationException>(() => _systems.AddDependency(last, first));
            _calls.Add("guard");
        });
        _systems.Add(first);
        _systems.Add(guard);
        _systems.AddDependency(last, first);
        _systems.AddDependency(first, guard);

        var thrown = Assert.ThrowsExactly<InvalidOperationException>(() => _systems.Update(TimeSpan.Zero));
        Assert.AreSame(error, thrown);
        CollectionAssert.AreEqual(new[] { "guard" }, _calls);
        Assert.IsTrue(_systems.RemoveDependency(last, first));
        Assert.IsTrue(_systems.Remove(guard));
        Assert.IsTrue(_systems.Remove(first));
        CheckOrder("last");
    }

    [TestMethod]
    public void DependentQuerySeesComponentsWrittenEarlierInTheSameStep()
    {
        var registry = new EntityRegistry();
        var query = registry.Query<TimeSpan>();
        var step = TimeSpan.FromMilliseconds(25);
        var elapsed = TimeSpan.Zero;
        var reader = new Callback((entities, delta) =>
        {
            Assert.AreSame(registry, entities);
            Assert.AreEqual(step, delta);
            foreach (var id in query)
                elapsed += entities.Components<TimeSpan>().Get(id);
        });
        var writer = new Callback((entities, delta) => entities.Components<TimeSpan>().Add(entities.Create(), delta));
        registry.Systems.Add(reader);
        registry.Systems.Add(writer);
        registry.Systems.AddDependency(reader, writer);
        registry.Systems.Update(step);
        Assert.AreEqual(step, elapsed);
    }
}

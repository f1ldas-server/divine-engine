using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class EngineApplicationTests
{
    [TestMethod]
    public void RunOrdersCallbacksAndFinishesTheLastUpdateBeforeShutdown()
    {
        var events = new List<string>();
        var thread = Environment.CurrentManagedThreadId;
        int updates = 0;
        var app = new Probe
        {
            Initialize = () => events.Add("initialize"),
            Update = self =>
            {
                Assert.AreEqual(thread, Environment.CurrentManagedThreadId);
                updates++;
                Assert.IsLessThanOrEqualTo(3, updates, "The loop ignored a stop request.");
                if (updates == 3)
                {
                    self.RequestStop();
                    self.RequestStop();
                }
                events.Add($"update {updates}");
            },
            Shutdown = () => events.Add("shutdown")
        };

        app.Run();

        CollectionAssert.AreEqual(
            new[] { "initialize", "update 1", "update 2", "update 3", "shutdown" }, events);
    }

    [TestMethod]
    public void StopBeforeRunSkipsCallbacksAndConsumesTheRun()
    {
        var app = new Probe();
        app.RequestStop();
        app.Run();

        Assert.ThrowsExactly<InvalidOperationException>(() => app.Run());
    }

    [TestMethod]
    public void PreCancelledTokenSkipsAllCallbacks()
    {
        new Probe().Run(new CancellationToken(canceled: true));
    }

    [TestMethod]
    public void CancellationDuringInitializationSkipsUpdatesButStillShutsDown()
    {
        using var cancellation = new CancellationTokenSource();
        int shutdowns = 0;
        var app = new Probe
        {
            Initialize = cancellation.Cancel,
            Shutdown = () => shutdowns++
        };

        app.Run(cancellation.Token);

        Assert.AreEqual(1, shutdowns);
    }

    [TestMethod]
    public void CancellationDuringAnUpdateStopsBeforeTheNextOne()
    {
        using var cancellation = new CancellationTokenSource();
        int updates = 0;
        int shutdowns = 0;
        var app = new Probe
        {
            Initialize = () => { },
            Update = _ =>
            {
                updates++;
                Assert.AreEqual(1, updates);
                cancellation.Cancel();
            },
            Shutdown = () => shutdowns++
        };

        app.Run(cancellation.Token);

        Assert.AreEqual(1, updates);
        Assert.AreEqual(1, shutdowns);
    }

    [TestMethod]
    public void ReentrantAndRepeatedRunsCannotStartAnotherLifetime()
    {
        int shutdowns = 0;
        var app = new Probe
        {
            Initialize = () => { },
            Update = self =>
            {
                Assert.ThrowsExactly<InvalidOperationException>(() => self.Run());
                self.RequestStop();
            },
            Shutdown = () => shutdowns++
        };

        app.Run();
        Assert.ThrowsExactly<InvalidOperationException>(() => app.Run());
        Assert.AreEqual(1, shutdowns);
    }

    [TestMethod]
    public async Task StopFromAnotherThreadDoesNotInterruptTheActiveCallback()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var resume = new ManualResetEventSlim();
        var timeout = TimeSpan.FromSeconds(10);
        int updates = 0;
        int shutdowns = 0;
        var app = new Probe
        {
            Initialize = () => { },
            Update = _ =>
            {
                updates++;
                Assert.AreEqual(1, updates);
                entered.SetResult();
                Assert.IsTrue(resume.Wait(timeout));
            },
            Shutdown = () => shutdowns++
        };

        var worker = Task.Run(() => app.Run());
        try
        {
            await entered.Task.WaitAsync(timeout);
            app.RequestStop();
            Assert.AreEqual(0, shutdowns);
        }
        finally
        {
            resume.Set();
            await worker.WaitAsync(timeout);
        }
        Assert.AreEqual(1, shutdowns);
    }

    [TestMethod]
    public void FailedInitializationReleasesPartialResourcesAndPreservesTheException()
    {
        var failure = new InvalidOperationException("startup");
        MemoryStream? resource = null;
        int shutdowns = 0;
        var app = new Probe
        {
            Initialize = () =>
            {
                resource = new MemoryStream();
                throw failure;
            },
            Shutdown = () =>
            {
                shutdowns++;
                resource?.Dispose();
            }
        };

        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(() => app.Run()));
        Assert.AreEqual(1, shutdowns);
        Assert.IsNotNull(resource);
        Assert.IsFalse(resource.CanRead);
    }

    [TestMethod]
    public void UpdateFailureShutsDownOnceAndPropagates()
    {
        var failure = new InvalidOperationException("update");
        int shutdowns = 0;
        var app = new Probe
        {
            Initialize = () => { },
            Update = _ => throw failure,
            Shutdown = () => shutdowns++
        };

        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(() => app.Run()));
        Assert.AreEqual(1, shutdowns);
    }

    [TestMethod]
    public void ShutdownFailurePropagatesAfterNormalStop()
    {
        var failure = new InvalidOperationException("shutdown");
        var app = new Probe
        {
            Initialize = () => { },
            Update = self => self.RequestStop(),
            Shutdown = () => throw failure
        };

        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(() => app.Run()));
    }

    [TestMethod]
    public void BothFailuresAreReportedInExecutionOrder()
    {
        var update = new InvalidOperationException("update");
        var shutdown = new IOException("shutdown");
        var app = new Probe
        {
            Initialize = () => { },
            Update = _ => throw update,
            Shutdown = () => throw shutdown
        };

        var error = Assert.ThrowsExactly<AggregateException>(() => app.Run());

        CollectionAssert.AreEqual(new Exception[] { update, shutdown }, error.InnerExceptions);
    }

    private sealed class Probe : EngineApplication
    {
        public Action Initialize { get; init; } = () => Assert.Fail("Unexpected initialization.");
        public Action<Probe> Update { get; init; } = _ => Assert.Fail("Unexpected update.");
        public Action Shutdown { get; init; } = () => Assert.Fail("Unexpected shutdown.");

        protected override void OnInitialize() => Initialize();
        protected override void OnUpdate() => Update(this);
        protected override void OnShutdown() => Shutdown();
    }
}

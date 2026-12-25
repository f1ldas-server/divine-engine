using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Divine.Engine.Tests;

[TestClass]
public sealed class EngineLoggerTests
{
    [TestMethod]
    public void MinimumLevelFiltersBeforeDispatchAndPreservesDetails()
    {
        var entries = new List<LogEntry>();
        var logger = new EngineLogger(entries.Add) { MinimumLevel = LogLevel.Warning };
        var error = new IOException("missing file");
        logger.Write(LogLevel.Debug, "details");
        logger.Write(LogLevel.Information, "starting");
        logger.Write(LogLevel.Warning, "retrying");
        logger.Write(LogLevel.Error, "load failed", error);

        Assert.AreEqual(2, entries.Count);
        Assert.AreEqual(LogLevel.Warning, entries[0].Level);
        Assert.AreEqual(TimeSpan.Zero, entries[0].Timestamp.Offset);
        Assert.IsNull(entries[0].Exception);
        Assert.AreSame(error, entries[1].Exception);
        StringAssert.Contains(entries[1].ToString(), "[Error] load failed");
        StringAssert.Contains(entries[1].ToString(), "System.IO.IOException: missing file");
    }

    [TestMethod]
    public void CleanRunEmitsOnlyLifecycleMessages()
    {
        var entries = new List<LogEntry>();
        var app = new Probe { Logger = new EngineLogger(entries.Add) };
        app.Run();

        Assert.AreEqual(3, app.Updates);
        CollectionAssert.AreEqual(
            new[] { "Initializing application.", "Application initialized.", "Application stopped cleanly." },
            entries.Select(entry => entry.Message).ToArray());
        Assert.IsTrue(entries.All(entry => entry.Level == LogLevel.Information));
    }

    [TestMethod]
    public void PreCancelledRunDoesNotReportStartup()
    {
        var entries = new List<LogEntry>();
        new Probe { Logger = new EngineLogger(entries.Add) }.Run(new CancellationToken(true));
        Assert.AreEqual(0, entries.Count);
    }

    [TestMethod]
    public void BrokenOutputCannotHideInitializationFailureOrPreventCleanup()
    {
        var entries = new List<LogEntry>();
        var failure = new InvalidOperationException("startup");
        var app = new Probe
        {
            Logger = new EngineLogger(_ => throw new IOException("disk full"), entries.Add),
            StartupError = failure
        };

        Assert.AreSame(failure, Assert.ThrowsExactly<InvalidOperationException>(() => app.Run()));
        Assert.AreEqual(1, app.Shutdowns);
        Assert.AreEqual(2, entries.Count);
        Assert.AreEqual("Initialization failed.", entries[1].Message);
        Assert.AreSame(failure, entries[1].Exception);
    }

    [TestMethod]
    public void TwoFailuresReachTheLogAndCallerInExecutionOrder()
    {
        var entries = new List<LogEntry>();
        var app = new Probe
        {
            Logger = new EngineLogger(entries.Add) { MinimumLevel = LogLevel.Error },
            UpdateError = new InvalidOperationException("tick"),
            CleanupError = new IOException("cleanup")
        };

        var aggregate = Assert.ThrowsExactly<AggregateException>(() => app.Run());
        Assert.AreEqual(2, entries.Count);
        Assert.AreEqual("Update failed.", entries[0].Message);
        Assert.AreEqual("Shutdown failed.", entries[1].Message);
        Assert.AreSame(aggregate.InnerExceptions[0], entries[0].Exception);
        Assert.AreSame(aggregate.InnerExceptions[1], entries[1].Exception);
    }

    [TestMethod]
    public void ShutdownFailureNeverReportsCleanExit()
    {
        var entries = new List<LogEntry>();
        var failure = new IOException("cleanup");
        var app = new Probe { Logger = new EngineLogger(entries.Add), CleanupError = failure };

        Assert.AreSame(failure, Assert.ThrowsExactly<IOException>(() => app.Run()));
        Assert.AreEqual(3, entries.Count);
        Assert.AreEqual("Shutdown failed.", entries[^1].Message);
        Assert.AreSame(failure, entries[^1].Exception);
    }

    private sealed class Probe : EngineApplication
    {
        public Exception? StartupError { get; init; }
        public Exception? UpdateError { get; init; }
        public Exception? CleanupError { get; init; }
        public int Updates { get; private set; }
        public int Shutdowns { get; private set; }

        protected override void OnInitialize()
        {
            if (StartupError is not null)
                throw StartupError;
        }

        protected override void OnUpdate()
        {
            if (UpdateError is not null)
                throw UpdateError;
            if (++Updates == 3)
                RequestStop();
        }

        protected override void OnShutdown()
        {
            Shutdowns++;
            if (CleanupError is not null)
                throw CleanupError;
        }
    }
}

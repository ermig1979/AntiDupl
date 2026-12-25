using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace AntiDupl.NET.Regression.Tests;

/// <summary>Thrown by a test of a <see cref="SkippableTheoryAttribute"/> to be reported as skipped.</summary>
public sealed class SkippedException : Exception
{
    public SkippedException(string reason) : base(reason) { }
}

/// <summary>
/// A theory whose tests can say while they run that they are skipped: xunit 2
/// only knows this beforehand. Follows xunit's own sample, DynamicSkipExample.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
[XunitTestCaseDiscoverer("AntiDupl.NET.Regression.Tests." + nameof(SkippableTheoryDiscoverer), "AntiDupl.NET.Regression.Tests")]
public sealed class SkippableTheoryAttribute : TheoryAttribute { }

public sealed class SkippableTheoryDiscoverer : TheoryDiscoverer
{
    public SkippableTheoryDiscoverer(IMessageSink messages) : base(messages) { }

    protected override IEnumerable<IXunitTestCase> CreateTestCasesForDataRow(ITestFrameworkDiscoveryOptions options,
        ITestMethod method, IAttributeInfo theory, object[] row)
    {
        yield return new SkippableTestCase(DiagnosticMessageSink, options.MethodDisplayOrDefault(), options.MethodDisplayOptionsOrDefault(), method, row);
    }
}

public sealed class SkippableTestCase : XunitTestCase
{
    [Obsolete("For xunit's deserializer only")]
    public SkippableTestCase() { }

    public SkippableTestCase(IMessageSink messages, TestMethodDisplay display, TestMethodDisplayOptions options, ITestMethod method, object[] row)
        : base(messages, display, options, method, row) { }

    public override async Task<RunSummary> RunAsync(IMessageSink messages, IMessageBus bus, object[] arguments,
        ExceptionAggregator aggregator, CancellationTokenSource cancellation)
    {
        var skipBus = new SkipBus(bus);
        RunSummary summary = await base.RunAsync(messages, skipBus, arguments, aggregator, cancellation);
        summary.Failed -= skipBus.Skipped;
        summary.Skipped += skipBus.Skipped;
        return summary;
    }

    private sealed class SkipBus : IMessageBus
    {
        private readonly IMessageBus m_bus;

        public SkipBus(IMessageBus bus) => m_bus = bus;

        public int Skipped { get; private set; }

        public bool QueueMessage(IMessageSinkMessage message)
        {
            if (message is ITestFailed failed && failed.ExceptionTypes.FirstOrDefault() == typeof(SkippedException).FullName)
            {
                ++Skipped;
                return m_bus.QueueMessage(new TestSkipped(failed.Test, failed.Messages[0]));
            }
            return m_bus.QueueMessage(message);
        }

        public void Dispose() { } // the bus is the caller's
    }
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Commands;

/// <summary>Property-based tests for <see cref="CombinedReactiveCommand{TParam, TResult}" /> and its combine-latest sinks.</summary>
public class CombinedReactiveCommandTests
{
    /// <summary>The most sources a generated combination has.</summary>
    private const int MaxSources = 6;

    /// <summary>The longest generated event script.</summary>
    private const int MaxEvents = 40;

    /// <summary>Event kinds below this value are value notifications.</summary>
    private const int FirstTerminalKind = 6;

    /// <summary>The event kind that completes a source.</summary>
    private const int CompleteKind = 6;

    /// <summary>The event kind that faults a source.</summary>
    private const int ErrorKind = 7;

    /// <summary>The ending that faults the source.</summary>
    private const int ErrorEnding = 1;

    /// <summary>The ending that completes the source.</summary>
    private const int CompleteEnding = 2;

    /// <summary>The span of values a source may emit; small so equal values repeat.</summary>
    private const int ValueSpan = 3;

    /// <summary>A source count with a random script of (source, kind, value) events.</summary>
    private static readonly Gen<(int Count, List<(int Source, int Kind, int Value)> Events)> ScriptGen =
        Gen.Int[1, MaxSources].SelectMany(static count => Gen.Select(Gen.Int[0, count - 1], Gen.Int[0, ErrorKind], Gen.Int[0, ValueSpan - 1], static (source, kind, value) => (source, kind, value))
            .List[0, MaxEvents]
            .Select(events => (count, events)));

    /// <summary>The combined can-execute sink must emit the AND of the latest values once every source has reported.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task AllTrueCanExecuteMatchesCombineLatestModel() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var sources = Enumerable.Range(0, script.Count).Select(static _ => new Signal<bool>()).ToArray();
            var observer = new Recorder<bool>();
            using var subscription = new CombinedReactiveCommand<int, int>.AllTrueCanExecuteObservable([.. sources]).Subscribe(observer);
            var model = new CombineModel<bool>(script.Count);
            var expected = new List<bool>();

            foreach (var (source, kind, value) in script.Events)
            {
                var item = value != 0;
                if (!model.Accepts(source))
                {
                    continue;
                }

                if (kind < FirstTerminalKind)
                {
                    sources[source].OnNext(item);
                    if (model.Next(source, item))
                    {
                        expected.Add(model.Latest.TrueForAll(static latest => latest));
                    }
                }
                else if (kind == CompleteKind)
                {
                    sources[source].OnCompleted();
                    model.Complete(source);
                }
                else
                {
                    sources[source].OnError(new InvalidOperationException("boom"));
                    model.Fail();
                }
            }

            await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            await Assert.That(observer.Errors).IsEqualTo(model.Failed ? 1 : 0);
            await Assert.That(observer.Completions).IsEqualTo(model.Finished ? 1 : 0);
        });

    /// <summary>The combined results sink must emit a snapshot list of every source's latest value.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task CombinedResultsMatchCombineLatestModelAndAreSnapshots() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var sources = Enumerable.Range(0, script.Count).Select(static _ => new Signal<int>()).ToArray();
            var observer = new Recorder<IList<int>>();
            using var subscription = new CombinedReactiveCommand<int, int>.CombinedResultsObservable([.. sources]).Subscribe(observer);
            var model = new CombineModel<int>(script.Count);
            var expected = new List<int[]>();

            foreach (var (source, kind, value) in script.Events)
            {
                if (!model.Accepts(source))
                {
                    continue;
                }

                if (kind < FirstTerminalKind)
                {
                    sources[source].OnNext(value);
                    if (model.Next(source, value))
                    {
                        expected.Add([.. model.Latest]);
                    }
                }
                else if (kind == CompleteKind)
                {
                    sources[source].OnCompleted();
                    model.Complete(source);
                }
                else
                {
                    sources[source].OnError(new InvalidOperationException("boom"));
                    model.Fail();
                }
            }

            await Assert.That(observer.Values.Count).IsEqualTo(expected.Count);
            await Assert.That(observer.Values.Zip(expected, static (actual, wanted) => actual.SequenceEqual(wanted)).All(static same => same)).IsTrue();
            await Assert.That(observer.Values.Distinct().Count()).IsEqualTo(observer.Values.Count);
            await Assert.That(observer.Errors).IsEqualTo(model.Failed ? 1 : 0);
            await Assert.That(observer.Completions).IsEqualTo(model.Finished ? 1 : 0);
        });

    /// <summary>The merged exception sink must forward every exception in order, stop at the first error and complete after all sources.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task MergedExceptionsForwardEveryExceptionInArrivalOrder() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var sources = Enumerable.Range(0, script.Count).Select(static _ => new Signal<Exception>()).ToArray();
            var observer = new Recorder<Exception>();
            var subscription = new CombinedReactiveCommand<int, int>.MergedExceptionsObservable([.. sources]).Subscribe(observer);
            var model = new CombineModel<Exception>(script.Count);
            var expected = new List<Exception>();

            foreach (var (source, kind, _) in script.Events)
            {
                if (!model.Accepts(source))
                {
                    continue;
                }

                if (kind < FirstTerminalKind)
                {
                    var exception = new InvalidOperationException("value");
                    sources[source].OnNext(exception);
                    expected.Add(exception);
                }
                else if (kind == CompleteKind)
                {
                    sources[source].OnCompleted();
                    model.Complete(source);
                }
                else
                {
                    sources[source].OnError(new InvalidOperationException("boom"));
                    model.Fail();
                }
            }

            await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            await Assert.That(observer.Errors).IsEqualTo(model.Failed ? 1 : 0);
            await Assert.That(observer.Completions).IsEqualTo(model.Finished ? 1 : 0);

            subscription.Dispose();
            sources[0].OnNext(new InvalidOperationException("after dispose"));
            await Assert.That(observer.Values.Count).IsEqualTo(expected.Count);
        });

    /// <summary>The failure sink must map only a parent error into a value and never forward booleans.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task CanExecuteFailureMapsOnlyErrorsToValues() =>
        Gen.Bool.List[0, MaxEvents].Select(Gen.Int[0, CompleteEnding]).SampleAsync(static async (values, ending) =>
        {
            var source = new Signal<bool>();
            var observer = new Recorder<Exception>();
            using var subscription = new CombinedReactiveCommand<int, int>.CanExecuteFailureObservable(source).Subscribe(observer);
            var failure = new InvalidOperationException("gate failed");

            foreach (var value in values)
            {
                source.OnNext(value);
            }

            await Assert.That(observer.Values).IsEmpty();

            if (ending == ErrorEnding)
            {
                source.OnError(failure);
                await Assert.That(observer.Values.Count).IsEqualTo(1);
                await Assert.That(observer.Values[0]).IsSameReferenceAs(failure);
                await Assert.That(observer.Completions).IsEqualTo(1);
            }
            else if (ending == CompleteEnding)
            {
                source.OnCompleted();
                await Assert.That(observer.Values).IsEmpty();
                await Assert.That(observer.Completions).IsEqualTo(1);
            }
        });

    /// <summary>The combined command's CanExecute must equal the parent gate AND every child's CanExecute after every step.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task CombinedCanExecuteIsParentGateAndEveryChild() =>
        Gen.Int[1, MaxSources].SelectMany(static count => Gen.Select(Gen.Int[0, count], Gen.Bool, static (gate, value) => (gate, value)).List[0, MaxEvents].Select(events => (count, events)))
            .SampleAsync(static async script =>
            {
                using var harness = new CombinedHarness(script.count);
                var parentLatest = false;

                foreach (var (gate, value) in script.events)
                {
                    if (gate == script.count)
                    {
                        harness.Parent.OnNext(value);
                        parentLatest = value;
                    }
                    else
                    {
                        harness.ChildGates[gate].OnNext(value);
                    }

                    var children = harness.ChildCanExecute.TrueForAll(static values => values[^1]);
                    await Assert.That(harness.CanExecute[^1]).IsEqualTo(parentLatest && children);
                }
            });

    /// <summary>An error from any child or the parent gate must reach the combined ThrownExceptions exactly once.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ChildAndGateErrorsAreReportedExactlyOnce() =>
        Gen.Int[1, MaxSources].SelectMany(static count => Gen.Int[0, count].Select(failing => (count, failing)))
            .SampleAsync(static async script =>
            {
                using var harness = new CombinedHarness(script.count);
                var failure = new InvalidOperationException("failed");

                if (script.failing == script.count)
                {
                    harness.Parent.OnError(failure);
                }
                else
                {
                    harness.ChildGates[script.failing].OnNext(true);
                    harness.Parent.OnNext(true);
                    _ = harness.Command.Execute(0).Subscribe(new Recorder<IList<int>>());
                    harness.ChildSources[script.failing].OnError(failure);
                }

                await Assert.That(harness.Thrown.Count).IsEqualTo(1);
                await Assert.That(harness.Thrown[0]).IsSameReferenceAs(failure);
            });

    /// <summary>The model of a combine-latest over a number of sources with the library's terminal rules.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    private sealed class CombineModel<T>
    {
        /// <summary>Whether each source has completed.</summary>
        private readonly bool[] _completed;

        /// <summary>Whether each source has reported a value.</summary>
        private readonly bool[] _has;

        /// <summary>Initializes a new instance of the <see cref="CombineModel{T}" /> class.</summary>
        /// <param name="count">The number of sources.</param>
        public CombineModel(int count)
        {
            _completed = new bool[count];
            _has = new bool[count];
            Latest = [.. new T[count]];
        }

        /// <summary>Gets the latest value per source.</summary>
        public List<T> Latest { get; }

        /// <summary>Gets a value indicating whether a source failed and the output stopped.</summary>
        public bool Failed { get; private set; }

        /// <summary>Gets a value indicating whether every source completed and the output completed.</summary>
        public bool Finished { get; private set; }

        /// <summary>Checks that a source can still send notifications.</summary>
        /// <param name="source">The source index.</param>
        /// <returns><see langword="true"/> while the source and the output are live.</returns>
        public bool Accepts(int source) => !Failed && !Finished && !_completed[source];

        /// <summary>Records a value.</summary>
        /// <param name="source">The source index.</param>
        /// <param name="value">The value.</param>
        /// <returns><see langword="true"/> when the output emits.</returns>
        public bool Next(int source, T value)
        {
            _has[source] = true;
            Latest[source] = value;
            return Array.TrueForAll(_has, static has => has);
        }

        /// <summary>Records a completion.</summary>
        /// <param name="source">The source index.</param>
        public void Complete(int source)
        {
            _completed[source] = true;
            Finished = Array.TrueForAll(_completed, static done => done);
        }

        /// <summary>Records an error.</summary>
        public void Fail() => Failed = true;
    }

    /// <summary>A combined command over children driven by signals.</summary>
    private sealed class CombinedHarness : IDisposable
    {
        /// <summary>Initializes a new instance of the <see cref="CombinedHarness" /> class.</summary>
        /// <param name="count">The number of child commands.</param>
        public CombinedHarness(int count)
        {
            var children = new List<ReactiveCommandBase<int, int>>();
            for (var i = 0; i < count; i++)
            {
                var gate = new Signal<bool>();
                var source = new Signal<int>();
                ChildGates.Add(gate);
                ChildSources.Add(source);
                var child = ReactiveCommand.CreateFromObservable<int, int>(_ => source, gate, Sequencer.Immediate);
                children.Add(child);
                ChildCanExecute.Add(child.CanExecute.Collect());
            }

            Command = ReactiveCommand.CreateCombined(children, Parent, Sequencer.Immediate);
            CanExecute = Command.CanExecute.Collect();
            Thrown = Command.ThrownExceptions.Collect();
        }

        /// <summary>Gets the signal for the parent gate.</summary>
        public Signal<bool> Parent { get; } = new();

        /// <summary>Gets the child gate signals.</summary>
        public List<Signal<bool>> ChildGates { get; } = [];

        /// <summary>Gets the signals each child's execution returns.</summary>
        public List<Signal<int>> ChildSources { get; } = [];

        /// <summary>Gets the recorded CanExecute emissions of each child.</summary>
        public List<Collection<bool>> ChildCanExecute { get; } = [];

        /// <summary>Gets the combined command.</summary>
        public CombinedReactiveCommand<int, int> Command { get; }

        /// <summary>Gets the recorded CanExecute emissions of the combined command.</summary>
        public Collection<bool> CanExecute { get; }

        /// <summary>Gets the recorded exceptions of the combined command.</summary>
        public Collection<Exception> Thrown { get; }

        /// <inheritdoc/>
        public void Dispose() => Command.Dispose();
    }

    /// <summary>An observer that records everything it receives.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    private sealed class Recorder<T> : IObserver<T>
    {
        /// <summary>Gets the values received.</summary>
        public List<T> Values { get; } = [];

        /// <summary>Gets the number of errors received.</summary>
        public int Errors { get; private set; }

        /// <summary>Gets the number of completions received.</summary>
        public int Completions { get; private set; }

        /// <inheritdoc/>
        public void OnNext(T value) => Values.Add(value);

        /// <inheritdoc/>
        public void OnError(Exception error) => Errors++;

        /// <inheritdoc/>
        public void OnCompleted() => Completions++;
    }
}

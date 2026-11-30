// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities.Schedulers;

namespace ReactiveUI.Tests.Utilities;

/// <summary>Property-based tests for <see cref="SchedulingObserver{T}" /> and the ScheduleOrInline helpers.</summary>
public class SchedulingObserverTests
{
    /// <summary>The step that sends a value.</summary>
    private const int StepNext = 0;

    /// <summary>The log entry for a completion.</summary>
    private const string CompletedEntry = "completed";

    /// <summary>The step that sends an error.</summary>
    private const int StepError = 2;

    /// <summary>The step that sends a completion.</summary>
    private const int StepComplete = 3;

    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 40;

    /// <summary>The span of generated values.</summary>
    private const int ValueSpan = 100;

    /// <summary>Random scripts of notifications and scheduler runs.</summary>
    private static readonly Gen<List<(int Step, int Value)>> ScriptGen =
        Gen.Select(Gen.Int[StepNext, StepComplete], Gen.Int[0, ValueSpan], static (step, value) => (step, value)).List[0, MaxSteps];

    /// <summary>Notifications must reach the downstream only when the scheduler runs, complete and in arrival order.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ScheduledNotificationsArriveInOrderOnlyWhenTheSchedulerRuns() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var scheduler = new VirtualTimeScheduler();
            var downstream = new Log();
            var observer = new SchedulingObserver<int>(downstream, scheduler);
            var sent = new List<string>();
            var delivered = 0;

            foreach (var (step, value) in script)
            {
                switch (step)
                {
                    case StepNext:
                    {
                        observer.OnNext(value);
                        sent.Add($"next {value}");
                        break;
                    }

                    case StepError:
                    {
                        observer.OnError(new InvalidOperationException(value.ToString()));
                        sent.Add($"error {value}");
                        break;
                    }

                    case StepComplete:
                    {
                        observer.OnCompleted();
                        sent.Add(CompletedEntry);
                        break;
                    }

                    default:
                    {
                        scheduler.Start();
                        delivered = sent.Count;
                        break;
                    }
                }

                await Assert.That(downstream.Entries.SequenceEqual(sent.Take(delivered))).IsTrue();
            }

            scheduler.Start();
            await Assert.That(downstream.Entries.SequenceEqual(sent)).IsTrue();
        });

    /// <summary>With the immediate scheduler every notification must be delivered synchronously and in order.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ImmediateSchedulerDeliversSynchronouslyInOrder() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var downstream = new Log();
            var observer = new SchedulingObserver<int>(downstream, Sequencer.Immediate);
            var sent = new List<string>();

            foreach (var (step, value) in script)
            {
                if (step == StepNext)
                {
                    observer.OnNext(value);
                    sent.Add($"next {value}");
                }
                else if (step == StepError)
                {
                    observer.OnError(new InvalidOperationException(value.ToString()));
                    sent.Add($"error {value}");
                }
                else
                {
                    observer.OnCompleted();
                    sent.Add(CompletedEntry);
                }

                await Assert.That(downstream.Entries.SequenceEqual(sent)).IsTrue();
            }
        });

    /// <summary>ScheduleOrInline must run inline on the immediate scheduler and defer on any other scheduler.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ScheduleOrInlineRunsInlineOnlyOnTheImmediateScheduler() =>
        Gen.Int[0, ValueSpan].SampleAsync(static async value =>
        {
            var inline = 0;
            _ = Sequencer.Immediate.ScheduleOrInline(value, (_, state) =>
            {
                inline = state;
                return ReactiveUI.Primitives.Disposables.EmptyDisposable.Instance;
            });

            var scheduler = new VirtualTimeScheduler();
            var deferred = -1;
            _ = scheduler.ScheduleOrInline(() => deferred = value);
            await Assert.That(inline).IsEqualTo(value);
            await Assert.That(deferred).IsEqualTo(-1);

            scheduler.Start();
            await Assert.That(deferred).IsEqualTo(value);
        });

    /// <summary>An observer that logs every notification as text.</summary>
    private sealed class Log : IObserver<int>
    {
        /// <summary>Gets the logged notifications.</summary>
        public List<string> Entries { get; } = [];

        /// <inheritdoc/>
        public void OnNext(int value) => Entries.Add($"next {value}");

        /// <inheritdoc/>
        public void OnError(Exception error) => Entries.Add($"error {error.Message}");

        /// <inheritdoc/>
        public void OnCompleted() => Entries.Add(CompletedEntry);
    }
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

#if REACTIVE_SHIM
using ReactiveUI.Internal;
#endif

namespace ReactiveUI.Tests.Utilities;

/// <summary>Property-based tests for <see cref="TaskObservable{T}" /> and <see cref="StartWithObservable{T}" />.</summary>
public class TaskObservableTests
{
    /// <summary>The outcome where the task returns a value.</summary>
    private const int OutcomeResult = 0;

    /// <summary>The outcome where the task faults.</summary>
    private const int OutcomeFault = 1;

    /// <summary>The outcome where the task is cancelled.</summary>
    private const int OutcomeCancel = 2;

    /// <summary>The longest generated source sequence.</summary>
    private const int MaxValues = 30;

    /// <summary>A random outcome and result value.</summary>
    private static readonly Gen<(int Outcome, int Value)> OutcomeGen =
        Gen.Select(Gen.Int[OutcomeResult, OutcomeCancel], Gen.Int, static (outcome, value) => (outcome, value));

    /// <summary>A task must produce exactly one terminal: a value then completion, the unwrapped fault or a cancellation error.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task TaskObservableEmitsExactlyOneTerminalForEveryOutcome() =>
        OutcomeGen.SampleAsync(static async input =>
        {
            var fault = new InvalidOperationException("faulted");
            var observer = new RecordingObserver<int>();

            _ = new TaskObservable<int>(CreateTask(input.Outcome, input.Value, fault)).Subscribe(observer);

            await CheckTerminal(observer, input.Outcome, input.Value, fault);
        });

    /// <summary>The start-with observable must emit its value first and then the source sequence unchanged.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task StartWithEmitsTheValueThenTheSource() =>
        Gen.Select(Gen.Int, Gen.Int.List[0, MaxValues], Gen.Bool, static (first, values, complete) => (first, values, complete))
            .SampleAsync(static async input =>
            {
                var source = new Signal<int>();
                var observer = new RecordingObserver<int>();
                using var subscription = new StartWithObservable<int>(source, input.first).Subscribe(observer);

                input.values.ForEach(source.OnNext);
                if (input.complete)
                {
                    source.OnCompleted();
                }

                await Assert.That(observer.Values.SequenceEqual(input.values.Prepend(input.first))).IsTrue();
                await Assert.That(observer.Completions).IsEqualTo(input.complete ? 1 : 0);
            });

    /// <summary>Creates a task that has already ended with the chosen outcome.</summary>
    /// <param name="outcome">The outcome.</param>
    /// <param name="value">The result value.</param>
    /// <param name="fault">The fault.</param>
    /// <returns>The ended task.</returns>
    private static Task<int> CreateTask(int outcome, int value, Exception fault) =>
        outcome switch
        {
            OutcomeResult => Task.FromResult(value),
            OutcomeFault => Task.FromException<int>(fault),
            _ => Task.FromCanceled<int>(new(canceled: true)),
        };

    /// <summary>Asserts the single terminal an observer saw for an outcome.</summary>
    /// <param name="observer">The observer.</param>
    /// <param name="outcome">The outcome.</param>
    /// <param name="value">The expected result value.</param>
    /// <param name="fault">The expected fault.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    private static async Task CheckTerminal(RecordingObserver<int> observer, int outcome, int value, Exception fault)
    {
        if (outcome == OutcomeResult)
        {
            await Assert.That(observer.Values.SequenceEqual([value])).IsTrue();
            await Assert.That(observer.Completions).IsEqualTo(1);
            await Assert.That(observer.Errors).IsEmpty();
        }
        else if (outcome == OutcomeFault)
        {
            await Assert.That(observer.Errors.Single()).IsSameReferenceAs(fault);
            await Assert.That(observer.Completions).IsEqualTo(0);
            await Assert.That(observer.Values).IsEmpty();
        }
        else
        {
            await Assert.That(observer.Errors.Single()).IsTypeOf<TaskCanceledException>();
            await Assert.That(observer.Completions).IsEqualTo(0);
            await Assert.That(observer.Values).IsEmpty();
        }
    }
}

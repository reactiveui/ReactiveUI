// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Utilities;

/// <summary>Property-based tests for <see cref="ScheduledSubject{T}" />.</summary>
public class ScheduledSubjectTests
{
    /// <summary>The step that adds a subscriber.</summary>
    private const int StepSubscribe = 0;

    /// <summary>The step that disposes a subscription, possibly one already disposed.</summary>
    private const int StepUnsubscribe = 1;

    /// <summary>The step that sends a value.</summary>
    private const int StepSend = 2;

    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 40;

    /// <summary>The number of subscription slots a script can address.</summary>
    private const int Slots = 6;

    /// <summary>Random scripts of subscribe, unsubscribe and send steps.</summary>
    private static readonly Gen<List<(int Step, int Slot)>> ScriptGen =
        Gen.Select(Gen.Int[StepSubscribe, StepSend], Gen.Int[0, Slots - 1], static (step, slot) => (step, slot)).List[0, MaxSteps];

    /// <summary>Values go to the default observer only while nobody is subscribed, and to every subscriber exactly once in order.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DefaultObserverReceivesValuesOnlyWhenNoSubscriberIsAttached() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var defaultObserver = new RecordingObserver<int>();
            using var subject = new ScheduledSubject<int>(Sequencer.Immediate, defaultObserver);
            var subscribers = new List<(RecordingObserver<int> Observer, IDisposable Subscription, bool Active, List<int> Expected)>();
            var expectedDefault = new List<int>();
            var counter = 0;

            foreach (var (step, slot) in script)
            {
                if (step == StepSubscribe)
                {
                    var observer = new RecordingObserver<int>();
                    subscribers.Add((observer, subject.Subscribe(observer), true, []));
                }
                else if (step == StepUnsubscribe && subscribers.Count > 0)
                {
                    var index = slot % subscribers.Count;
                    subscribers[index].Subscription.Dispose();
                    subscribers[index] = subscribers[index] with { Active = false };
                }
                else if (step == StepSend)
                {
                    counter++;
                    subject.OnNext(counter);
                    var attached = subscribers.Where(static entry => entry.Active).ToList();
                    attached.ForEach(entry => entry.Expected.Add(counter));
                    if (attached.Count == 0)
                    {
                        expectedDefault.Add(counter);
                    }
                }
            }

            await Assert.That(defaultObserver.Values.SequenceEqual(expectedDefault)).IsTrue();
            foreach (var (observer, _, _, expected) in subscribers)
            {
                await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            }
        });

    /// <summary>A subject disposed after any traffic must report itself disposed and tolerate further disposal.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DisposedSubjectReportsDisposedAndToleratesRepeatedDisposal() =>
        Gen.Int.List[0, MaxSteps].SampleAsync(static async values =>
        {
            var subject = new ScheduledSubject<int>(Sequencer.Immediate, new RecordingObserver<int>());
            values.ForEach(subject.OnNext);
            await Assert.That(subject.IsDisposed).IsFalse();

            subject.Dispose();

            await Assert.That(subject.IsDisposed).IsTrue();
            await Assert.That(subject.Dispose).ThrowsNothing();
        });
}

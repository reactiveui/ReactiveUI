// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities.Schedulers;

namespace ReactiveUI.Tests.Wpf;

/// <summary>Checks the view host's virtual idle deadline.</summary>
public class IdleTimeoutObservableTests
{
    /// <summary>Only the most recent uninterrupted deactivation can fire an idle notification.</summary>
    /// <returns>A task that compares emission times with a model of one pending deadline.</returns>
    [Test]
    public Task IdleTimeoutMatchesThePendingDeadline() =>
        Gen.Select(Gen.Int[1, 9], Gen.Bool).Array[1, 25].SampleAsync(static async operations =>
        {
            const int TimeoutTicks = 5;
            using var deactivated = new Signal<RxVoid>();
            using var reactivated = new Signal<RxVoid>();
            var scheduler = new VirtualTimeScheduler();
            var start = scheduler.Now;
            var signal = new IdleTimeoutObservable(deactivated, reactivated, static () => TimeSpan.FromTicks(TimeoutTicks), scheduler);
            var actual = new List<long>();
            var expected = new List<long>();
            long clock = 0;
            long? deadline = TimeoutTicks;
            using (signal.Subscribe(_ => actual.Add((scheduler.Now - start).Ticks)))
            {
                deactivated.OnNext(RxVoid.Default);
                foreach (var (ticks, cancel) in operations.Prepend((TimeoutTicks, false)))
                {
                    clock += ticks;
                    if (deadline <= clock)
                    {
                        expected.Add(deadline.GetValueOrDefault());
                    }

                    scheduler.AdvanceBy(TimeSpan.FromTicks(ticks));
                    (cancel ? reactivated : deactivated).OnNext(RxVoid.Default);
                    deadline = cancel ? null : clock + TimeoutTicks;
                    await Assert.That(actual.SequenceEqual(expected)).IsTrue();
                }

                deactivated.OnNext(RxVoid.Default);
            }

            scheduler.AdvanceBy(TimeSpan.FromTicks(TimeoutTicks));
            await Assert.That(actual.SequenceEqual(expected)).IsTrue();
        });
}

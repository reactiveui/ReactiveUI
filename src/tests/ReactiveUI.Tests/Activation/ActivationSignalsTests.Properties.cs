// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;
using ReactiveUI.Tests.Utilities.Schedulers;

namespace ReactiveUI.Tests.Activation;

/// <summary>Checks ordered activation callbacks at the virtual scheduler boundary.</summary>
public partial class ActivationSignalsTests
{
    /// <summary>Scheduled callbacks retain their order and are ignored when their signals have been disposed.</summary>
    /// <returns>A task that compares the delivered activation sequence with the scheduled one.</returns>
    [Test]
    [NotInParallel]
    public Task ScheduledActivationPreservesOrderUntilDisposal() =>
        Gen.Select(Gen.Bool.Array[1, 20], Gen.Bool).SampleSerialAsync(static sample =>
            CheckScheduledActivationAsync(sample.Item1, sample.Item2));

    /// <summary>Schedules activation callbacks, then advances virtual time.</summary>
    /// <param name="operations">The queued activation states.</param>
    /// <param name="disposeBeforeRun">Whether to release the signals before the callbacks run.</param>
    /// <returns>A task that checks which callbacks reached observers.</returns>
    private static async Task CheckScheduledActivationAsync(bool[] operations, bool disposeBeforeRun)
    {
        var previous = RxSchedulers.MainThreadScheduler;
        var scheduler = new VirtualTimeScheduler();
        try
        {
            RxSchedulers.MainThreadScheduler = scheduler;
            var active = new Signal<RxVoid>();
            var inactive = new Signal<RxVoid>();
            var actual = new List<bool>();
            using var activation = active.Subscribe(_ => actual.Add(true));
            using var deactivation = inactive.Subscribe(_ => actual.Add(false));
            try
            {
                foreach (var value in operations)
                {
                    ActivationSignals.ScheduleActivation(value, active, inactive);
                }

                await Assert.That(actual).IsEmpty();
                if (disposeBeforeRun)
                {
                    ActivationSignals.DisposeWhen(true, active, inactive);
                }

                scheduler.Start();
                await Assert.That(actual.SequenceEqual(disposeBeforeRun ? [] : operations)).IsTrue();
            }
            finally
            {
                if (!disposeBeforeRun)
                {
                    ActivationSignals.DisposeWhen(true, active, inactive);
                }
            }
        }
        finally
        {
            RxSchedulers.MainThreadScheduler = previous;
        }
    }
}

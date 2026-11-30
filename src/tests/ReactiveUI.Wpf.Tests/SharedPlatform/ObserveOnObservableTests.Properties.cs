// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities.Schedulers;

namespace ReactiveUI.Tests.Wpf;

/// <summary>Checks queued observable notifications against their original sequence.</summary>
public class ObserveOnObservableTests
{
    /// <summary>Values and the terminal notification wait for the scheduler and retain arrival order.</summary>
    /// <returns>A task that checks both possible terminal notifications.</returns>
    [Test]
    public Task NotificationsArriveInSourceOrderOnTheScheduler() =>
        Gen.Select(Gen.Int.Array[1, 20], Gen.Bool).SampleAsync(static async (values, fail) =>
        {
            using var source = new Signal<int>();
            var scheduler = new VirtualTimeScheduler();
            var received = new List<int>();
            var errors = new List<Exception>();
            var completions = 0;
            using var subscription = new ObserveOnObservable<int>(source, scheduler).Subscribe(received.Add, errors.Add, () => completions++);
            foreach (var value in values)
            {
                source.OnNext(value);
            }

            var error = new InvalidOperationException("Observed source failed.");
            if (fail)
            {
                source.OnError(error);
            }
            else
            {
                source.OnCompleted();
            }

            await Assert.That(received).IsEmpty();
            await Assert.That(errors).IsEmpty();
            await Assert.That(completions).IsEqualTo(0);
            scheduler.Start();
            await Assert.That(received.SequenceEqual(values)).IsTrue();
            await Assert.That(errors.SequenceEqual(fail ? [error] : [])).IsTrue();
            await Assert.That(completions).IsEqualTo(fail ? 0 : 1);
        });
}

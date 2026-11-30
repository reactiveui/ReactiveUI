// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

extern alias reactive_testing;

using CsCheck;
using Microsoft.Reactive.Testing;
using ReactiveSchedulerExtensions = reactive_testing::ReactiveUI.Testing.TestSchedulerExtensions;

namespace ReactiveUI.Testing.Tests;

/// <summary>Checks conversion between milliseconds and Microsoft Reactive Testing's virtual clock.</summary>
public class TestSchedulerExtensionsTests
{
    /// <summary>All recorded notification kinds use the same tick mapping and preserve their values or errors.</summary>
    /// <returns>A task that checks times and notification contents.</returns>
    [Test]
    public Task RecordedNotificationsUseTimeSpanTicks() =>
        Gen.Select(Gen.Int, Gen.Int).SampleAsync(static async (tenths, value) =>
        {
            const double TenthsPerMillisecond = 10;
            var milliseconds = tenths / TenthsPerMillisecond;
            var ticks = TimeSpan.FromMilliseconds(milliseconds).Ticks;
            var exception = new InvalidOperationException("Recorded.");
            var next = ReactiveSchedulerExtensions.OnNextAt(milliseconds, value);
            var error = ReactiveSchedulerExtensions.OnErrorAt<int>(milliseconds, exception);
            var completed = ReactiveSchedulerExtensions.OnCompletedAt<int>(milliseconds);

            await Assert.That(next.Time).IsEqualTo(ticks);
            await Assert.That(next.Value.Value).IsEqualTo(value);
            await Assert.That(error.Time).IsEqualTo(ticks);
            await Assert.That(error.Value.Exception).IsSameReferenceAs(exception);
            await Assert.That(completed.Time).IsEqualTo(ticks);
            await Assert.That(completed.Value.Kind).IsEqualTo(System.Reactive.NotificationKind.OnCompleted);
        });

    /// <summary>Relative advances compose, while moving backward throws without rewinding the clock.</summary>
    /// <returns>A task that checks absolute and relative advances.</returns>
    [Test]
    public Task RelativeAndAbsoluteAdvancesReachTheSameClock() =>
        Gen.Select(Gen.Int[1, 1000], Gen.Int[1, 1000]).SampleAsync(static async (first, second) =>
        {
            var relative = new TestScheduler();
            var absolute = new TestScheduler();
            ReactiveSchedulerExtensions.AdvanceByMs(relative, first);
            ReactiveSchedulerExtensions.AdvanceByMs(relative, second);
            ReactiveSchedulerExtensions.AdvanceToMs(absolute, first + second);
            await Assert.That(relative.Clock).IsEqualTo(absolute.Clock);

            await Assert.That(() => ReactiveSchedulerExtensions.AdvanceToMs(absolute, first)).Throws<ArgumentOutOfRangeException>();
            await Assert.That(absolute.Clock).IsEqualTo(relative.Clock);
        });

    /// <summary>Unrepresentable millisecond values fail instead of producing misleading timestamps.</summary>
    /// <returns>A task that checks the invalid time conversion for each notification kind.</returns>
    [Test]
    public Task NonrepresentableMillisecondsAreRejected() =>
        Gen.OneOf(double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, double.MinValue)
            .SampleAsync(static async milliseconds =>
            {
                var next = await Assert.That(() => ReactiveSchedulerExtensions.OnNextAt(milliseconds, 0)).Throws<Exception>();
                var error = await Assert.That(() => ReactiveSchedulerExtensions.OnErrorAt<int>(milliseconds, new InvalidOperationException("Recorded."))).Throws<Exception>();
                var completed = await Assert.That(() => ReactiveSchedulerExtensions.OnCompletedAt<int>(milliseconds)).Throws<Exception>();
                var expected = double.IsNaN(milliseconds) ? typeof(ArgumentException) : typeof(OverflowException);
                await Assert.That(next?.GetType()).IsEqualTo(expected);
                await Assert.That(error?.GetType()).IsEqualTo(expected);
                await Assert.That(completed?.GetType()).IsEqualTo(expected);
            });
}

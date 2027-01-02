// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CsCheck;
using Microsoft.Reactive.Testing;
using SharedViewModel.Services;

namespace SharedViewModel.Tests;

/// <summary>Property checks for the clock against an exact virtual-time model.</summary>
public sealed partial class ClockTests
{
    /// <summary>Largest virtual chunk of time advanced in one step, in milliseconds.</summary>
    private const int ChunkMax = 50_000;

    /// <summary>Largest number of chunks advanced in one run.</summary>
    private const int ChunksMax = 40;

    /// <summary>Generates chunks of virtual time in milliseconds.</summary>
    private static readonly Gen<int[]> Chunks = Gen.Int[0, ChunkMax].Array[0, ChunksMax];

    /// <summary>Checks that the clock emits one sequential value per elapsed second at exact virtual times.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Tick_EmitsSequentialValuesAtExactSeconds(CancellationToken cancellationToken) =>
        Chunks.SampleAsync(
            async chunks =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var scheduler = new TestScheduler();
                var received = new List<(long Value, long At)>();
                using var subscription = new Clock(scheduler).Tick.Subscribe(value => received.Add((value, scheduler.Clock)));

                long total = 0;
                foreach (var chunk in chunks)
                {
                    scheduler.AdvanceBy(TimeSpan.FromMilliseconds(chunk).Ticks);
                    total += chunk;
                }

                var expected = total / MillisecondsPerSecond;
                await Assert.That(received.Count).IsEqualTo((int)expected);
                for (var k = 0; k < received.Count; k++)
                {
                    await Assert.That(received[k].Value).IsEqualTo(k);
                    await Assert.That(received[k].At).IsEqualTo(TimeSpan.FromSeconds(k + 1).Ticks);
                }
            },
            threads: 1);

    /// <summary>Checks that a later subscriber gets its own sequence counted from its own subscription time.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Tick_IsColdForEverySubscriber(CancellationToken cancellationToken) =>
        Gen.Select(Gen.Int[0, ChunkMax], Gen.Int[0, ChunkMax]).SampleAsync(
            async (offset, afterOffset) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var scheduler = new TestScheduler();
                var clock = new Clock(scheduler);
                var first = new List<long>();
                var second = new List<long>();
                using var firstSubscription = clock.Tick.Subscribe(first.Add);
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(offset).Ticks);
                using var secondSubscription = clock.Tick.Subscribe(second.Add);
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(afterOffset).Ticks);

                await Assert.That(first.Count).IsEqualTo((offset + afterOffset) / MillisecondsPerSecond);
                await Assert.That(second.Count).IsEqualTo(afterOffset / MillisecondsPerSecond);
                for (var k = 0; k < second.Count; k++)
                {
                    await Assert.That(second[k]).IsEqualTo(k);
                }
            },
            threads: 1);

    /// <summary>Checks that disposing the subscription stops emission at the virtual time it was disposed.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Tick_StopsWhenTheSubscriptionIsDisposed(CancellationToken cancellationToken) =>
        Gen.Select(Gen.Int[0, ChunkMax], Gen.Int[0, ChunkMax]).SampleAsync(
            async (disposeAt, afterDispose) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var scheduler = new TestScheduler();
                var count = 0;
                var subscription = new Clock(scheduler).Tick.Subscribe(_ => count++);
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(disposeAt).Ticks);
                subscription.Dispose();
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(afterDispose).Ticks);

                await Assert.That(count).IsEqualTo(disposeAt / MillisecondsPerSecond);
            },
            threads: 1);
}

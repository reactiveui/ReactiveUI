// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.WinForms.Tests;

/// <summary>Checks the two-source combiner used by WinForms view hosts.</summary>
public class CombineLatestSinkTests
{
    /// <summary>Completing either source keeps its last value available to the other source.</summary>
    /// <returns>A task that checks the last and surviving value from each completion direction.</returns>
    [Test]
    public Task ACompletedSourceKeepsItsLastValue() =>
        Gen.Select(Gen.Int, Gen.Int, Gen.Int, Gen.Bool).SampleAsync(static async (left, right, next, completeFirst) =>
        {
            using var first = new Signal<int>();
            using var second = new Signal<int>();
            var pairs = new List<(int, int)>();
            using var sink = new CombineLatestSink<int, int>(first, second, (x, y) => pairs.Add((x, y)));
            first.OnNext(left);
            second.OnNext(right);
            (completeFirst ? first : second).OnCompleted();
            var remaining = completeFirst ? second : first;
            remaining.OnNext(next);
            remaining.OnCompleted();

            var expectedLast = completeFirst ? (left, next) : (next, right);
            await Assert.That(pairs.SequenceEqual([(left, right), expectedLast])).IsTrue();
        });

    /// <summary>Each value after both sources have emitted produces their latest pair, until disposal.</summary>
    /// <returns>A task that checks the pairs, original errors, and disposed subscriptions.</returns>
    [Test]
    public Task LatestPairsMatchTheTwoSourceModel() =>
        Gen.Select(Gen.Select(Gen.Bool, Gen.Int).Array[1, 25], Gen.Bool).SampleAsync(static async (updates, failFirst) =>
        {
            using var first = new Signal<int>();
            using var second = new Signal<int>();
            var expected = new List<(int, int)>();
            var received = new List<(int, int)>();
            var errors = new List<Exception>();
            int? latestFirst = null;
            int? latestSecond = null;
            var error = new InvalidOperationException("One source failed.");
            using (new CombineLatestSink<int, int>(first, second, (x, y) => received.Add((x, y)), errors.Add))
            {
                foreach (var (useFirst, value) in updates.Prepend((false, 0)).Prepend((true, 0)))
                {
                    if (useFirst)
                    {
                        latestFirst = value;
                        first.OnNext(value);
                    }
                    else
                    {
                        latestSecond = value;
                        second.OnNext(value);
                    }

                    if (latestFirst.HasValue && latestSecond.HasValue)
                    {
                        expected.Add((latestFirst.Value, latestSecond.Value));
                    }
                }

                (failFirst ? first : second).OnError(error);
                await Assert.That(received.SequenceEqual(expected)).IsTrue();
                await Assert.That(errors.SequenceEqual([error])).IsTrue();
            }

            (failFirst ? second : first).OnNext(1);
            await Assert.That(received.SequenceEqual(expected)).IsTrue();
        });
}

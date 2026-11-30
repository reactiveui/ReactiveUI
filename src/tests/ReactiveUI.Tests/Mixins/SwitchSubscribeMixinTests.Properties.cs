// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;

namespace ReactiveUI.Tests.Mixins;

/// <summary>Checks latest-inner selection, lifetime and termination.</summary>
public partial class SwitchSubscribeMixinTests
{
    /// <summary>Non-null inner streams replace the active stream and null values leave it alone.</summary>
    /// <returns>A task that compares the output to the active inner model.</returns>
    [Test]
    public Task SwitchSelectForwardsOnlyFromTheLatestInner() =>
        Gen.Select(Gen.Bool, Gen.Bool, Gen.Bool, Gen.Int).Array[1, 30].SampleAsync(static async operations =>
        {
            using var outer = new Signal<Signal<int>?>();
            using var first = new Signal<int>();
            using var second = new Signal<int>();
            var observer = new RecordingObserver<int>();
            var expected = new List<int>();
            Signal<int>? active = null;
            using (SwitchSubscribeMixins.SwitchSelect(outer, static inner => inner).Subscribe(observer))
            {
                foreach (var (switchInner, sendNull, useFirst, value) in operations)
                {
                    var inner = useFirst ? first : second;
                    if (switchInner)
                    {
                        outer.OnNext(sendNull ? null : inner);
                        active = sendNull ? active : inner;
                    }
                    else
                    {
                        inner.OnNext(value);
                        if (ReferenceEquals(active, inner))
                        {
                            expected.Add(value);
                        }
                    }
                }

                await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            }

            outer.OnNext(first);
            first.OnNext(0);
            await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Switch waits for both active streams to complete and ignores a stale inner's error.</summary>
    /// <returns>A task that checks both completion orders.</returns>
    [Test]
    public Task CompletionWaitsForOuterAndLatestInner() =>
        Gen.Select(Gen.Int, Gen.Bool).SampleAsync(static async (value, completeOuterFirst) =>
        {
            using var outer = new Signal<Signal<int>?>();
            using var stale = new Signal<int>();
            using var active = new Signal<int>();
            var observer = new RecordingObserver<int>();
            using var subscription = SwitchSubscribeMixins.SwitchSelect(outer, static inner => inner).Subscribe(observer);
            outer.OnNext(stale);
            outer.OnNext(active);
            stale.OnError(new InvalidOperationException("Stale inner."));
            active.OnNext(value);

            (completeOuterFirst ? outer.OnCompleted : (Action)active.OnCompleted)();
            await Assert.That(observer.Completions).IsEqualTo(0);
            (completeOuterFirst ? active.OnCompleted : (Action)outer.OnCompleted)();

            await Assert.That(observer.Values.SequenceEqual([value])).IsTrue();
            await Assert.That(observer.Errors).IsEmpty();
            await Assert.That(observer.Completions).IsEqualTo(1);
        });

    /// <summary>Outer errors, active inner errors and selector exceptions terminate with the original error.</summary>
    /// <returns>A task that checks the error and rejects later values.</returns>
    [Test]
    public Task SwitchSelectForwardsTheFirstLiveError() =>
        Gen.Select(Gen.Int, Gen.Bool, Gen.Bool).SampleAsync(static async (value, throwFromSelector, failOuter) =>
        {
            using var outer = new Signal<Signal<int>?>();
            using var active = new Signal<int>();
            using var broken = new Signal<int>();
            var error = new InvalidOperationException("Switch failed.");
            var observer = new RecordingObserver<int>();
            using var subscription = SwitchSubscribeMixins.SwitchSelect(outer, inner => ReferenceEquals(inner, broken) ? throw error : inner).Subscribe(observer);
            outer.OnNext(active);
            active.OnNext(value);
            if (throwFromSelector)
            {
                outer.OnNext(broken);
            }
            else if (failOuter)
            {
                outer.OnError(error);
            }
            else
            {
                active.OnError(error);
            }

            broken.OnNext(value);
            active.OnNext(value);
            await Assert.That(observer.Values.SequenceEqual([value])).IsTrue();
            await Assert.That(observer.Errors.SequenceEqual([error])).IsTrue();
            await Assert.That(observer.Completions).IsEqualTo(0);
        });
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Blazor.Internal;

namespace ReactiveUI.Blazor.Tests;

/// <summary>Checks ownership of first-render and component lifetime subscriptions.</summary>
public partial class ReactiveComponentStateTests
{
    /// <summary>Each replacement disposes the previous subscription once; component disposal releases the rest.</summary>
    /// <returns>A task that checks subscription disposal counts across assignments.</returns>
    [Test]
    public Task ReplacedAndLifetimeSubscriptionsAreDisposedOnce() =>
        Gen.Bool.Array[1, 25].SampleAsync(static async assignNull =>
        {
            var state = new ReactiveComponentState();
            var lifetime = new CountingDisposable();
            state.LifetimeDisposables.Add(lifetime);
            CountingDisposable? previous = null;
            var subscriptions = new List<CountingDisposable>();
            foreach (var clear in assignNull.Prepend(false))
            {
                var current = clear ? null : new CountingDisposable();
                state.FirstRenderSubscriptions = current;
                if (previous is not null)
                {
                    await Assert.That(previous.DisposeCount).IsEqualTo(1);
                }

                if (current is not null)
                {
                    subscriptions.Add(current);
                    await Assert.That(current.DisposeCount).IsEqualTo(0);
                }

                previous = current;
            }

            await Assert.That(lifetime.DisposeCount).IsEqualTo(0);
            state.Dispose();
            state.Dispose();
            await Assert.That(lifetime.DisposeCount).IsEqualTo(1);
            foreach (var subscription in subscriptions)
            {
                await Assert.That(subscription.DisposeCount).IsEqualTo(1);
            }
        });
}

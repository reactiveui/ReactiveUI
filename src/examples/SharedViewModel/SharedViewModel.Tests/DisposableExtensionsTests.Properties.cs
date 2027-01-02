// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Reactive.Disposables;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CsCheck;
using ReactiveUI.Primitives.Reactive.Disposables;

namespace SharedViewModel.Tests;

/// <summary>Property checks for the subscription-lifetime helpers.</summary>
public sealed partial class DisposableExtensionsTests
{
    /// <summary>Largest number of subscriptions added to one container.</summary>
    private const int SubscriptionsMax = 50;

    /// <summary>Largest number of times a container is disposed.</summary>
    private const int DisposalsMax = 3;

    /// <summary>Checks that every added subscription is returned unchanged and disposed once with a System.Reactive container.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisposeWith_CompositeDisposable_DisposesEachSubscriptionOnce(CancellationToken cancellationToken) =>
        Gen.Select(Gen.Int[0, SubscriptionsMax], Gen.Int[1, DisposalsMax]).SampleAsync(
            async (count, disposals) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var container = new CompositeDisposable();
                var items = new CountingDisposable[count];
                for (var i = 0; i < count; i++)
                {
                    items[i] = new();
                    await Assert.That(items[i].DisposeWith(container)).IsSameReferenceAs(items[i]);
                }

                for (var i = 0; i < disposals; i++)
                {
                    container.Dispose();
                }

                foreach (var item in items)
                {
                    await Assert.That(item.Disposals).IsEqualTo(1);
                }
            },
            threads: 1);

    /// <summary>Checks that every added subscription is returned unchanged and disposed once with a ReactiveUI container.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisposeWith_ContainerDisposable_DisposesEachSubscriptionOnce(CancellationToken cancellationToken) =>
        Gen.Select(Gen.Int[0, SubscriptionsMax], Gen.Int[1, DisposalsMax]).SampleAsync(
            async (count, disposals) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var container = new ContainerDisposable();
                var items = new CountingDisposable[count];
                for (var i = 0; i < count; i++)
                {
                    items[i] = new();
                    await Assert.That(items[i].DisposeWith(container)).IsSameReferenceAs(items[i]);
                }

                for (var i = 0; i < disposals; i++)
                {
                    container.Dispose();
                }

                foreach (var item in items)
                {
                    await Assert.That(item.Disposals).IsEqualTo(1);
                }
            },
            threads: 1);

    /// <summary>Checks that adding to a disposed container disposes the subscription at once.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task DisposeWith_DisposedContainer_DisposesImmediately(CancellationToken cancellationToken) =>
        Gen.Int[1, SubscriptionsMax].SampleAsync(
            async count =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var composite = new CompositeDisposable();
                var container = new ContainerDisposable();
                composite.Dispose();
                container.Dispose();
                for (var i = 0; i < count; i++)
                {
                    var first = new CountingDisposable().DisposeWith(composite);
                    var second = new CountingDisposable().DisposeWith(container);
                    await Assert.That(first.Disposals).IsEqualTo(1);
                    await Assert.That(second.Disposals).IsEqualTo(1);
                }
            },
            threads: 1);

    /// <summary>Counts how many times it is disposed.</summary>
    private sealed class CountingDisposable : IDisposable
    {
        /// <summary>Gets the number of disposals.</summary>
        public int Disposals { get; private set; }

        /// <inheritdoc/>
        public void Dispose() => Disposals++;
    }
}

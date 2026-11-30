// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;
using Splat;

namespace ReactiveUI.Tests.Activation;

/// <summary>Checks that view activation owns only the current view model and its current view block.</summary>
public partial class ViewForMixinsTests
{
    /// <summary>The highest positive affinity wins, with the first registration breaking ties.</summary>
    /// <returns>A task that checks which fetcher was called or that none could be found.</returns>
    [Test]
    [NotInParallel]
    public Task ActivationFetcherUsesTheHighestPositiveAffinity() =>
        Gen.Int[-2, 4].Array[1, 8].SampleSerialAsync(CheckActivationFetcherAsync);

    /// <summary>View blocks and the latest activatable view model are live only while the view is active.</summary>
    /// <returns>A task that checks the active state after each activation or swap.</returns>
    [Test]
    [NotInParallel]
    public async Task ViewActivationTracksTheLatestViewModel()
    {
        using var fetcher = WithActivatingViewFetcher();
        await Gen.Select(Gen.Bool, Gen.Bool, Gen.Int[0, 3]).Array[1, 30].SampleSerialAsync(static async operations =>
        {
            using var viewModelChanged = new BehaviorSignal<object?>(null);
            using var view = new ActivatingView();
            var first = new ActivatingViewModel();
            var second = new ActivatingViewModel();
            using var firstActivator = first.Activator;
            using var secondActivator = second.Activator;
            object?[] choices = [null, new object(), first, second];
            var liveBlocks = new System.Runtime.CompilerServices.StrongBox<int>();
            var blockStarts = 0;
            var expectedStarts = 0;
            var isActive = false;
            object? current = null;
            using var activation = view.WhenActivated(
                () =>
                {
                    liveBlocks.Value++;
                    blockStarts++;
                    return [Scope.Create(liveBlocks, static count => count.Value--)];
                },
                viewModelChanged);

            foreach (var (swap, activate, index) in operations)
            {
                if (swap)
                {
                    current = choices[index];
                    viewModelChanged.OnNext(current);
                }
                else
                {
                    isActive = activate;
                    expectedStarts += activate ? 1 : 0;
                    (activate ? view.Loaded : view.Unloaded).OnNext(RxVoid.Default);
                }

                await Assert.That(blockStarts).IsEqualTo(expectedStarts);
                await Assert.That(liveBlocks.Value).IsEqualTo(isActive ? 1 : 0);
                await Assert.That(first.IsActiveCount).IsEqualTo(isActive && ReferenceEquals(current, first) ? 1 : 0);
                await Assert.That(second.IsActiveCount).IsEqualTo(isActive && ReferenceEquals(current, second) ? 1 : 0);
            }
        });
    }

    /// <summary>Installs the generated registration list and resolves an activation stream through the public API.</summary>
    /// <param name="affinities">The affinities in registration order.</param>
    /// <returns>A task that checks the winning fetcher.</returns>
    private static async Task CheckActivationFetcherAsync(int[] affinities)
    {
        using var locator = new ModernDependencyResolver();
        var fetchers = affinities.Select(static affinity => new AffinityFetcher(affinity)).ToArray();
        foreach (var fetcher in fetchers)
        {
            locator.RegisterConstant<IActivationForViewFetcher>(fetcher);
        }

        using var scope = locator.WithResolver();
        ViewForMixins.ResetActivationFetcherCacheForTesting();
        try
        {
            var candidate = new FetcherView();
            var best = affinities.Max();
            if (best <= 0)
            {
                await Assert.That(candidate.WhenActivated).Throws<ArgumentException>();
            }
            else
            {
                using var activation = candidate.WhenActivated();
                await Assert.That(fetchers[Array.IndexOf(affinities, best)].Calls).IsEqualTo(1);
            }

            await Assert.That(fetchers.Sum(static fetcher => fetcher.Calls)).IsEqualTo(best > 0 ? 1 : 0);
        }
        finally
        {
            ViewForMixins.ResetActivationFetcherCacheForTesting();
        }
    }

    /// <summary>A view with no built-in activation support.</summary>
    private sealed class FetcherView : IActivatableView;

    /// <summary>Reports a fixed affinity and records selection.</summary>
    /// <param name="affinity">The affinity to return.</param>
    private sealed class AffinityFetcher(int affinity) : IActivationForViewFetcher
    {
        /// <summary>Gets the number of activation subscriptions requested from this fetcher.</summary>
        public int Calls { get; private set; }

        /// <inheritdoc/>
        public int GetAffinityForView(Type view) => affinity;

        /// <inheritdoc/>
        public IObservable<bool> GetActivationForView(IActivatableView view)
        {
            Calls++;
            return Signal.Silent<bool>();
        }
    }
}

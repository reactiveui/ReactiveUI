// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Xaml.Mocks;

namespace ReactiveUI.Tests.Wpf;

/// <summary>Checks contract fallback and view model attachment without a native view.</summary>
public class ViewHostResolutionTests
{
    /// <summary>The requested contract wins, then the optional fallback; only the returned view receives a model.</summary>
    /// <returns>A task that checks both the chosen view and the lookups performed.</returns>
    [Test]
    public Task ResolutionSelectsAndAttachesOnlyTheMatchingView() =>
        Gen.Select(Gen.Bool, Gen.Bool, Gen.Bool, Gen.Bool).SampleAsync(static async (hasContract, hasDefault, bypass, nullViewModel) =>
        {
            const string Contract = "contract";
            var locator = new RecordingViewLocator(static () => null);
            var viewModel = nullViewModel ? null : new object();
            var contractView = hasContract ? new TestView() : null;
            var defaultView = hasDefault ? new TestView() : null;
            var lookups = new List<string?>();
            var models = new List<object>();
            var proposed = contractView ?? (bypass ? null : defaultView);
            var expected = viewModel is null ? null : proposed;
            var attached = ViewHostResolution.ResolveAttachedView(
                (_, model, contract) =>
                {
                    models.Add(model);
                    lookups.Add(contract);
                    return contract is null ? defaultView : contractView;
                },
                locator,
                viewModel,
                Contract,
                bypass);

            await Assert.That(ReferenceEquals(attached, expected)).IsTrue();
            if (viewModel is null)
            {
                await Assert.That(lookups).IsEmpty();
            }
            else
            {
                await Assert.That(lookups.SequenceEqual(hasContract || bypass ? [Contract] : [Contract, null])).IsTrue();
                await Assert.That(models.TrueForAll(model => ReferenceEquals(model, viewModel))).IsTrue();
            }

            await Assert.That(ReferenceEquals(contractView?.ViewModel, ReferenceEquals(expected, contractView) && hasContract ? viewModel : null)).IsTrue();
            await Assert.That(ReferenceEquals(defaultView?.ViewModel, ReferenceEquals(expected, defaultView) && hasDefault ? viewModel : null)).IsTrue();
        });

    /// <summary>A view that records the assigned model.</summary>
    private sealed class TestView : IViewFor
    {
        /// <inheritdoc/>
        public object? ViewModel { get; set; }
    }
}

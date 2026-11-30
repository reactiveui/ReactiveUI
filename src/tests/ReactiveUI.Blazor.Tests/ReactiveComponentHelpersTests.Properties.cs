// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Blazor.Internal;

namespace ReactiveUI.Blazor.Tests;

/// <summary>Checks that equal view model values keep the current instance without a notification.</summary>
public class ReactiveComponentHelpersTests
{
    /// <summary>Only managed disposal sends deactivation, before releasing lifetime subscriptions.</summary>
    /// <returns>A task that checks the order and the managed-disposal guard.</returns>
    [Test]
    public Task ManagedDisposalDeactivatesBeforeReleasingSubscriptions() =>
        Gen.Int.Array[1, 15].SampleAsync(static async items =>
        {
            using var state = new ReactiveComponentState();
            var calls = new List<int>();
            using var deactivation = state.Deactivated.Subscribe(_ => calls.Add(items.Length));
            foreach (var item in items)
            {
                state.LifetimeDisposables.Add(Scope.Create((calls, item), static entry => entry.calls.Add(entry.item)));
            }

            ReactiveComponentHelpers.DeactivateAndDisposeState(false, state);
            await Assert.That(calls).IsEmpty();
            ReactiveComponentHelpers.DeactivateAndDisposeState(true, state);

            await Assert.That(calls.Count).IsEqualTo(items.Length + 1);
            await Assert.That(calls[0]).IsEqualTo(items.Length);
            await Assert.That(calls.Skip(1)).IsEquivalentTo(items);
        });

    /// <summary>Both setters preserve an equal instance and replace it and notify only on a value change.</summary>
    /// <returns>A task that checks value equality and instance identity after each assignment.</returns>
    [Test]
    public Task SettingViewModelOnlyNotifiesForAValueChange() =>
        Gen.Select(Gen.Bool, Gen.Int[0, 4]).Array[1, 20].SampleAsync(static async inputs =>
        {
            string? field = null;
            string? viewModelField = null;
            var names = new List<string?>();
            foreach (var (clear, key) in inputs)
            {
                var candidate = clear ? null : new string((char)('a' + key), 1);
                var changed = !string.Equals(field, candidate, StringComparison.Ordinal);
                var expected = changed ? candidate : field;
                var noticeCount = names.Count;
                var result = ReactiveComponentHelpers.SetIfChanged(ref field, candidate);
                ReactiveComponentHelpers.SetViewModel(ref viewModelField, candidate, names.Add);

                await Assert.That(result).IsEqualTo(changed);
                await Assert.That(ReferenceEquals(field, expected)).IsTrue();
                await Assert.That(ReferenceEquals(viewModelField, expected)).IsTrue();
                await Assert.That(names.Count).IsEqualTo(noticeCount + (changed ? 1 : 0));
            }

            await Assert.That(names.TrueForAll(static name => name == nameof(IViewFor.ViewModel))).IsTrue();
        });
}

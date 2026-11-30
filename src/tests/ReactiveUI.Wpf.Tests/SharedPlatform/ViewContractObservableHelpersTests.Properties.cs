// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using TUnit.Core.Executors;

namespace ReactiveUI.Tests.Wpf;

/// <summary>Checks platform orientation and contract notification order.</summary>
public partial class ViewContractObservableHelpersTests
{
    /// <summary>The stream prepends initial orientation and removes only consecutive duplicate contracts.</summary>
    /// <returns>A task that compares the contract stream with a simple sequence model.</returns>
    [Test]
    [TestExecutor<RuntimeModeTestExecutor>]
    public Task RuntimeContractsMatchConsecutiveDistinctOrientation() =>
        Gen.OneOf((string?)null, Portrait, Landscape).Array[1, 25].SampleAsync(static async changes =>
        {
            var values = new List<string?>();
            using var subscription = ViewContractObservableHelpers.Create(static () => Portrait, Signal.FromEnumerable(changes))
                .Subscribe(values.Add);
            var expected = new List<string?> { Portrait };
            foreach (var change in changes)
            {
                if (!string.Equals(expected[^1], change, StringComparison.Ordinal))
                {
                    expected.Add(change);
                }
            }

            await Assert.That(values.SequenceEqual(expected)).IsTrue();
        });
}

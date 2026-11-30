// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;

namespace ReactiveUI.Tests;

/// <summary>Checks filtering and terminal forwarding of observable values.</summary>
public partial class ObservableMixinsTest
{
    /// <summary>Filtering drops only null values and forwards the original terminal notification.</summary>
    /// <returns>A task that compares output with a LINQ filter.</returns>
    [Test]
    public Task WhereNotNullMatchesFilteringAndForwardsTerminal() =>
        Gen.Select(Gen.Select(Gen.Bool, Gen.Int).Array[1, 25], Gen.Bool).SampleAsync(static async (items, fail) =>
        {
            using var source = new Signal<int?>();
            var observer = new RecordingObserver<int?>();
            using var subscription = ObservableMixins.WhereNotNull(source).Subscribe(observer);
            foreach (var (hasValue, value) in items)
            {
                source.OnNext(hasValue ? value : null);
            }

            var error = new InvalidOperationException("Source failed.");
            if (fail)
            {
                source.OnError(error);
            }
            else
            {
                source.OnCompleted();
            }

            var expected = items.Where(static item => item.Item1).Select(static item => (int?)item.Item2);
            await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            await Assert.That(observer.Errors.SequenceEqual(fail ? [error] : [])).IsTrue();
            await Assert.That(observer.Completions).IsEqualTo(fail ? 0 : 1);
        });
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.ChangeSets;

/// <summary>Checks change-set indexing, enumeration and reason counts.</summary>
public class ReactiveChangeSetTests
{
    /// <summary>The change set preserves order and counts only the matching reasons.</summary>
    /// <returns>A task that checks indexed and enumerated access and both counts.</returns>
    [Test]
    public Task CountAndEnumerationMatchTheOriginalChanges() =>
        Gen.Select(Gen.Enum<ReactiveChangeReason>(), Gen.Int).Array[0, 30].SampleAsync(static async items =>
        {
            var changes = items.Select(static item => new ReactiveChange<int>(item.Item1, item.Item2, default, 0, -1)).ToList();
            var set = new ReactiveChangeSet<int>(changes);
            await Assert.That(set.Count).IsEqualTo(changes.Count);
            await Assert.That(set.Adds).IsEqualTo(items.Count(static item => item.Item1 == ReactiveChangeReason.Add));
            await Assert.That(set.Removes).IsEqualTo(items.Count(static item => item.Item1 == ReactiveChangeReason.Remove));
            await Assert.That(set.SequenceEqual(changes)).IsTrue();
            for (var i = 0; i < set.Count; i++)
            {
                await Assert.That(set[i]).IsEqualTo(changes[i]);
            }
        });
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Platforms.Apple;

/// <summary>Checks that UIKit batch updates reach the same state as the original sequential edits.</summary>
public class IndexNormalizerTests
{
    /// <summary>An unrecognized action is rejected rather than being translated to an invalid UIKit update.</summary>
    /// <returns>A task that checks the error for unsupported actions.</returns>
    [Test]
    public Task UnknownActionsAreRejected() =>
        Gen.Int[2, int.MaxValue].SampleAsync(static async action =>
        {
            var update = Update.Create((UpdateType)action, 0);
            await Assert.That(() => IndexNormalizer.Normalize([update])).Throws<NotSupportedException>();
        });

    /// <summary>Normalized deletes address original items and inserts address final positions.</summary>
    /// <returns>A task that checks both sets of indexes and replays them.</returns>
    [Test]
    public Task NormalizedBatchReproducesSequentialEdits() =>
        Gen.Select(Gen.Int[0, 15], Gen.Select(Gen.Bool, Gen.Int[0, 1000]).Array[1, 35]).SampleAsync(static async (count, operations) =>
        {
            var original = Enumerable.Range(0, count).ToList();
            var final = original.ToList();
            var edits = new List<Update>();
            var nextId = count;
            foreach (var (insert, seed) in operations)
            {
                if (insert || final.Count == 0)
                {
                    var index = seed % (final.Count + 1);
                    final.Insert(index, nextId);
                    nextId++;
                    edits.Add(Update.CreateAdd(index));
                }
                else
                {
                    var index = seed % final.Count;
                    final.RemoveAt(index);
                    edits.Add(Update.CreateDelete(index));
                }
            }

            var normalized = IndexNormalizer.Normalize(edits);
            var deletes = new List<int>();
            var inserts = new List<int>();
            foreach (var entry in normalized)
            {
                var update = await Assert.That(entry).IsNotNull();
                (update.Type == UpdateType.Delete ? deletes : inserts).Add(update.Index);
            }

            deletes.Sort(static (left, right) => right.CompareTo(left));
            inserts.Sort();
            var finalIds = final.ToHashSet();
            var expectedDeletes = original.Where(id => !finalIds.Contains(id)).Reverse();
            var expectedInserts = Enumerable.Range(0, final.Count).Where(index => final[index] >= count);
            await Assert.That(deletes.SequenceEqual(expectedDeletes)).IsTrue();
            await Assert.That(inserts.SequenceEqual(expectedInserts)).IsTrue();

            foreach (var index in deletes)
            {
                original.RemoveAt(index);
            }

            foreach (var index in inserts)
            {
                original.Insert(index, final[index]);
            }

            await Assert.That(original.SequenceEqual(final)).IsTrue();
        });
}

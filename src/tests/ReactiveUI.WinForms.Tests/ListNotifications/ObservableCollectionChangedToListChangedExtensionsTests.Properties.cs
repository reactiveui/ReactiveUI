// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using CsCheck;

namespace ReactiveUI.WinForms.Tests;

/// <summary>Checks that list-change subscribers can replay collection changes.</summary>
public class ObservableCollectionChangedToListChangedExtensionsTests
{
    /// <summary>Replaying range additions and deletions reaches the original collection's final items.</summary>
    /// <returns>A task that compares counts, replay positions and final values.</returns>
    [Test]
    public Task RangeNotificationsReplayToTheFinalList() =>
        Gen.Select(Gen.Int[0, 12], Gen.Int.Array[2, 8], Gen.Int[0, 100]).SampleAsync(static async (count, added, position) =>
        {
            var start = position % (count + 1);
            var source = Enumerable.Range(0, count).ToList();
            var model = source.ToList();
            source.InsertRange(start, added);
            var add = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, (IList)added, start);
            var additions = add.AsListChangedEventArgs().ToArray();
            await Assert.That(additions.Length).IsEqualTo(added.Length);
            foreach (var change in additions)
            {
                await Assert.That(change.ListChangedType).IsEqualTo(ListChangedType.ItemAdded);
                model.Insert(change.NewIndex, source[change.NewIndex]);
            }

            await Assert.That(model.SequenceEqual(source)).IsTrue();
            source.RemoveRange(start, added.Length);
            var remove = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Remove, (IList)added, start);
            var deletions = remove.AsListChangedEventArgs().ToArray();
            await Assert.That(deletions.Length).IsEqualTo(added.Length);
            foreach (var change in deletions)
            {
                await Assert.That(change.ListChangedType).IsEqualTo(ListChangedType.ItemDeleted);
                model.RemoveAt(change.NewIndex);
            }

            await Assert.That(model.SequenceEqual(source)).IsTrue();
        });

    /// <summary>A subscriber must refresh when an event does not identify a usable list index.</summary>
    /// <returns>A task that checks index-less add and remove notifications.</returns>
    [Test]
    public Task IndexlessEventsRequireAResetInsteadOfNegativeItemIndices() =>
        Gen.Int.Array[1, 15].SampleAsync(static async items =>
        {
            foreach (var kind in new[] { NotifyCollectionChangedAction.Add, NotifyCollectionChangedAction.Remove })
            {
                var args = new NotifyCollectionChangedEventArgs(kind, (IList)items);
                var changes = args.AsListChangedEventArgs().ToArray();
                await Assert.That(changes.Length).IsEqualTo(1);
                await Assert.That(changes[0].ListChangedType).IsEqualTo(ListChangedType.Reset);
                await Assert.That(changes[0].NewIndex).IsEqualTo(-1);
            }
        });

    /// <summary>A range move or replacement requires a single refresh of the subscriber's list.</summary>
    /// <returns>A task that checks both range actions and explicit resets.</returns>
    [Test]
    public Task RangeMovesAndReplacementsEmitOneReset() =>
        Gen.Select(Gen.Int.Array[2, 8], Gen.Int[0, 10]).SampleAsync(static async (items, index) =>
        {
            var replacement = items.Select(static item => ~item).ToArray();
            NotifyCollectionChangedEventArgs[] events =
            [
                new(NotifyCollectionChangedAction.Move, (IList)items, index + 1, index),
                new(NotifyCollectionChangedAction.Replace, (IList)replacement, items, index),
                new(NotifyCollectionChangedAction.Reset),
            ];

            foreach (var args in events)
            {
                var changes = args.AsListChangedEventArgs().ToArray();
                await Assert.That(changes.Length).IsEqualTo(1);
                await Assert.That(changes[0].ListChangedType).IsEqualTo(ListChangedType.Reset);
                await Assert.That(changes[0].NewIndex).IsEqualTo(-1);
            }

            var replace = new NotifyCollectionChangedEventArgs(
                NotifyCollectionChangedAction.Replace,
                newItem: replacement[0],
                oldItem: items[0],
                index: index);
            var singleReplacement = replace.AsListChangedEventArgs().Single();
            await Assert.That(singleReplacement.ListChangedType).IsEqualTo(ListChangedType.ItemChanged);
            await Assert.That(singleReplacement.NewIndex).IsEqualTo(index);

            var move = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Move, items[0], index + 1, index);
            var singleMove = move.AsListChangedEventArgs().Single();
            await Assert.That(singleMove.ListChangedType).IsEqualTo(ListChangedType.ItemMoved);
            await Assert.That(singleMove.OldIndex).IsEqualTo(index);
            await Assert.That(singleMove.NewIndex).IsEqualTo(index + 1);
        });
}

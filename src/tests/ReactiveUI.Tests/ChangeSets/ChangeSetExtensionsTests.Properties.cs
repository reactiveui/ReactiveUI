// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections;
using System.Collections.Specialized;
using CsCheck;

namespace ReactiveUI.Tests.ChangeSets;

/// <summary>Property-based tests for the change-set translation in <see cref="ChangeSetExtensions"/>.</summary>
public partial class ChangeSetExtensionsTests
{
    /// <summary>The largest generated item value.</summary>
    private const int MaxValue = 100;

    /// <summary>The largest generated initial collection size.</summary>
    private const int MaxInitialItems = 8;

    /// <summary>The largest generated number of operations in one scenario.</summary>
    private const int MaxOperations = 40;

    /// <summary>The largest generated index or value seed.</summary>
    private const int MaxSeed = 1000;

    /// <summary>The largest value used by the index-less scenarios, kept small so removes find matches.</summary>
    private const int MaxSmallValue = 5;

    /// <summary>The largest number of index-less operations in one scenario.</summary>
    private const int MaxIndexlessOperations = 30;

    /// <summary>Generates one mutation of an observable collection as a kind plus two index or value seeds.</summary>
    private static readonly Gen<(Operation Kind, int First, int Second)> OperationGen =
        Gen.Select(
            Gen.OneOf(Operation.Append, Operation.Insert, Operation.RemoveAt, Operation.SetAt, Operation.Move, Operation.Clear),
            Gen.Int[0, MaxSeed],
            Gen.Int[0, MaxSeed],
            static (kind, first, second) => (kind, first, second));

    /// <summary>Generates a starting collection together with a sequence of mutations to apply to it.</summary>
    private static readonly Gen<(int[] Initial, (Operation Kind, int First, int Second)[] Operations)> ScenarioGen =
        Gen.Select(Gen.Int[0, MaxValue].Array[0, MaxInitialItems], OperationGen.Array[0, MaxOperations]);

    /// <summary>The kinds of mutation applied to an observable collection.</summary>
    private enum Operation
    {
        /// <summary>Add an item at the end.</summary>
        Append = 0,

        /// <summary>Insert an item at an index.</summary>
        Insert = 1,

        /// <summary>Remove the item at an index.</summary>
        RemoveAt = 2,

        /// <summary>Replace the item at an index.</summary>
        SetAt = 3,

        /// <summary>Move an item to another index.</summary>
        Move = 4,

        /// <summary>Clear the collection.</summary>
        Clear = 5,
    }

    /// <summary>Range notifications replay to the same positions as the original collection mutations.</summary>
    /// <returns>A task that checks the replay after each range operation.</returns>
    [Test]
    public Task ReplayingRangeChangesReproducesSource() =>
        Gen.Select(Gen.Int[2, 12], Gen.Int.Array[2, 8], Gen.Int.Array[1, 8], Gen.Int[0, MaxSeed], Gen.Int[0, MaxSeed])
            .SampleAsync(static async (count, items, replacements, first, second) =>
            {
                var source = new ListSource([.. Enumerable.Range(0, count)]);
                var model = new List<int>();
                using var subscription = ChangeSetExtensions.ToReactiveChangeSet<ListSource, int>(source)
                    .Subscribe(batch =>
                    {
                        foreach (var change in batch)
                        {
                            Replay(model, change);
                        }
                    });
                var start = first % (count + 1);
                var destination = second % (count + 1);

                source.Items.InsertRange(start, items);
                source.Raise(new(NotifyCollectionChangedAction.Add, (IList)items, start));
                await Assert.That(model.SequenceEqual(source)).IsTrue();

                source.Items.RemoveRange(start, items.Length);
                source.Items.InsertRange(destination, items);
                source.Raise(new(NotifyCollectionChangedAction.Move, (IList)items, destination, start));
                await Assert.That(model.SequenceEqual(source)).IsTrue();

                source.Items.RemoveRange(destination, items.Length);
                source.Items.InsertRange(destination, replacements);
                source.Raise(new(NotifyCollectionChangedAction.Replace, (IList)replacements, items, destination));
                await Assert.That(model.SequenceEqual(source)).IsTrue();

                source.Items.RemoveRange(destination, replacements.Length);
                source.Raise(new(NotifyCollectionChangedAction.Remove, (IList)replacements, destination));
                await Assert.That(model.SequenceEqual(source)).IsTrue();
            });

    /// <summary>Replaying every emitted change set on a plain list must always reproduce the source collection.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ReplayingChangeSetsReproducesObservableCollection() =>
        ScenarioGen.SampleAsync(static async (initial, operations) =>
        {
            var collection = new ObservableCollection<int>(initial);
            var batches = new List<IReactiveChangeSet<int>>();
            using var subscription = collection.ToReactiveChangeSet().Subscribe(batches.Add);

            var model = new List<int>();
            ReplayAll(model, batches);
            await Assert.That(model.SequenceEqual(collection)).IsTrue();

            foreach (var (kind, first, second) in operations)
            {
                batches.Clear();
                var before = collection.ToList();
                Apply(collection, kind, first, second);

                if (kind == Operation.Clear)
                {
                    await Assert.That(batches.Count).IsEqualTo(before.Count == 0 ? 0 : 1);
                    if (before.Count > 0)
                    {
                        await Assert.That(batches[0].Removes).IsEqualTo(before.Count);
                        await Assert.That(batches[0].Adds).IsEqualTo(0);
                        await Assert.That(batches[0].Select(static change => change.Current).SequenceEqual(before)).IsTrue();
                    }

                    model.Clear();
                    continue;
                }

                ReplayAll(model, batches);
                await Assert.That(model.SequenceEqual(collection)).IsTrue();
            }
        });

    /// <summary>The Adds and Removes counters must equal the number of changes with that reason in every emitted set.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task EmittedCountersMatchTheChanges() =>
        ScenarioGen.SampleAsync(static async (initial, operations) =>
        {
            var collection = new ObservableCollection<int>(initial);
            var batches = new List<IReactiveChangeSet<int>>();
            using var subscription = collection.ToReactiveChangeSet().Subscribe(batches.Add);

            foreach (var (kind, first, second) in operations)
            {
                Apply(collection, kind, first, second);
            }

            foreach (var batch in batches)
            {
                var changes = batch.ToList();
                await Assert.That(batch.Count).IsEqualTo(changes.Count);
                await Assert.That(batch.Adds).IsEqualTo(changes.Count(static c => c.Reason == ReactiveChangeReason.Add));
                await Assert.That(batch.Removes).IsEqualTo(changes.Count(static c => c.Reason == ReactiveChangeReason.Remove));
            }
        });

    /// <summary>Index-less add and remove events must keep the change set in step with the source, appending and removing by value.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task IndexlessEventsAppendAndRemoveByValue() =>
        Gen.Select(Gen.Int[0, MaxSmallValue].Array[0, MaxInitialItems], Gen.Select(Gen.Bool, Gen.Int[0, MaxSmallValue]).Array[0, MaxIndexlessOperations])
            .SampleAsync(static async (initial, operations) =>
            {
                var source = new ListSource(initial);
                var batches = new List<IReactiveChangeSet<int>>();
                using var subscription = ChangeSetExtensions.ToReactiveChangeSet<ListSource, int>(source).Subscribe(batches.Add);
                var model = new List<int>();
                ReplayAll(model, batches);

                foreach (var (isAdd, value) in operations)
                {
                    batches.Clear();
                    if (isAdd)
                    {
                        source.Items.Add(value);
                        source.Raise(new(NotifyCollectionChangedAction.Add, value, -1));
                    }
                    else if (source.Items.Remove(value))
                    {
                        source.Raise(new(NotifyCollectionChangedAction.Remove, value, -1));
                    }

                    ReplayAll(model, batches);
                    await Assert.That(model.SequenceEqual(source.Items)).IsTrue();
                }
            });

    /// <summary>A reset must emit removes for the previous contents followed by adds for the new contents.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ResetEmitsRemovesOfOldContentsThenAddsOfNewContents() =>
        Gen.Select(Gen.Int[0, MaxValue].Array[0, MaxInitialItems], Gen.Int[0, MaxValue].Array[0, MaxInitialItems])
            .SampleAsync(static async (before, after) =>
            {
                var source = new ListSource(before);
                var batches = new List<IReactiveChangeSet<int>>();
                using var subscription = ChangeSetExtensions.ToReactiveChangeSet<ListSource, int>(source).Subscribe(batches.Add);
                batches.Clear();

                source.Items.Clear();
                source.Items.AddRange(after);
                source.Raise(new(NotifyCollectionChangedAction.Reset));

                if (before.Length + after.Length == 0)
                {
                    await Assert.That(batches.Count).IsEqualTo(0);
                    return;
                }

                var changes = batches[0].ToList();
                await Assert.That(changes.Count).IsEqualTo(before.Length + after.Length);
                await Assert.That(changes.Take(before.Length).Select(static c => c.Current).SequenceEqual(before)).IsTrue();
                await Assert.That(changes.Take(before.Length).All(static c => c.Reason == ReactiveChangeReason.Remove)).IsTrue();
                await Assert.That(changes.Skip(before.Length).Select(static c => c.Current).SequenceEqual(after)).IsTrue();
                await Assert.That(changes.Skip(before.Length).All(static c => c.Reason == ReactiveChangeReason.Add)).IsTrue();
            });

    /// <summary>Replace events with an unknown or out-of-range index and moves from an out-of-range index must leave the shadow in step with what the source reports.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task UnresolvableReplaceAndMoveEventsKeepTheShadowConsistent() =>
        Gen.Select(Gen.Int[0, MaxValue].Array[0, MaxInitialItems], Gen.Int[0, MaxValue], Gen.Int[0, MaxInitialItems])
            .SampleAsync(static async (initial, value, offset) =>
            {
                var source = new ListSource(initial);
                var batches = new List<IReactiveChangeSet<int>>();
                using var subscription = ChangeSetExtensions.ToReactiveChangeSet<ListSource, int>(source).Subscribe(batches.Add);
                batches.Clear();
                var count = initial.Length;

                // The old item is boxed so the (item, item) overload is chosen rather than (item, index).
                object oldItem = value + MaxSeed;

                // A replace without an index is reported with index -1 and does not touch the shadow.
                source.Raise(new(NotifyCollectionChangedAction.Replace, value, oldItem));
                await Assert.That(batches.Count).IsEqualTo(1);
                await Assert.That(batches[0][0].Reason).IsEqualTo(ReactiveChangeReason.Replace);
                await Assert.That(batches[0][0].CurrentIndex).IsEqualTo(-1);
                await Assert.That(batches[0][0].Previous).IsEqualTo(value + MaxSeed);

                // A replace past the end of the shadow is reported with the given index and does not touch the shadow.
                source.Raise(new(NotifyCollectionChangedAction.Replace, value, oldItem, count + offset));
                await Assert.That(batches[1][0].CurrentIndex).IsEqualTo(count + offset);

                // A move from beyond the end only inserts, so the shadow grows by one.
                source.Raise(new(NotifyCollectionChangedAction.Move, value, offset % (count + 1), count + offset));
                await Assert.That(batches[2][0].Reason).IsEqualTo(ReactiveChangeReason.Move);
                await Assert.That(batches[2][0].PreviousIndex).IsEqualTo(count + offset);

                // The shadow now holds one more item than the source, so a following append lands one slot later.
                source.Raise(new(NotifyCollectionChangedAction.Add, value, -1));
                await Assert.That(batches[3][0].CurrentIndex).IsEqualTo(count + 1);
            });

    /// <summary>After disposal no further change sets may be emitted.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DisposedSubscriptionEmitsNothing() =>
        ScenarioGen.SampleAsync(static async (initial, operations) =>
        {
            var collection = new ObservableCollection<int>(initial);
            var batches = new List<IReactiveChangeSet<int>>();
            var subscription = collection.ToReactiveChangeSet().Subscribe(batches.Add);
            subscription.Dispose();
            var afterSubscribe = batches.Count;

            foreach (var (kind, first, second) in operations)
            {
                Apply(collection, kind, first, second);
            }

            await Assert.That(batches.Count).IsEqualTo(afterSubscribe);
        });

    /// <summary>Applies a generated operation to the collection, clamping indexes into range.</summary>
    /// <param name="collection">The collection to mutate.</param>
    /// <param name="kind">The operation kind.</param>
    /// <param name="first">The first index or value seed.</param>
    /// <param name="second">The second index or value seed.</param>
    private static void Apply(ObservableCollection<int> collection, Operation kind, int first, int second)
    {
        var count = collection.Count;
        if (kind == Operation.Append)
        {
            collection.Add(first);
        }
        else if (kind == Operation.Insert)
        {
            collection.Insert(first % (count + 1), second);
        }
        else if (kind == Operation.Clear)
        {
            collection.Clear();
        }
        else if (count > 0)
        {
            ApplyIndexed(collection, kind, first % count, second, second % count);
        }
    }

    /// <summary>Applies an operation that needs a valid index into a non-empty collection.</summary>
    /// <param name="collection">The collection to mutate.</param>
    /// <param name="kind">The operation kind.</param>
    /// <param name="index">The index in range.</param>
    /// <param name="value">The value to store.</param>
    /// <param name="otherIndex">A second index in range.</param>
    private static void ApplyIndexed(ObservableCollection<int> collection, Operation kind, int index, int value, int otherIndex)
    {
        if (kind == Operation.RemoveAt)
        {
            collection.RemoveAt(index);
        }
        else if (kind == Operation.SetAt)
        {
            collection[index] = value;
        }
        else
        {
            collection.Move(index, otherIndex);
        }
    }

    /// <summary>Replays every change in each batch onto the model list.</summary>
    /// <param name="model">The list to update.</param>
    /// <param name="batches">The emitted change sets.</param>
    private static void ReplayAll(List<int> model, List<IReactiveChangeSet<int>> batches)
    {
        foreach (var batch in batches)
        {
            foreach (var change in batch)
            {
                Replay(model, change);
            }
        }
    }

    /// <summary>Replays one change onto the model list.</summary>
    /// <param name="model">The list to update.</param>
    /// <param name="change">The change to apply.</param>
    private static void Replay(List<int> model, ReactiveChange<int> change)
    {
        if (change.Reason == ReactiveChangeReason.Add)
        {
            model.Insert(change.CurrentIndex, change.Current);
        }
        else if (change.Reason == ReactiveChangeReason.Remove)
        {
            if (change.CurrentIndex < 0)
            {
                _ = model.Remove(change.Current);
            }
            else
            {
                model.RemoveAt(change.CurrentIndex);
            }
        }
        else if (change.Reason == ReactiveChangeReason.Replace)
        {
            model[change.CurrentIndex] = change.Current;
        }
        else if (change.Reason == ReactiveChangeReason.Move)
        {
            model.RemoveAt(change.PreviousIndex);
            model.Insert(change.CurrentIndex, change.Current);
        }
    }

    /// <summary>A notifying list whose events are raised manually.</summary>
    private sealed class ListSource : INotifyCollectionChanged, IEnumerable<int>
    {
        /// <summary>Initializes a new instance of the <see cref="ListSource"/> class.</summary>
        /// <param name="items">The initial items.</param>
        public ListSource(int[] items) => Items = [.. items];

        /// <inheritdoc/>
        public event NotifyCollectionChangedEventHandler? CollectionChanged;

        /// <summary>Gets the backing items.</summary>
        public List<int> Items { get; }

        /// <summary>Raises the <see cref="CollectionChanged"/> event with the supplied arguments.</summary>
        /// <param name="e">The collection-changed event arguments.</param>
        public void Raise(NotifyCollectionChangedEventArgs e) => CollectionChanged?.Invoke(this, e);

        /// <inheritdoc/>
        public IEnumerator<int> GetEnumerator() => Items.GetEnumerator();

        /// <inheritdoc/>
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

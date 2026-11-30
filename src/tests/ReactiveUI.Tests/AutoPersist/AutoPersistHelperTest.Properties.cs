// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.ReactiveObjects.Mocks;
using ReactiveUI.Tests.Utilities;
using ReactiveUI.Tests.Utilities.Schedulers;
using TUnit.Core.Executors;

namespace ReactiveUI.Tests.AutoPersist;

/// <summary>Property-based tests for the debounce driver and collection tracking of <see cref="AutoPersistHelperMixins" />.</summary>
public partial class AutoPersistHelperTest
{
    /// <summary>The event that changes a persistable property.</summary>
    private const int EventPersistable = 0;

    /// <summary>The event that changes a property that is not persisted.</summary>
    private const int EventNotPersistable = 1;

    /// <summary>The event that sends the manual save signal.</summary>
    private const int EventManual = 2;

    /// <summary>The collection operation that adds an item.</summary>
    private const int OpAdd = 0;

    /// <summary>The collection operation that inserts an item.</summary>
    private const int OpInsert = 1;

    /// <summary>The collection operation that removes the first occurrence of an item.</summary>
    private const int OpRemove = 2;

    /// <summary>The collection operation that replaces an item by index.</summary>
    private const int OpReplace = 3;

    /// <summary>The collection operation that moves an item.</summary>
    private const int OpMove = 4;

    /// <summary>The collection operation that clears the collection.</summary>
    private const int OpClear = 5;

    /// <summary>The debounce interval in milliseconds; not a multiple of the event spacing so no event lands on a deadline.</summary>
    private const int DebounceMilliseconds = 105;

    /// <summary>Enough time, in milliseconds, for every pending save to run.</summary>
    private const int FlushMilliseconds = DebounceMilliseconds * 2;

    /// <summary>The unit of spacing between events, in milliseconds.</summary>
    private const int SpacingMilliseconds = 10;

    /// <summary>The longest generated event script.</summary>
    private const int MaxEvents = 25;

    /// <summary>The number of fixtures a collection script draws from.</summary>
    private const int PoolSize = 3;

    /// <summary>The longest generated collection script.</summary>
    private const int MaxCollectionOps = 25;

    /// <summary>The longest gap between events, in spacing units.</summary>
    private const int MaxGapUnits = 25;

    /// <summary>A random script of (kind, gap in spacing units) events and an index at which the handle is disposed.</summary>
    private static readonly Gen<(List<(int Kind, int Gap)> Events, int DisposeAt)> EventScriptGen =
        Gen.Select(
            Gen.Select(Gen.Int[EventPersistable, EventManual], Gen.Int[1, MaxGapUnits], static (kind, gap) => (kind, gap)).List[1, MaxEvents],
            Gen.Int[0, MaxEvents],
            static (events, disposeAt) => (events, disposeAt));

    /// <summary>A random script of (operation, item, position) collection steps.</summary>
    private static readonly Gen<List<(int Op, int Item, int Position)>> CollectionScriptGen =
        Gen.Select(Gen.Int[OpAdd, OpClear], Gen.Int[0, PoolSize - 1], Gen.Int[0, MaxCollectionOps], static (op, item, position) => (op, item, position))
            .List[0, MaxCollectionOps];

    /// <summary>Saves must run exactly one interval after the last trigger of each quiet period, and never for non-persistable changes.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous unit test.</returns>
    [Test]
    [TestExecutor<WithVirtualTimeSchedulerExecutor>]
    public Task AutoPersist_RandomEvents_SavesFollowTheDebounceModel() =>
        EventScriptGen.SampleSerialAsync(static async input =>
        {
            var scheduler = TestContext.Current.GetVirtualTimeScheduler();
            var fixture = new TestFixture();
            var manual = new Signal<int>();
            var saves = new List<long>();
            using var handle = fixture.AutoPersist(
                _ => RecordSave(scheduler, saves),
                manual,
                AutoPersistHelperMixins.CreateMetadata<TestFixture>(),
                TimeSpan.FromMilliseconds(DebounceMilliseconds));
            scheduler.AdvanceBy(TimeSpan.FromMilliseconds(1));
            var origin = scheduler.Now;

            var triggerTimes = new List<long>();
            var elapsed = 0L;
            var counter = 0;
            foreach (var (kind, gap) in input.Events)
            {
                elapsed += gap * SpacingMilliseconds;
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(gap * SpacingMilliseconds));
                counter++;
                if (kind == EventNotPersistable)
                {
                    fixture.NotSerialized = counter.ToString();
                    continue;
                }

                if (kind == EventPersistable)
                {
                    fixture.IsNotNullString = counter.ToString();
                }
                else
                {
                    manual.OnNext(counter);
                }

                triggerTimes.Add(elapsed);
            }

            scheduler.AdvanceBy(TimeSpan.FromMilliseconds(FlushMilliseconds));

            var expected = ExpectedSaveTimes(triggerTimes, long.MaxValue);
            await Assert.That(saves.Select(time => time - origin.UtcTicks).SequenceEqual(expected.Select(static time => time * TimeSpan.TicksPerMillisecond))).IsTrue();
        });

    /// <summary>Disposing the handle at any moment must cancel pending saves and stop all later ones.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous unit test.</returns>
    [Test]
    [TestExecutor<WithVirtualTimeSchedulerExecutor>]
    public Task AutoPersist_DisposedMidScript_NeverSavesAfterwards() =>
        EventScriptGen.SampleSerialAsync(static async input =>
        {
            var scheduler = TestContext.Current.GetVirtualTimeScheduler();
            var fixture = new TestFixture();
            var saves = new List<long>();
            var handle = fixture.AutoPersist(
                _ => RecordSave(scheduler, saves),
                AutoPersistHelperMixins.CreateMetadata<TestFixture>(),
                TimeSpan.FromMilliseconds(DebounceMilliseconds));
            scheduler.AdvanceBy(TimeSpan.FromMilliseconds(1));
            var origin = scheduler.Now;

            var triggerTimes = new List<long>();
            var elapsed = 0L;
            var disposedAt = long.MaxValue;
            for (var index = 0; index < input.Events.Count; index++)
            {
                var (kind, gap) = input.Events[index];
                elapsed += gap * SpacingMilliseconds;
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(gap * SpacingMilliseconds));
                if (index == input.DisposeAt)
                {
                    handle.Dispose();
                    disposedAt = elapsed;
                }

                if (kind != EventPersistable)
                {
                    continue;
                }

                fixture.IsNotNullString = index.ToString();
                if (disposedAt == long.MaxValue)
                {
                    triggerTimes.Add(elapsed);
                }
            }

            if (disposedAt == long.MaxValue)
            {
                disposedAt = elapsed;
            }

            handle.Dispose();
            scheduler.AdvanceBy(TimeSpan.FromMilliseconds(FlushMilliseconds));

            var expected = ExpectedSaveTimes(triggerTimes, disposedAt);
            await Assert.That(saves.Select(time => time - origin.UtcTicks).SequenceEqual(expected.Select(static time => time * TimeSpan.TicksPerMillisecond))).IsTrue();
        });

    /// <summary>ActOnEveryObject must keep added minus removed equal to the collection contents, and remove everything on dispose.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous unit test.</returns>
    [Test]
    public Task ActOnEveryObject_RandomCollectionOperations_NetAddedEqualsContents() =>
        CollectionScriptGen.SampleSerialAsync(static async script =>
        {
            var pool = CreatePool();
            var collection = new ObservableCollection<TestFixture>();
            var net = new Dictionary<TestFixture, int>();
            var subscription = collection.ActOnEveryObject(
                item => net[item] = net.GetValueOrDefault(item) + 1,
                item => net[item] = net.GetValueOrDefault(item) - 1);

            foreach (var (op, item, position) in script)
            {
                Apply(collection, pool, op, item, position);
                foreach (var fixture in pool)
                {
                    await Assert.That(net.GetValueOrDefault(fixture)).IsEqualTo(collection.Count(entry => ReferenceEquals(entry, fixture)));
                }
            }

            subscription.Dispose();
            await Assert.That(net.Values.All(static count => count == 0)).IsTrue();
        });

    /// <summary>Every fixture present in the collection, however many times, must persist exactly once; absent fixtures must not persist.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous unit test.</returns>
    [Test]
    [TestExecutor<WithVirtualTimeSchedulerExecutor>]
    public Task AutoPersistCollection_DuplicatesAndRemovals_PersistExactlyTheMembers() =>
        CollectionScriptGen.SampleSerialAsync(static async script =>
        {
            var scheduler = TestContext.Current.GetVirtualTimeScheduler();
            var pool = CreatePool();
            var collection = new ObservableCollection<TestFixture>();
            var saves = new List<TestFixture>();
            using var handle = collection.AutoPersistCollection(
                item =>
                {
                    saves.Add(item);
                    return ImmutableReturnRxVoidSignal.Instance;
                },
                AutoPersistHelperMixins.CreateMetadata<TestFixture>(),
                TimeSpan.FromMilliseconds(DebounceMilliseconds));

            foreach (var (op, item, position) in script)
            {
                Apply(collection, pool, op, item, position);
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(1));
            }

            for (var index = 0; index < pool.Length; index++)
            {
                saves.Clear();
                pool[index].IsNotNullString = $"changed {index}";
                scheduler.AdvanceBy(TimeSpan.FromMilliseconds(FlushMilliseconds));
                var expected = collection.Contains(pool[index]) ? 1 : 0;
                await Assert.That(saves.Count(save => ReferenceEquals(save, pool[index]))).IsEqualTo(expected);
            }
        });

    /// <summary>Creates the fixtures a collection script draws from.</summary>
    /// <returns>The fixtures.</returns>
    private static TestFixture[] CreatePool() => [.. Enumerable.Range(0, PoolSize).Select(static _ => new TestFixture())];

    /// <summary>Records the virtual time of a save.</summary>
    /// <param name="scheduler">The scheduler providing the time.</param>
    /// <param name="saves">Receives the time in ticks.</param>
    /// <returns>An observable that completes the save.</returns>
    private static ImmutableReturnRxVoidSignal RecordSave(VirtualTimeScheduler scheduler, List<long> saves)
    {
        saves.Add(scheduler.Now.UtcTicks);
        return ImmutableReturnRxVoidSignal.Instance;
    }

    /// <summary>Computes when saves must run for triggers at the given times.</summary>
    /// <param name="triggerTimes">The trigger times in milliseconds, ascending.</param>
    /// <param name="cutoff">The time after which nothing may run.</param>
    /// <returns>The save times in milliseconds.</returns>
    private static List<long> ExpectedSaveTimes(List<long> triggerTimes, long cutoff)
    {
        var expected = new List<long>();
        for (var index = 0; index < triggerTimes.Count; index++)
        {
            var due = triggerTimes[index] + DebounceMilliseconds;
            var next = index + 1 < triggerTimes.Count ? triggerTimes[index + 1] : long.MaxValue;
            if (next > due && due < cutoff)
            {
                expected.Add(due);
            }
        }

        return expected;
    }

    /// <summary>Applies one random operation to a collection when it is valid for its contents.</summary>
    /// <param name="collection">The collection.</param>
    /// <param name="pool">The fixtures to draw from.</param>
    /// <param name="op">The operation.</param>
    /// <param name="item">The pool index of the fixture involved.</param>
    /// <param name="position">A position selector.</param>
    private static void Apply(ObservableCollection<TestFixture> collection, TestFixture[] pool, int op, int item, int position)
    {
        var fixture = pool[item];
        switch (op)
        {
            case OpAdd:
            {
                collection.Add(fixture);
                break;
            }

            case OpInsert:
            {
                collection.Insert(position % (collection.Count + 1), fixture);
                break;
            }

            case OpRemove:
            {
                _ = collection.Remove(fixture);
                break;
            }

            case OpReplace when collection.Count > 0:
            {
                collection[position % collection.Count] = fixture;
                break;
            }

            case OpMove when collection.Count > 0:
            {
                collection.Move(position % collection.Count, item % collection.Count);
                break;
            }

            case OpClear:
            {
                collection.Clear();
                break;
            }
        }
    }
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.ReactiveObjects;

/// <summary>Property-based tests for <see cref="ReactiveRecord" /> equality and copy behaviour.</summary>
public partial class ReactiveRecordTests
{
    /// <summary>The longest generated list of edits.</summary>
    private const int MaxEdits = 20;

    /// <summary>The span of generated values.</summary>
    private const int ValueSpan = 4;

    /// <summary>Pairs of member values, small so equal pairs are common.</summary>
    private static readonly Gen<(int Age, string Name)> MembersGen =
        Gen.Select(Gen.Int[0, ValueSpan - 1], Gen.Int[0, ValueSpan - 1], static (age, name) => (age, $"name{name}"));

    /// <summary>Equality must be reflexive, symmetric, consistent with the hash code and operators, and independent of notification state.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task EqualityFollowsMembersAndIgnoresNotificationState() =>
        Gen.Select(MembersGen, MembersGen).SampleAsync(static async (left, right) =>
        {
            var first = new SampleRecord { Age = left.Age, Name = left.Name };
            var second = new SampleRecord { Age = right.Age, Name = right.Name };
            var expected = left == right;

            await CheckEquality(first, second, expected);

            first.PropertyChanged += static (_, _) => { };
            _ = first.Changed.Subscribe(static _ => { });
            using var suppress = first.SuppressChangeNotifications();
            using var delay = first.DelayChangeNotifications();

            await CheckEquality(first, second, expected);
        });

    /// <summary>A copy made with 'with' must raise its own notifications and never the original's, and the reverse.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task CopiesKeepNotificationsIsolatedFromTheOriginal() =>
        Gen.Select(Gen.Bool, Gen.Int[0, ValueSpan - 1].List[1, MaxEdits], static (subscribeOriginalFirst, ages) => (subscribeOriginalFirst, ages))
            .SampleAsync(static async input =>
            {
                var original = new SampleRecord();
                var originalEvents = new List<object>();
                var originalChanged = new List<string>();
                if (input.subscribeOriginalFirst)
                {
                    original.PropertyChanged += (sender, _) => originalEvents.Add(sender!);
                    _ = original.Changed.Subscribe(args => originalChanged.Add(args.PropertyName!));
                }

                var copy = original with { Name = "copy" };
                var copyEvents = new List<object>();
                var copyChanged = new List<string>();
                copy.PropertyChanged += (sender, _) => copyEvents.Add(sender!);
                _ = copy.Changed.Subscribe(args => copyChanged.Add(args.PropertyName!));
                originalEvents.Clear();
                originalChanged.Clear();

                var changes = 0;
                var previous = 0;
                foreach (var age in input.ages)
                {
                    copy.UpdateAge(age);
                    if (age != previous)
                    {
                        changes++;
                    }

                    previous = age;
                }

                await Assert.That(copyEvents.Count).IsEqualTo(changes);
                await Assert.That(copyEvents.TrueForAll(sender => ReferenceEquals(sender, copy))).IsTrue();
                await Assert.That(copyChanged.Count).IsEqualTo(changes);
                await Assert.That(originalEvents).IsEmpty();
                await Assert.That(originalChanged).IsEmpty();

                original.UpdateAge(input.ages[0] + 1);
                await Assert.That(copyEvents.Count).IsEqualTo(changes);
                await Assert.That(copyChanged.Count).IsEqualTo(changes);
            });

    /// <summary>Asserts every part of the equality contract for a pair of records.</summary>
    /// <param name="first">The first record.</param>
    /// <param name="second">The second record.</param>
    /// <param name="expected">Whether the members are equal.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    private static async Task CheckEquality(SampleRecord first, SampleRecord second, bool expected)
    {
        await Assert.That(first.Equals(first)).IsTrue();
        await Assert.That(first.Equals(second)).IsEqualTo(expected);
        await Assert.That(second.Equals(first)).IsEqualTo(expected);
        await Assert.That(first == second).IsEqualTo(expected);
        await Assert.That(first != second).IsEqualTo(!expected);
        if (expected)
        {
            await Assert.That(first.GetHashCode()).IsEqualTo(second.GetHashCode());
        }
    }

    /// <summary>A record with two notifying members.</summary>
    private sealed record SampleRecord : ReactiveRecord
    {
        /// <summary>Backing field for <see cref="Age" />.</summary>
        private int _age;

        /// <summary>Gets the age.</summary>
        public int Age
        {
            get => _age;
            init => _age = value;
        }

        /// <summary>Gets the name.</summary>
        public string? Name { get; init; }

        /// <summary>Changes the age and raises notifications when it differs.</summary>
        /// <param name="value">The new age.</param>
        public void UpdateAge(int value) => this.RaiseAndSetIfChanged(ref _age, value, nameof(Age));
    }
}

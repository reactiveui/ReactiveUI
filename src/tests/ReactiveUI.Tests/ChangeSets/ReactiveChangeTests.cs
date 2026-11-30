// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.ChangeSets;

/// <summary>Property-based tests for the value semantics of <see cref="ReactiveChange{T}"/> and <see cref="ReactiveChangeSet{T}"/>.</summary>
public class ReactiveChangeTests
{
    /// <summary>Generates changes with small ranges so equal and unequal pairs both occur often.</summary>
    private static readonly Gen<ReactiveChange<string>> ChangeGen = Gen.Select(
        Gen.OneOf(ReactiveChangeReason.Add, ReactiveChangeReason.Remove, ReactiveChangeReason.Replace, ReactiveChangeReason.Move),
        Gen.OneOf("a", "b"),
        Gen.OneOf("a", "b", null),
        Gen.Int[-1, 2],
        Gen.Int[-1, 2],
        static (reason, current, previous, currentIndex, previousIndex) => new ReactiveChange<string>(reason, current, previous, currentIndex, previousIndex));

    /// <summary>Equality must be reflexive, symmetric, consistent across every entry point, and agree with the hash code.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task EqualityIsConsistentWithHashCodeAndOperators() =>
        Gen.Select(ChangeGen, ChangeGen).SampleAsync(static async (left, right) =>
        {
            var equal = left.Equals(right);
            await Assert.That(right.Equals(left)).IsEqualTo(equal);
            await Assert.That(left == right).IsEqualTo(equal);
            await Assert.That(left != right).IsEqualTo(!equal);
            await Assert.That(left.Equals((object)right)).IsEqualTo(equal);
            await Assert.That(left.Equals(left)).IsTrue();

            if (equal)
            {
                await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
            }

            var copy = new ReactiveChange<string>(left.Reason, left.Current, left.Previous, left.CurrentIndex, left.PreviousIndex);
            await Assert.That(copy.Equals(left)).IsTrue();
            await Assert.That(copy.GetHashCode()).IsEqualTo(left.GetHashCode());

            await Assert.That(left.Equals("not a change")).IsFalse();
            await Assert.That(left.Equals(null)).IsFalse();
        });

    /// <summary>Changing any single member of a change must make it unequal to the original.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ChangingAnyMemberBreaksEquality() =>
        ChangeGen.SampleAsync(static async change =>
        {
            var otherReason = change.Reason == ReactiveChangeReason.Add ? ReactiveChangeReason.Remove : ReactiveChangeReason.Add;
            await Assert.That(change.Equals(new(otherReason, change.Current, change.Previous, change.CurrentIndex, change.PreviousIndex))).IsFalse();
            await Assert.That(change.Equals(new(change.Reason, $"{change.Current}x", change.Previous, change.CurrentIndex, change.PreviousIndex))).IsFalse();
            await Assert.That(change.Equals(new(change.Reason, change.Current, change.Previous is null ? "x" : null, change.CurrentIndex, change.PreviousIndex))).IsFalse();
            await Assert.That(change.Equals(new(change.Reason, change.Current, change.Previous, change.CurrentIndex + 1, change.PreviousIndex))).IsFalse();
            await Assert.That(change.Equals(new(change.Reason, change.Current, change.Previous, change.CurrentIndex, change.PreviousIndex + 1))).IsFalse();
        });

    /// <summary>A change set must expose its changes in order and count adds and removes exactly.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ChangeSetCountsAndEnumeratesItsChanges() =>
        ChangeGen.List[0, 20].SampleAsync(static async changes =>
        {
            var set = new ReactiveChangeSet<string>(changes);
            await Assert.That(set.Count).IsEqualTo(changes.Count);
            await Assert.That(set.Adds).IsEqualTo(changes.Count(static c => c.Reason == ReactiveChangeReason.Add));
            await Assert.That(set.Removes).IsEqualTo(changes.Count(static c => c.Reason == ReactiveChangeReason.Remove));

            IEnumerable<ReactiveChange<string>> typed = set;
            System.Collections.IEnumerable untyped = set;
            await Assert.That(typed.SequenceEqual(changes)).IsTrue();

            var index = 0;
            foreach (var item in untyped)
            {
                await Assert.That(item).IsEqualTo(changes[index]);
                index++;
            }

            await Assert.That(index).IsEqualTo(changes.Count);
            for (var i = 0; i < changes.Count; i++)
            {
                await Assert.That(set[i]).IsEqualTo(changes[i]);
            }
        });

    /// <summary>A null change list must be refused.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public async Task ChangeSetRejectsNullList()
    {
        await Assert.That(static () => new ReactiveChangeSet<string>(null!)).Throws<ArgumentNullException>();
        await Assert.That(static () => new ReactiveChangeSet<string>([])).ThrowsNothing();
    }
}

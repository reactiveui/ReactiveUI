// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Comparers;

/// <summary>Property-based tests for <see cref="OrderedComparer{T}" /> and the comparer chaining extensions.</summary>
public partial class OrderedComparerTests
{
    /// <summary>Small value ranges force plenty of ties so the chained keys are exercised.</summary>
    private static readonly Gen<(int First, int Second)> PairGen = Gen.Select(Gen.Int[-4, 4], Gen.Int[-4, 4], static (first, second) => (first, second));

    /// <summary>Lists of pairs used as sort input.</summary>
    private static readonly Gen<(int First, int Second)[]> PairsGen = PairGen.Array[0, 30];

    /// <summary>Descending comparers reverse the sign even when the key comparer returns the minimum integer.</summary>
    /// <returns>A task that checks both comparison directions.</returns>
    [Test]
    public Task DescendingReversesExtremeComparerResults() =>
        Gen.Int[1, int.MaxValue].SampleAsync(static async key =>
        {
            var extreme = Comparer<int>.Create(static (left, right) =>
            {
                if (left == right)
                {
                    return 0;
                }

                return left < right ? int.MinValue : int.MaxValue;
            });
            var primary = OrderedComparer<int>.OrderBy(static _ => 0);
            var chained = primary.ThenByDescending(static value => value, extreme);
            var ordered = OrderedComparer<int>.OrderByDescending(static value => value, extreme);

            await Assert.That(chained.Compare(0, key)).IsGreaterThan(0);
            await Assert.That(chained.Compare(key, 0)).IsLessThan(0);
            await Assert.That(ordered.Compare(0, key)).IsGreaterThan(0);
            await Assert.That(ordered.Compare(key, 0)).IsLessThan(0);
        });

    /// <summary>A chain of ascending and descending keys orders the same triples as a lexicographic comparison.</summary>
    /// <returns>A task that checks the comparison of all pairs in a generated triple.</returns>
    [Test]
    public Task ChainedOrderIsTransitive() =>
        Gen.Select(PairGen, PairGen, PairGen).SampleAsync(static async (first, second, third) =>
        {
            var ordered = new[] { first, second, third }.OrderBy(static pair => pair.First).ThenByDescending(static pair => pair.Second).ToArray();
            var comparer = OrderedComparer<(int First, int Second)>.OrderBy(static pair => pair.First).ThenByDescending(static pair => pair.Second);

            await Assert.That(comparer.Compare(ordered[0], ordered[1])).IsLessThanOrEqualTo(0);
            await Assert.That(comparer.Compare(ordered[1], ordered[2])).IsLessThanOrEqualTo(0);
            await Assert.That(comparer.Compare(ordered[0], ordered[2])).IsLessThanOrEqualTo(0);
        });

    /// <summary>Sorting with a chained comparer must match the equivalent LINQ ordering.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ChainedAscendingOrderMatchesLinqOrdering() =>
        PairsGen.SampleAsync(static async items =>
        {
            var comparer = OrderedComparer<(int First, int Second)>.OrderBy(static x => x.First).ThenBy(static x => x.Second);
            var sorted = items.ToList();
            sorted.Sort(comparer);

            var expected = items.OrderBy(static x => x.First).ThenBy(static x => x.Second).ToList();
            await Assert.That(sorted.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Descending keys must match the equivalent LINQ descending ordering, including the mixed forms.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ChainedDescendingOrderMatchesLinqOrdering() =>
        PairsGen.SampleAsync(static async items =>
        {
            var comparer = OrderedComparer<(int First, int Second)>.OrderByDescending(static x => x.First).ThenByDescending(static x => x.Second);
            var sorted = items.ToList();
            sorted.Sort(comparer);
            await Assert.That(sorted.SequenceEqual(items.OrderByDescending(static x => x.First).ThenByDescending(static x => x.Second))).IsTrue();

            var mixed = OrderedComparer<(int First, int Second)>.OrderBy(static x => x.First).ThenByDescending(static x => x.Second);
            var mixedSorted = items.ToList();
            mixedSorted.Sort(mixed);
            await Assert.That(mixedSorted.SequenceEqual(items.OrderBy(static x => x.First).ThenByDescending(static x => x.Second))).IsTrue();
        });

    /// <summary>Comparing a pair in either order must give opposite signs, and comparing a value to itself gives zero.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task CompareIsAntisymmetricAndReflexive() =>
        Gen.Select(PairGen, PairGen).SampleAsync(static async (left, right) =>
        {
            var comparer = OrderedComparer<(int First, int Second)>.OrderBy(static x => x.First).ThenByDescending(static x => x.Second);
            await Assert.That(Math.Sign(comparer.Compare(left, right))).IsEqualTo(-Math.Sign(comparer.Compare(right, left)));
            await Assert.That(comparer.Compare(left, left)).IsEqualTo(0);
        });

    /// <summary>A descending comparer must be the exact reverse of the ascending comparer.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DescendingIsTheNegationOfAscending() =>
        Gen.Select(PairGen, PairGen).SampleAsync(static async (left, right) =>
        {
            var ascending = OrderedComparer<(int First, int Second)>.OrderBy(static x => x.First);
            var descending = OrderedComparer<(int First, int Second)>.OrderByDescending(static x => x.First);
            await Assert.That(Math.Sign(descending.Compare(left, right))).IsEqualTo(-Math.Sign(ascending.Compare(left, right)));
        });

    /// <summary>The chained key must only decide the order when every earlier key ties.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ChainedKeyOnlyBreaksTies() =>
        Gen.Select(PairGen, PairGen).SampleAsync(static async (left, right) =>
        {
            var primary = OrderedComparer<(int First, int Second)>.OrderBy(static x => x.First);
            var chained = primary.ThenBy(static x => x.Second);
            var primaryResult = primary.Compare(left, right);
            var chainedResult = chained.Compare(left, right);

            if (primaryResult != 0)
            {
                await Assert.That(chainedResult).IsEqualTo(primaryResult);
            }
            else
            {
                await Assert.That(Math.Sign(chainedResult)).IsEqualTo(left.Second.CompareTo(right.Second));
            }
        });

    /// <summary>Custom key comparers must be honoured by every builder, and the builder must agree with the static factory.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task BuilderMatchesStaticFactoryWithCustomComparers() =>
        Gen.String[0, 4].Array[0, 20].SampleAsync(static async items =>
        {
            var builder = OrderedComparer.For<string>();
            var viaBuilder = builder.OrderBy(static x => x, StringComparer.OrdinalIgnoreCase).ThenBy(static x => x, StringComparer.Ordinal);
            var viaStatic = OrderedComparer<string>.OrderBy(static x => x, StringComparer.OrdinalIgnoreCase).ThenBy(static x => x, StringComparer.Ordinal);

            var first = items.ToList();
            first.Sort(viaBuilder);
            var second = items.ToList();
            second.Sort(viaStatic);
            await Assert.That(first.SequenceEqual(second)).IsTrue();

            var descendingBuilder = builder.OrderByDescending(static x => x.Length).ThenByDescending(static x => x, StringComparer.Ordinal);
            var descendingStatic = OrderedComparer<string>.OrderByDescending(static x => x.Length).ThenByDescending(static x => x, StringComparer.Ordinal);
            var third = items.ToList();
            third.Sort(descendingBuilder);
            var fourth = items.ToList();
            fourth.Sort(descendingStatic);
            await Assert.That(third.SequenceEqual(fourth)).IsTrue();

            var viaDefaults = builder.OrderBy(static x => x.Length).ThenBy(static x => x, StringComparer.Ordinal);
            var fifth = items.ToList();
            fifth.Sort(viaDefaults);
            await Assert.That(fifth.SequenceEqual(items.OrderBy(static x => x.Length).ThenBy(static x => x, StringComparer.Ordinal))).IsTrue();

            var viaEnumerable = OrderedComparer.For(items).OrderByDescending(static x => x, StringComparer.Ordinal);
            var sixth = items.ToList();
            sixth.Sort(viaEnumerable);
            await Assert.That(sixth.SequenceEqual(items.OrderDescending(StringComparer.Ordinal))).IsTrue();

            var viaDefaultDescending = builder.OrderByDescending(static x => x.Length);
            var seventh = items.ToList();
            seventh.Sort(viaDefaultDescending);
            await Assert.That(seventh.Select(static x => x.Length).SequenceEqual(items.Select(static x => x.Length).OrderDescending())).IsTrue();
        });

    /// <summary>Two null items always compare as equal, whatever the parent comparer says.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task NullPairsCompareAsEqual() =>
        Gen.Int[0, 3].SampleAsync(static async depth =>
        {
            var comparer = OrderedComparer<string>.OrderBy(static x => x.Length);
            for (var i = 0; i < depth; i++)
            {
                comparer = comparer.ThenBy(static x => x, StringComparer.Ordinal);
            }

            await Assert.That(comparer.Compare(null!, null!)).IsEqualTo(0);
        });
}

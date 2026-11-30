// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;
using ErrorSequence = System.Collections.IEnumerable;

namespace ReactiveUI.Tests.ReactiveProperties;

/// <summary>Property-based tests for the value stream and validation aggregation of <see cref="ReactiveProperty{T}" />.</summary>
public class ReactivePropertyTests
{
    /// <summary>The step that assigns the value.</summary>
    private const int StepSet = 0;

    /// <summary>The step that refreshes the value.</summary>
    private const int StepRefresh = 1;

    /// <summary>The span of generated values; small so duplicates are common.</summary>
    private const int ValueSpan = 3;

    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 30;

    /// <summary>The most validators combined.</summary>
    private const int MaxValidators = 4;

    /// <summary>The error shape that is null.</summary>
    private const int ShapeNull = 0;

    /// <summary>The error shape that is a single string.</summary>
    private const int ShapeString = 1;

    /// <summary>The error shape that mixes strings, numbers and null.</summary>
    private const int ShapeMixed = 2;

    /// <summary>The error shape that is an empty collection.</summary>
    private const int ShapeEmpty = 3;

    /// <summary>A number used inside a mixed error shape.</summary>
    private const int NumberA = 7;

    /// <summary>A number used inside the numbers-only error shape.</summary>
    private const int NumberB = 1;

    /// <summary>A second number used inside the numbers-only error shape.</summary>
    private const int NumberC = 2;

    /// <summary>The number of error shapes a validator may report.</summary>
    private const int ShapeCount = 5;

    /// <summary>A random configuration with a script of value assignments and refreshes.</summary>
    private static readonly Gen<(int Initial, bool Skip, bool AllowDuplicates, List<(int Step, int Value)> Script)> ValueScriptGen =
        Gen.Select(
            Gen.Int[0, ValueSpan - 1],
            Gen.Bool,
            Gen.Bool,
            Gen.Select(Gen.Int[StepSet, StepRefresh], Gen.Int[0, ValueSpan - 1], static (step, value) => (step, value)).List[0, MaxSteps],
            static (initial, skip, allow, script) => (initial, skip, allow, script));

    /// <summary>Every subscriber must see exactly the values the skip, distinct and refresh rules allow, and late subscribers get the latest.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ValueStreamMatchesTheSkipDistinctAndRefreshModel() =>
        ValueScriptGen.SampleAsync(static async input =>
        {
            using var property = new ReactiveProperty<int>(input.Initial, Sequencer.Immediate, input.Skip, input.AllowDuplicates);
            var observer = new RecordingObserver<int>();
            using var subscription = property.Subscribe(observer);
            var forwarded = new List<int>();
            var current = input.Initial;

            if (!input.Skip)
            {
                forwarded.Add(input.Initial);
            }

            foreach (var (step, value) in input.Script)
            {
                if (step == StepSet)
                {
                    property.Value = value;
                    if (value == current)
                    {
                        if (input.AllowDuplicates)
                        {
                            forwarded.Add(current);
                        }

                        continue;
                    }

                    current = value;
                    PassGate(forwarded, current, !input.AllowDuplicates);
                    continue;
                }

                property.Refresh();
                PassGate(forwarded, current, !input.AllowDuplicates);
                forwarded.Add(current);
            }

            await Assert.That(observer.Values.SequenceEqual(forwarded)).IsTrue();

            var late = new RecordingObserver<int>();
            using var lateSubscription = property.Subscribe(late);
            await Assert.That(late.Values.SequenceEqual(forwarded.TakeLast(1))).IsTrue();
        });

    /// <summary>The relay must skip the first values and then drop consecutive duplicates only when distinct.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ValueChangeRelayMatchesSkipThenDistinctUntilChanged() =>
        Gen.Select(Gen.Int[0, ValueSpan - 1].List[0, MaxSteps], Gen.Int[0, ValueSpan], Gen.Bool, static (values, skip, distinct) => (values, skip, distinct))
            .SampleAsync(static async input =>
            {
                var observer = new RecordingObserver<int>();
                var relay = new ReactiveProperty<int>.ValueChangeRelay(observer, input.skip, input.distinct, EqualityComparer<int>.Default);
                input.values.ForEach(relay.OnNext);

                var expected = input.values.Skip(input.skip).ToList();
                if (input.distinct)
                {
                    expected = expected.Where((value, index) => index == 0 || value != expected[index - 1]).ToList();
                }

                await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            });

    /// <summary>The aggregate must follow the validator combine-latest rule and each emitted array must be a snapshot.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task AggregateMatchesTheCombineLatestModelAndIsASnapshot() =>
        Gen.Int[1, MaxValidators].SelectMany(static count =>
            Gen.Select(Gen.Int[0, count - 1], Gen.Int[0, ShapeCount - 1], static (validator, shape) => (validator, shape)).List[0, MaxSteps]
                .Select(events => (count, events)))
            .SampleAsync(static async input =>
            {
                var sources = Enumerable.Range(0, input.count).Select(static _ => new Signal<ErrorSequence?>()).ToList();
                var observer = new RecordingObserver<ErrorSequence?>();
                using var subscription = new ReactiveProperty<int>.ValidationStream([.. sources], Sequencer.Immediate).Subscribe(observer);
                var latest = new ErrorSequence?[input.count];
                var reported = new bool[input.count];
                var expected = new List<string?>();

                foreach (var (validator, shape) in input.events)
                {
                    var value = CreateShape(shape);
                    sources[validator].OnNext(value);
                    latest[validator] = value;
                    reported[validator] = true;
                    if (Array.TrueForAll(reported, static done => done))
                    {
                        expected.Add(Describe(Aggregate(latest)));
                    }
                }

                await Assert.That(observer.Values.Select(Describe).SequenceEqual(expected)).IsTrue();
            });

    /// <summary>HasErrors must be true exactly when at least one error exists, and ObserveHasErrors and ErrorsChanged must agree.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task HasErrorsIsTrueExactlyWhenAnErrorExists() =>
        Gen.Select(Gen.Int[1, MaxValidators], Gen.Int[0, ShapeCount - 1].List[1, MaxValidators], Gen.Int[0, ValueSpan].List[0, MaxSteps], static (count, shapes, values) => (count, shapes, values))
            .SampleAsync(static async input =>
            {
                using var property = new ReactiveProperty<int>(0, Sequencer.Immediate, false, false);
                var shapes = input.shapes;
                foreach (var validatorIndex in Enumerable.Range(0, shapes.Count))
                {
                    _ = property.AddValidationError(value => CreateShape((shapes[validatorIndex] + value) % ShapeCount));
                }

                var hasErrors = property.ObserveHasErrors.Collect();
                var changes = 0;
                property.ErrorsChanged += (_, _) => changes++;

                await CheckHasErrors(property);
                foreach (var value in input.values)
                {
                    property.Value = value;
                    await CheckHasErrors(property);
                    await Assert.That(hasErrors[^1]).IsEqualTo(property.HasErrors);
                }

                await Assert.That(changes).IsEqualTo(hasErrors.Count - 1);
            });

    /// <summary>ObserveValidationErrors must emit the first string among the errors, or null when there is none.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ObserveValidationErrorsEmitsTheFirstStringOrNull() =>
        Gen.Int[0, ShapeCount - 1].List[0, MaxSteps].SampleAsync(static async shapes =>
        {
            using var property = new ReactiveProperty<int>(0, Sequencer.Immediate, false, false);
            var next = 0;
            _ = property.AddValidationError(_ => CreateShape(next));
            var messages = property.ObserveValidationErrors().Collect();
            var expected = new List<string?> { messages[0] };

            var value = 0;
            foreach (var shape in shapes)
            {
                next = shape;
                value++;
                property.Value = value;
                expected.Add(Aggregate([CreateShape(shape)])?.OfType<string>().FirstOrDefault());
            }

            await Assert.That(messages.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>A disposed property must complete new subscribers and never throw or emit when it is used again.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DisposedPropertyCompletesSubscribersAndToleratesUse() =>
        Gen.Select(Gen.Bool, Gen.Int[0, ValueSpan].List[0, MaxSteps], static (allowDuplicates, values) => (allowDuplicates, values))
            .SampleAsync(static async input =>
            {
                var property = new ReactiveProperty<int>(0, Sequencer.Immediate, false, input.allowDuplicates);
                var observer = new RecordingObserver<int>();
                _ = property.Subscribe(observer);
                property.Dispose();
                var emitted = observer.Values.Count;

                await Assert.That(() =>
                {
                    input.values.ForEach(value => property.Value = value);
                    property.Refresh();
                    property.CheckValidation();
                    property.Dispose();
                }).ThrowsNothing();

                var late = new RecordingObserver<int>();
                _ = property.Subscribe(late);
                await Assert.That(late.Completions).IsEqualTo(1);
                await Assert.That(late.Values).IsEmpty();
                await Assert.That(observer.Values.Count).IsEqualTo(emitted);
            });

    /// <summary>Applies the skip-initial-free distinct gate the relay applies to a changed value.</summary>
    /// <param name="forwarded">The values forwarded so far.</param>
    /// <param name="value">The value arriving at the gate.</param>
    /// <param name="distinct">Whether consecutive duplicates are dropped.</param>
    private static void PassGate(List<int> forwarded, int value, bool distinct)
    {
        if (distinct && forwarded.Count > 0 && forwarded[^1] == value)
        {
            return;
        }

        forwarded.Add(value);
    }

    /// <summary>Builds one of a fixed set of error shapes.</summary>
    /// <param name="shape">The shape number.</param>
    /// <returns>The error sequence.</returns>
    private static ErrorSequence? CreateShape(int shape) => shape switch
    {
        ShapeNull => null,
        ShapeString => "bad",
        ShapeMixed => new object?[] { "first", NumberA, null, "second" },
        ShapeEmpty => Array.Empty<object>(),
        _ => new object?[] { NumberB, NumberC },
    };

    /// <summary>Computes the aggregate the documentation describes: strings first, then flattened non-null items, null when there are no errors.</summary>
    /// <param name="latest">The latest error sequence of each validator.</param>
    /// <returns>The aggregate, or <see langword="null"/> when nothing is in error.</returns>
    private static List<object>? Aggregate(ErrorSequence?[] latest)
    {
        var strings = latest.OfType<string>().Cast<object>().ToList();
        var others = latest.Where(static item => item is not null and not string)
            .SelectMany(static item => item!.Cast<object?>())
            .OfType<object>()
            .ToList();
        strings.AddRange(others);
        return strings.Count == 0 ? null : strings;
    }

    /// <summary>Turns an error sequence into comparable text.</summary>
    /// <param name="errors">The errors, or <see langword="null"/>.</param>
    /// <returns>The text, or <see langword="null"/> for no errors.</returns>
    private static string? Describe(ErrorSequence? errors) =>
        errors is null ? null : string.Join("|", errors.Cast<object?>().Select(static item => item?.ToString()));

    /// <summary>Asserts HasErrors agrees with whether GetErrors holds anything.</summary>
    /// <param name="property">The property.</param>
    /// <returns>A task that completes when the assertion has run.</returns>
    private static async Task CheckHasErrors(ReactiveProperty<int> property)
    {
        var errors = property.GetErrors(null)?.Cast<object>().ToList() ?? [];
        await Assert.That(property.HasErrors).IsEqualTo(errors.Count > 0);
    }
}

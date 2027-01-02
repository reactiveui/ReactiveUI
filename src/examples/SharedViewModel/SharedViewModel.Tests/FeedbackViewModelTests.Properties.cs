// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Reactive.Linq;
using System.Threading;
using System.Threading.Tasks;
using CsCheck;
using SharedViewModel.Interfaces;
using SharedViewModel.ViewModels;

namespace SharedViewModel.Tests;

/// <summary>Property-based checks for the feedback form.</summary>
public sealed partial class FeedbackViewModelTests
{
    /// <summary>Largest category index generated for the section property.</summary>
    private const int SectionBound = 3;

    /// <summary>Largest number of selection changes generated for one form.</summary>
    private const int SelectionChangesMax = 12;

    /// <summary>Largest tick value generated for the elapsed-time property.</summary>
    private const long TickMax = 1_000_000_000L;

    /// <summary>Generates text that is often blank so the whitespace rule is exercised.</summary>
    private static readonly Gen<string> Text = Gen.OneOf(
        Gen.String,
        Gen.String[" \t\r\n"],
        Gen.Const(string.Empty));

    /// <summary>Checks that the error flag and the submit command agree with a simple model of the rules.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Validation_MatchesTheModelForAnyInput(CancellationToken cancellationToken)
    {
        var inputs = Gen.Select(Text, Text, Gen.Bool, Gen.Bool, Gen.Int[-SectionBound, SectionBound]);
        await inputs.SampleAsync(
            async (title, message, issue, idea, section) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sender = new TestSender();
                using var feedback = new FeedbackViewModel(sender, new TestClock());
                var canExecute = false;
                using var canExecuteSubscription = feedback.Submit.CanExecute.Subscribe(value => canExecute = value);

                feedback.Title = title;
                feedback.Message = message;
                feedback.Issue = issue;
                feedback.Idea = idea;
                feedback.Section = section;

                var valid = !string.IsNullOrWhiteSpace(title)
                    && !string.IsNullOrWhiteSpace(message)
                    && (feedback.Idea || feedback.Issue)
                    && section >= 0;

                await Assert.That(feedback.HasErrors).IsEqualTo(!valid);
                await Assert.That(canExecute).IsEqualTo(valid);

                if (!valid)
                {
                    return;
                }

                using var submission = feedback.Submit.Execute().Subscribe();
                await Assert.That(sender.Title).IsEqualTo(title);
                await Assert.That(sender.Message).IsEqualTo(message);
                await Assert.That(sender.Section).IsEqualTo(section);
                await Assert.That(sender.Bug).IsEqualTo(feedback.Issue);
            },
            threads: 1);
    }

    /// <summary>Checks that the exposed lengths always equal the length of the entered text.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Text_LengthsEqualTheEnteredTextLengths(CancellationToken cancellationToken)
    {
        var inputs = Gen.Select(Text, Text);
        await inputs.SampleAsync(
            async (title, message) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var feedback = new FeedbackViewModel(new TestSender(), new TestClock());
                feedback.Title = title;
                feedback.Message = message;

                await Assert.That(feedback.TitleLength).IsEqualTo(title.Length);
                await Assert.That(feedback.MessageLength).IsEqualTo(message.Length);
            },
            threads: 1);
    }

    /// <summary>Checks that issue and idea are never both set or both clear after any sequence of changes.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Category_StaysMutuallyExclusiveForAnySequenceOfChanges(CancellationToken cancellationToken)
    {
        var changes = Gen.Select(Gen.Bool, Gen.Bool).Array[0, SelectionChangesMax];
        await changes.SampleAsync(
            async sequence =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var feedback = new FeedbackViewModel(new TestSender(), new TestClock());
                foreach (var (setIdea, value) in sequence)
                {
                    if (setIdea)
                    {
                        feedback.Idea = value;
                    }
                    else
                    {
                        feedback.Issue = value;
                    }

                    await Assert.That(feedback.Issue).IsNotEqualTo(feedback.Idea);
                }
            },
            threads: 1);
    }

    /// <summary>Checks that an activated form shows every clock tick as whole seconds.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Activation_FormatsAnyTickAsSeconds(CancellationToken cancellationToken)
    {
        var ticks = Gen.Long[0L, TickMax];
        await ticks.SampleAsync(
            async tick =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var feedback = new FeedbackViewModel(new TestSender(), new TickClock(tick));
                using var activation = feedback.Activator.Activate();
                await Assert.That(feedback.Elapsed).IsEqualTo($"{tick}s");
            },
            threads: 1);
    }

    /// <summary>Emits one chosen tick when subscribed.</summary>
    /// <param name="tick">The tick to emit.</param>
    private sealed class TickClock(long tick) : IClock
    {
        /// <inheritdoc/>
        public IObservable<long> Tick { get; } = Observable.Return(tick);
    }
}

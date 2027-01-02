// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CsCheck;
using SharedViewModel.Interfaces;
using SharedViewModel.ViewModels;

namespace SharedViewModel.Tests;

/// <summary>Model-based property checks for the feedback form.</summary>
public sealed partial class FeedbackViewModelTests
{
    /// <summary>Number of distinct operation kinds the model test applies.</summary>
    private const int OperationKinds = 7;

    /// <summary>Largest number of operations replayed in one sequence.</summary>
    private const int OperationsMax = 20;

    /// <summary>Operation kind that sets the title.</summary>
    private const int SetTitleKind = 0;

    /// <summary>Operation kind that sets the message.</summary>
    private const int SetMessageKind = 1;

    /// <summary>Operation kind that sets the issue flag.</summary>
    private const int SetIssueKind = 2;

    /// <summary>Operation kind that sets the idea flag.</summary>
    private const int SetIdeaKind = 3;

    /// <summary>Operation kind that sets the section.</summary>
    private const int SetSectionKind = 4;

    /// <summary>Operation kind that sets a property to the value it already holds.</summary>
    private const int RepeatKind = 5;

    /// <summary>Generates text with blanks, Unicode whitespace, zero-width characters and lone surrogates.</summary>
    private static readonly Gen<string> HostileText = Gen.OneOf(
        Gen.String,
        Gen.String[" \t\r\n\u00A0\u2003\u3000\u200B"],
        Gen.String["a𐀀\uDC00\uD800 "],
        Gen.Const(string.Empty));

    /// <summary>Generates sections from the whole Int32 range, including its edges.</summary>
    private static readonly Gen<int> AnySection = Gen.OneOf(
        Gen.Int,
        Gen.OneOf(int.MinValue, -1, 0, 1, int.MaxValue));

    /// <summary>Generates one form operation.</summary>
    private static readonly Gen<FormOperation> Operations = Gen.Select(
        Gen.Int[0, OperationKinds - 1],
        HostileText,
        Gen.Bool,
        AnySection,
        static (kind, text, flag, number) => new FormOperation(kind, text, flag, number));

    /// <summary>Replays random operations against the view model and a plain model, checking every step.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Operations_MatchThePlainModelAfterEveryStep(CancellationToken cancellationToken) =>
        Operations.Array[0, OperationsMax].SampleAsync(
            async sequence =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sender = new RecordingSender();
                using var feedback = new FeedbackViewModel(sender, new TestClock());
                var canExecute = false;
                using var canExecuteSubscription = feedback.Submit.CanExecute.Subscribe(value => canExecute = value);
                var model = new FormModel();

                foreach (var operation in sequence)
                {
                    var expectedSends = sender.Calls.Count;
                    var executed = Apply(feedback, model, operation, cancellationToken);
                    if (executed && model.IsValid)
                    {
                        expectedSends++;
                    }

                    await Assert.That(feedback.HasErrors).IsEqualTo(!model.IsValid);
                    await Assert.That(canExecute).IsEqualTo(model.IsValid);
                    await Assert.That(feedback.Title).IsEqualTo(model.Title);
                    await Assert.That(feedback.Message).IsEqualTo(model.Message);
                    await Assert.That(feedback.TitleLength).IsEqualTo(model.Title.Length);
                    await Assert.That(feedback.MessageLength).IsEqualTo(model.Message.Length);
                    await Assert.That(feedback.Section).IsEqualTo(model.Section);
                    await Assert.That(feedback.Issue).IsEqualTo(model.Issue);
                    await Assert.That(feedback.Idea).IsEqualTo(model.Idea);
                    await Assert.That(feedback.Issue).IsNotEqualTo(feedback.Idea);
                    await Assert.That(sender.Calls.Count).IsEqualTo(expectedSends);
                    if (executed && model.IsValid)
                    {
                        await Assert.That(sender.Calls[^1]).IsEqualTo(new(model.Title, model.Message, model.Section, model.Issue));
                    }
                }
            },
            threads: 1);

    /// <summary>Checks that assigning a property its current value changes nothing and sends nothing.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Assigning_TheCurrentValueIsANoOp(CancellationToken cancellationToken) =>
        Gen.Select(HostileText, HostileText, Gen.Bool, AnySection).SampleAsync(
            async (title, message, issue, section) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sender = new RecordingSender();
                using var feedback = new FeedbackViewModel(sender, new TestClock());
                feedback.Title = title;
                feedback.Message = message;
                feedback.Issue = issue;
                feedback.Section = section;
                var hasErrors = feedback.HasErrors;
                var idea = feedback.Idea;

                feedback.Title = title;
                feedback.Message = message;
                feedback.Issue = issue;
                feedback.Idea = idea;
                feedback.Section = section;

                await Assert.That(feedback.HasErrors).IsEqualTo(hasErrors);
                await Assert.That(feedback.Issue).IsEqualTo(issue);
                await Assert.That(feedback.Idea).IsEqualTo(idea);
                await Assert.That(feedback.TitleLength).IsEqualTo(title.Length);
                await Assert.That(feedback.MessageLength).IsEqualTo(message.Length);
                await Assert.That(sender.Calls.Count).IsEqualTo(0);
            },
            threads: 1);

    /// <summary>Applies one operation to the view model and the model.</summary>
    /// <param name="feedback">The view model under test.</param>
    /// <param name="model">The plain model.</param>
    /// <param name="operation">The operation to apply.</param>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>True when the operation executed the submit command.</returns>
    private static bool Apply(FeedbackViewModel feedback, FormModel model, FormOperation operation, CancellationToken cancellationToken)
    {
        switch (operation.Kind)
        {
            case SetTitleKind:
            {
                feedback.Title = operation.Text;
                model.Title = operation.Text;
                break;
            }

            case SetMessageKind:
            {
                feedback.Message = operation.Text;
                model.Message = operation.Text;
                break;
            }

            case SetIssueKind:
            {
                feedback.Issue = operation.Flag;
                model.Issue = operation.Flag;
                model.Idea = !operation.Flag;
                break;
            }

            case SetIdeaKind:
            {
                feedback.Idea = operation.Flag;
                model.Idea = operation.Flag;
                model.Issue = !operation.Flag;
                break;
            }

            case SetSectionKind:
            {
                feedback.Section = operation.Number;
                model.Section = operation.Number;
                break;
            }

            case RepeatKind:
            {
                var title = feedback.Title;
                var section = feedback.Section;
                feedback.Title = title;
                feedback.Section = section;
                break;
            }

            default:
            {
                if (!model.IsValid)
                {
                    break;
                }

                cancellationToken.ThrowIfCancellationRequested();
                using var subscription = feedback.Submit.Execute().Subscribe();
                return true;
            }
        }

        return false;
    }

    /// <summary>One generated operation on the form.</summary>
    /// <param name="Kind">The operation kind.</param>
    /// <param name="Text">The text argument.</param>
    /// <param name="Flag">The boolean argument.</param>
    /// <param name="Number">The numeric argument.</param>
    private readonly record struct FormOperation(int Kind, string Text, bool Flag, int Number);

    /// <summary>One feedback submission seen by the sender.</summary>
    /// <param name="Title">The title.</param>
    /// <param name="Message">The message.</param>
    /// <param name="Section">The section.</param>
    /// <param name="Bug">Whether the feedback is an issue.</param>
    private readonly record struct SentFeedback(string Title, string Message, int Section, bool Bug);

    /// <summary>Plain model of the form rules.</summary>
    private sealed class FormModel
    {
        /// <summary>Gets or sets the title.</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Gets or sets the message.</summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>Gets or sets the section.</summary>
        public int Section { get; set; }

        /// <summary>Gets or sets a value indicating whether the feedback is an issue.</summary>
        public bool Issue { get; set; } = true;

        /// <summary>Gets or sets a value indicating whether the feedback is an idea.</summary>
        public bool Idea { get; set; }

        /// <summary>Gets a value indicating whether the model satisfies the submission rules.</summary>
        public bool IsValid => !string.IsNullOrWhiteSpace(Title)
            && !string.IsNullOrWhiteSpace(Message)
            && Section >= 0;
    }

    /// <summary>Records every submission.</summary>
    private sealed class RecordingSender : ISender
    {
        /// <summary>Gets the submissions in order.</summary>
        public List<SentFeedback> Calls { get; } = [];

        /// <inheritdoc/>
        public Task Send(string title, string message, int section, bool bug)
        {
            Calls.Add(new(title, message, section, bug));
            return Task.CompletedTask;
        }
    }
}

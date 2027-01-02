// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reactive.Linq;
using System.Reactive.Subjects;
using System.Reactive.Threading.Tasks;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using CsCheck;
using SharedViewModel.Interfaces;
using SharedViewModel.ViewModels;

namespace SharedViewModel.Tests;

/// <summary>Property checks for command execution, activation and disposal of the feedback form.</summary>
public sealed partial class FeedbackViewModelTests
{
    /// <summary>Largest number of lifecycle steps replayed in one sequence.</summary>
    private const int LifecycleStepsMax = 30;

    /// <summary>Step kind that activates the view model.</summary>
    private const int ActivateStep = 0;

    /// <summary>Step kind that deactivates the view model.</summary>
    private const int DeactivateStep = 1;

    /// <summary>Sender calls after one failed and one successful submission.</summary>
    private const int AttemptsAfterRetry = 2;

    /// <summary>Highest step kind, which emits a tick.</summary>
    private const int TickStep = 2;

    /// <summary>Largest number of times the view model is disposed in one run.</summary>
    private const int DisposeCountMax = 3;

    /// <summary>Generates ticks from the whole Int64 range, including its edges.</summary>
    private static readonly Gen<long> AnyTick = Gen.OneOf(
        Gen.Long,
        Gen.OneOf(long.MinValue, -1L, 0L, 1L, long.MaxValue));

    /// <summary>Checks that a pending submission blocks the command and that validity of the edited inputs returns afterwards.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Submit_WhilePending_BlocksUntilCompletionThenFollowsValidity(CancellationToken cancellationToken) =>
        Gen.Select(HostileText, AnySection).SampleAsync(
            async (title, section) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sender = new ControlledSender();
                using var feedback = new FeedbackViewModel(sender, new TestClock());
                feedback.Title = FeedbackTitle;
                feedback.Message = FeedbackMessage;
                var canExecute = false;
                var isExecuting = false;
                using var canExecuteSubscription = feedback.Submit.CanExecute.Subscribe(value => canExecute = value);
                using var isExecutingSubscription = feedback.Submit.IsExecuting.Subscribe(value => isExecuting = value);
                await Assert.That(canExecute).IsTrue();

                var submission = feedback.Submit.Execute().ToTask(cancellationToken);
                await Assert.That(sender.Pending).IsEqualTo(1);
                await Assert.That(isExecuting).IsTrue();
                await Assert.That(canExecute).IsFalse();

                feedback.Title = title;
                feedback.Section = section;
                await Assert.That(isExecuting).IsTrue();
                await Assert.That(canExecute).IsFalse();

                sender.CompleteAll();
                await submission;
                var valid = !string.IsNullOrWhiteSpace(title) && section >= 0;
                await Assert.That(isExecuting).IsFalse();
                await Assert.That(canExecute).IsEqualTo(valid);
                await Assert.That(feedback.HasErrors).IsEqualTo(!valid);
            },
            threads: 1);

    /// <summary>Checks that a failing sender reports one exception and leaves the form usable.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Submit_WhenTheSenderFails_ReportsOnceAndStaysUsable(CancellationToken cancellationToken) =>
        Gen.Select(Gen.String, Gen.Bool).SampleAsync(
            async (failure, throwSynchronously) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sender = new ControlledSender { Failure = failure, ThrowSynchronously = throwSynchronously };
                using var feedback = new FeedbackViewModel(sender, new TestClock());
                feedback.Title = FeedbackTitle;
                feedback.Message = FeedbackMessage;
                var canExecute = false;
                using var canExecuteSubscription = feedback.Submit.CanExecute.Subscribe(value => canExecute = value);
                var thrown = new List<Exception>();
                using var thrownSubscription = feedback.Submit.ThrownExceptions.Subscribe(thrown.Add);

                using var failed = feedback.Submit.Execute().Subscribe(static _ => { }, static _ => { });
                await Assert.That(thrown.Count).IsEqualTo(1);
                await Assert.That(thrown[0].Message).IsEqualTo(failure);
                await Assert.That(sender.Attempts).IsEqualTo(1);
                await Assert.That(canExecute).IsTrue();

                sender.Failure = null;
                sender.CompleteImmediately = true;
                using var succeeded = feedback.Submit.Execute().Subscribe(static _ => { }, static _ => { });
                await Assert.That(sender.Attempts).IsEqualTo(AttemptsAfterRetry);
                await Assert.That(sender.Pending).IsEqualTo(0);
                await Assert.That(thrown.Count).IsEqualTo(1);
            },
            threads: 1);

    /// <summary>Checks that every tick of an activated form is shown as invariant whole seconds.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Activation_ShowsTheLastTickOfAnySequence(CancellationToken cancellationToken) =>
        AnyTick.Array[0, LifecycleStepsMax].SampleAsync(
            async ticks =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var clock = new ControlledClock();
                using var feedback = new FeedbackViewModel(new RecordingSender(), clock);
                using var activation = feedback.Activator.Activate();
                await Assert.That(clock.Observers).IsEqualTo(1);
                await Assert.That(feedback.Elapsed).IsEqualTo(string.Empty);

                foreach (var tick in ticks)
                {
                    clock.Emit(tick);
                    await Assert.That(feedback.Elapsed).IsEqualTo(Seconds(tick));
                }
            },
            threads: 1);

    /// <summary>Checks that ticks reach the form only while it is active and that no observer outlives deactivation or disposal.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Activation_InterleavedWithTicks_OnlyObservesWhileActive(CancellationToken cancellationToken) =>
        Gen.Select(Gen.Int[0, TickStep], AnyTick, Gen.Bool).Array[0, LifecycleStepsMax].SampleAsync(
            async steps =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var clock = new ControlledClock();
                var feedback = new FeedbackViewModel(new RecordingSender(), clock);
                IDisposable? activation = null;
                var expected = string.Empty;
                var disposeWhileActive = false;

                foreach (var (kind, tick, disposeAtEnd) in steps)
                {
                    disposeWhileActive = disposeAtEnd;
                    switch (kind)
                    {
                        case ActivateStep when activation is null:
                        {
                            activation = feedback.Activator.Activate();
                            break;
                        }

                        case DeactivateStep when activation is not null:
                        {
                            activation.Dispose();
                            activation = null;
                            break;
                        }

                        case ActivateStep or DeactivateStep:
                        {
                            break;
                        }

                        default:
                        {
                            clock.Emit(tick);
                            if (activation is not null)
                            {
                                expected = Seconds(tick);
                            }

                            break;
                        }
                    }

                    await Assert.That(feedback.Elapsed).IsEqualTo(expected);
                    await Assert.That(clock.Observers).IsEqualTo(activation is null ? 0 : 1);
                }

                if (!disposeWhileActive)
                {
                    activation?.Dispose();
                }

                // The activation handle must not be disposed after the view model: its signal is already closed.
                feedback.Dispose();
                await Assert.That(clock.Observers).IsEqualTo(0);
            },
            threads: 1);

    /// <summary>Checks that disposing the form any number of times stops derived state and clock observers.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Dispose_IsIdempotentAndFreezesDerivedState(CancellationToken cancellationToken) =>
        Gen.Select(Gen.Int[1, DisposeCountMax], HostileText, HostileText, Gen.Bool, AnySection, Gen.Bool).SampleAsync(
            async (disposals, title, message, issue, section, activate) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var sender = new RecordingSender();
                using var clock = new ControlledClock();
                var feedback = new FeedbackViewModel(sender, clock);
                feedback.Title = FeedbackTitle;
                feedback.Message = FeedbackMessage;
                if (activate)
                {
                    _ = feedback.Activator.Activate();
                }

                for (var i = 0; i < disposals; i++)
                {
                    await Assert.That(feedback.Dispose).ThrowsNothing();
                }

                await Assert.That(clock.Observers).IsEqualTo(0);

                var titleLength = feedback.TitleLength;
                var messageLength = feedback.MessageLength;
                var hasErrors = feedback.HasErrors;
                var currentIssue = feedback.Issue;
                var currentIdea = feedback.Idea;

                feedback.Title = title;
                feedback.Message = message;
                feedback.Issue = issue;
                feedback.Idea = issue;
                feedback.Section = section;

                await Assert.That(feedback.Title).IsEqualTo(title);
                await Assert.That(feedback.Message).IsEqualTo(message);
                await Assert.That(feedback.TitleLength).IsEqualTo(titleLength);
                await Assert.That(feedback.MessageLength).IsEqualTo(messageLength);
                await Assert.That(feedback.HasErrors).IsEqualTo(hasErrors);
                await Assert.That(feedback.Issue).IsEqualTo(issue);
                await Assert.That(feedback.Idea).IsEqualTo(issue);
                await Assert.That(currentIssue).IsNotEqualTo(currentIdea);
            },
            threads: 1);

    /// <summary>Checks that the elapsed text does not depend on the current culture.</summary>
    /// <param name="cancellationToken">The token that cancels the test.</param>
    /// <returns>A task representing the test.</returns>
    [Test]
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Task Activation_FormatsTicksIndependentlyOfTheCurrentCulture(CancellationToken cancellationToken)
    {
        var cultures = CultureInfo.GetCultures(CultureTypes.AllCultures);
        return Gen.Select(Gen.Int[0, cultures.Length - 1], AnyTick).SampleAsync(
            async (index, tick) =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var previous = CultureInfo.CurrentCulture;
                CultureInfo.CurrentCulture = cultures[index];
                try
                {
                    using var feedback = new FeedbackViewModel(new RecordingSender(), new FixedClock(tick));
                    using var activation = feedback.Activator.Activate();
                    await Assert.That(feedback.Elapsed).IsEqualTo(Seconds(tick));
                }
                finally
                {
                    CultureInfo.CurrentCulture = previous;
                }
            },
            threads: 1);
    }

    /// <summary>Formats a tick the way the form must show it.</summary>
    /// <param name="tick">The tick to format.</param>
    /// <returns>The invariant text of the tick followed by "s".</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string Seconds(long tick) => string.Create(CultureInfo.InvariantCulture, $"{tick}s");

    /// <summary>Sender whose tasks stay pending until released and that can fail on demand.</summary>
    private sealed class ControlledSender : ISender
    {
        /// <summary>Tasks that have not completed yet.</summary>
        private readonly List<TaskCompletionSource> _pending = [];

        /// <summary>Gets the number of calls that have not completed.</summary>
        public int Pending => _pending.Count;

        /// <summary>Gets the number of times the sender was called.</summary>
        public int Attempts { get; private set; }

        /// <summary>Gets or sets the message of the failure to raise, or null to succeed.</summary>
        public string? Failure { get; set; }

        /// <summary>Gets or sets a value indicating whether the failure is thrown before a task is returned.</summary>
        public bool ThrowSynchronously { get; set; }

        /// <summary>Gets or sets a value indicating whether successful calls complete at once.</summary>
        public bool CompleteImmediately { get; set; }

        /// <inheritdoc/>
        public Task Send(string title, string message, int section, bool bug)
        {
            Attempts++;
            if (Failure is not null)
            {
                return ThrowSynchronously ? throw new InvalidOperationException(Failure) : Task.FromException(new InvalidOperationException(Failure));
            }

            if (CompleteImmediately)
            {
                return Task.CompletedTask;
            }

            var source = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending.Add(source);
            return source.Task;
        }

        /// <summary>Completes every pending call and waits for its continuation.</summary>
        public void CompleteAll()
        {
            foreach (var source in _pending)
            {
                source.SetResult();
            }

            _pending.Clear();
        }
    }

    /// <summary>Clock driven by the test that counts its observers.</summary>
    private sealed class ControlledClock : IClock, IDisposable
    {
        /// <summary>Source of the ticks.</summary>
        private readonly Subject<long> _ticks = new();

        /// <summary>Number of current observers.</summary>
        private int _observers;

        /// <inheritdoc/>
        public IObservable<long> Tick => Observable.Create<long>(observer =>
        {
            _observers++;
            var subscription = _ticks.Subscribe(observer);
            return () =>
            {
                subscription.Dispose();
                _observers--;
            };
        });

        /// <summary>Gets the number of current observers.</summary>
        public int Observers => _observers;

        /// <summary>Emits one tick.</summary>
        /// <param name="tick">The tick to emit.</param>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Emit(long tick) => _ticks.OnNext(tick);

        /// <inheritdoc/>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Dispose() => _ticks.Dispose();
    }

    /// <summary>Emits one fixed tick when subscribed.</summary>
    /// <param name="tick">The tick to emit.</param>
    private sealed class FixedClock(long tick) : IClock
    {
        /// <inheritdoc/>
        public IObservable<long> Tick { get; } = Observable.Return(tick);
    }
}

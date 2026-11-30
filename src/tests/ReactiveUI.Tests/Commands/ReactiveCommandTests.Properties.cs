// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Commands;

/// <summary>Property-based tests for the <see cref="ReactiveCommand{TParam, TResult}" /> execution state machine.</summary>
public class ReactiveCommandTests
{
    /// <summary>The script step that sets the user canExecute value to true.</summary>
    private const int StepCanExecuteTrue = 0;

    /// <summary>The script step that starts an execution whose execute delegate throws.</summary>
    private const int StepStartThrowing = 7;

    /// <summary>The way an execution is ended by completing its source.</summary>
    private const int EndByCompleting = 0;

    /// <summary>The way an execution is ended by faulting its source.</summary>
    private const int EndByFaulting = 1;

    /// <summary>The way an execution is ended by disposing its subscription.</summary>
    private const int EndByDisposing = 2;

    /// <summary>The most executions a script may target.</summary>
    private const int MaxTargets = 5;

    /// <summary>The longest script generated.</summary>
    private const int MaxScriptLength = 40;

    /// <summary>The most executions started together.</summary>
    private const int MaxExecutions = 6;

    /// <summary>The most user canExecute values generated.</summary>
    private const int MaxCanExecuteValues = 20;

    /// <summary>The IsExecuting emissions of a command that ran work and returned to idle: the initial and the final false.</summary>
    private const int IdleEmissionsAfterRun = 2;

    /// <summary>The longest an asynchronous completion is awaited before the test fails.</summary>
    private static readonly TimeSpan AsyncWaitLimit = TimeSpan.FromSeconds(10);

    /// <summary>A random script of command interactions; the second item selects which execution a step targets.</summary>
    private static readonly Gen<List<(int Step, int Target)>> ScriptGen =
        Gen.Select(Gen.Int[StepCanExecuteTrue, StepStartThrowing], Gen.Int[0, MaxTargets], static (step, target) => (step, target)).List[0, MaxScriptLength];

    /// <summary>Random sequences of user canExecute values.</summary>
    private static readonly Gen<List<bool>> CanExecuteValuesGen = Gen.Bool.List[0, MaxCanExecuteValues];

    /// <summary>Random command scripts must match a model of started, ended and faulted executions after every step.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ScriptedExecutionsMatchTheStateModel() =>
        ScriptGen.SampleAsync(static async script =>
        {
            using var harness = new CommandHarness();
            var model = new CommandModel(harness);

            foreach (var (step, target) in script)
            {
                model.Apply(step, target);

                await Assert.That(model.InFlight).IsGreaterThanOrEqualTo(0);
                await Assert.That(harness.LastCanExecute).IsEqualTo(model.UserCanExecute && model.InFlight == 0);
                await Assert.That(harness.LastIsExecuting).IsEqualTo(model.InFlight > 0);
                await Assert.That(((System.Windows.Input.ICommand)harness.Command).CanExecute(null)).IsEqualTo(harness.LastCanExecute);
                await Assert.That(harness.CanExecuteChangedCount).IsEqualTo(harness.CanExecute.Count - 1);
            }

            await Assert.That(AlwaysChanges(harness.CanExecute)).IsTrue();
            await Assert.That(AlwaysChanges(harness.IsExecuting)).IsTrue();
            await Assert.That(harness.Results.SequenceEqual(model.ExpectedResults)).IsTrue();
            await Assert.That(harness.Thrown.Count).IsEqualTo(model.ExpectedThrown);

            foreach (var execution in harness.Executions)
            {
                await Assert.That(execution.Observer.Values.SequenceEqual(execution.Expected)).IsTrue();
                await Assert.That(execution.Observer.Errors).IsEqualTo(execution.ExpectedErrors);
                await Assert.That(execution.Observer.Completions).IsEqualTo(execution.ExpectedCompletions);
            }
        });

    /// <summary>Executions that all terminate, however they end, must return the command to idle exactly once.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task EveryExecutionEndsExactlyOnce() =>
        Gen.Int[EndByCompleting, EndByDisposing].List[1, MaxExecutions].SampleAsync(static async endings =>
        {
            using var harness = new CommandHarness();
            harness.UserCanExecute.OnNext(true);

            foreach (var _ in endings)
            {
                harness.Start();
            }

            await Assert.That(harness.LastIsExecuting).IsTrue();
            await Assert.That(harness.LastCanExecute).IsFalse();

            for (var i = 0; i < endings.Count; i++)
            {
                var execution = harness.Executions[i];
                var ending = endings[i];
                if (ending == EndByCompleting)
                {
                    execution.Source!.OnCompleted();
                }
                else if (ending == EndByFaulting)
                {
                    execution.Source!.OnError(new InvalidOperationException("boom"));
                }

                execution.Subscription!.Dispose();
                execution.Subscription.Dispose();
            }

            await Assert.That(harness.LastIsExecuting).IsFalse();
            await Assert.That(harness.LastCanExecute).IsTrue();
            await Assert.That(harness.IsExecuting.Count(static value => !value)).IsEqualTo(IdleEmissionsAfterRun);
            await Assert.That(harness.Thrown.Count).IsEqualTo(endings.Count(static ending => ending == EndByFaulting));
        });

    /// <summary>A failing user canExecute stream must report its error once and force canExecute to false.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task CanExecuteErrorIsReportedOnceAndForcesFalse() =>
        CanExecuteValuesGen.SampleAsync(static async values =>
        {
            using var harness = new CommandHarness();
            foreach (var value in values)
            {
                harness.UserCanExecute.OnNext(value);
            }

            harness.UserCanExecute.OnError(new InvalidOperationException("bad canExecute"));

            await Assert.That(harness.Thrown.Count).IsEqualTo(1);
            await Assert.That(harness.LastCanExecute).IsFalse();
            await Assert.That(harness.Results).IsEmpty();
        });

    /// <summary>A disposed command must ignore further user canExecute values and still survive new executions.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DisposedCommandIgnoresUserCanExecute() =>
        Gen.Select(CanExecuteValuesGen, CanExecuteValuesGen).SampleAsync(static async (before, after) =>
        {
            using var harness = new CommandHarness();
            foreach (var value in before)
            {
                harness.UserCanExecute.OnNext(value);
            }

            var emissions = harness.CanExecute.Count;
            harness.Command.Dispose();

            foreach (var value in after)
            {
                harness.UserCanExecute.OnNext(value);
            }

            await Assert.That(harness.CanExecute.Count).IsEqualTo(emissions);

            harness.Start();
            harness.Executions[0].Source!.OnNext(1);
            harness.Executions[0].Source!.OnCompleted();

            await Assert.That(harness.LastIsExecuting).IsFalse();
            await Assert.That(harness.Executions[0].Observer.Values.SequenceEqual([1])).IsTrue();
        });

    /// <summary>An execute delegate that throws must be reported once, fail the caller and leave the command idle.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ThrowingExecuteDelegateIsReportedOnceAndLeavesCommandIdle() =>
        Gen.Int[1, MaxExecutions].SampleAsync(static async count =>
        {
            using var harness = new CommandHarness();
            harness.UserCanExecute.OnNext(true);

            for (var i = 0; i < count; i++)
            {
                harness.StartThrowing();
            }

            await Assert.That(harness.Thrown.Count).IsEqualTo(count);
            await Assert.That(harness.Executions.TrueForAll(static execution => execution.Observer.Errors == 1)).IsTrue();
            await Assert.That(harness.LastIsExecuting).IsFalse();
            await Assert.That(harness.LastCanExecute).IsTrue();
        });

    /// <summary>Disposing a cancellable task execution must cancel its token but keep IsExecuting true until the task ends.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DisposingCancellableTaskKeepsIsExecutingUntilTaskEnds() =>
        Gen.Bool.SampleAsync(static async completeWithResult =>
        {
            var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var token = CancellationToken.None;
            using var command = ReactiveCommand.CreateFromTask(
                cancellationToken =>
                {
                    token = cancellationToken;
                    return completion.Task;
                },
                Sequencer.Immediate);
            var isExecuting = command.IsExecuting.Collect();
            var thrown = command.ThrownExceptions.Collect();
            var idle = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var thrownSeen = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _ = command.ThrownExceptions.Subscribe(TestObserver.Create<Exception>(_ => thrownSeen.TrySetResult()));
            var armed = false;
            _ = command.IsExecuting.Subscribe(TestObserver.Create<bool>(value =>
            {
                if (armed && !value)
                {
                    _ = idle.TrySetResult();
                }
            }));

            var subscription = command.Execute().Subscribe(TestObserver.Create<int>(static _ => { }));
            armed = true;
            await Assert.That(isExecuting[^1]).IsTrue();

            subscription.Dispose();
            await Assert.That(token.IsCancellationRequested).IsTrue();
            await Assert.That(isExecuting[^1]).IsTrue();

            if (completeWithResult)
            {
                completion.SetResult(1);
            }
            else
            {
                completion.SetCanceled(token);
            }

            await idle.Task.WaitAsync(AsyncWaitLimit);
            if (!completeWithResult)
            {
                await thrownSeen.Task.WaitAsync(AsyncWaitLimit);
            }

            await Assert.That(isExecuting[^1]).IsFalse();
            await Assert.That(isExecuting.Count(static value => !value)).IsEqualTo(IdleEmissionsAfterRun);
            await Assert.That(thrown.Count).IsEqualTo(completeWithResult ? 0 : 1);
        });

    /// <summary>Checks that no two neighbouring values are equal.</summary>
    /// <param name="values">The emitted values.</param>
    /// <returns><see langword="true"/> when every value differs from the one before it.</returns>
    private static bool AlwaysChanges(Collection<bool> values)
    {
        for (var i = 1; i < values.Count; i++)
        {
            if (values[i] == values[i - 1])
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>A command wired to controllable signals plus recorders for everything it emits.</summary>
    private sealed class CommandHarness : IDisposable
    {
        /// <summary>When set, the next execute delegate call throws.</summary>
        private bool _throwNext;

        /// <summary>Initializes a new instance of the <see cref="CommandHarness" /> class.</summary>
        public CommandHarness()
        {
            Command = ReactiveCommand.CreateFromObservable<int, int>(
                _ =>
                {
                    if (_throwNext)
                    {
                        throw new InvalidOperationException("execute failed");
                    }

                    var source = new Signal<int>();
                    Executions[^1].Source = source;
                    return source;
                },
                UserCanExecute,
                Sequencer.Immediate);
            CanExecute = Command.CanExecute.Collect();
            IsExecuting = Command.IsExecuting.Collect();
            Thrown = Command.ThrownExceptions.Collect();
            Results = [];
            _ = Command.Subscribe(TestObserver.Create<int>(Results.Add));
            ((System.Windows.Input.ICommand)Command).CanExecuteChanged += (_, _) => CanExecuteChangedCount++;
        }

        /// <summary>Gets the signal driving the user canExecute value.</summary>
        public Signal<bool> UserCanExecute { get; } = new();

        /// <summary>Gets the command under test.</summary>
        public ReactiveCommand<int, int> Command { get; }

        /// <summary>Gets the executions started so far, in start order.</summary>
        public List<ExecutionRecord> Executions { get; } = [];

        /// <summary>Gets every value the command's CanExecute stream emitted.</summary>
        public Collection<bool> CanExecute { get; }

        /// <summary>Gets every value the command's IsExecuting stream emitted.</summary>
        public Collection<bool> IsExecuting { get; }

        /// <summary>Gets every exception the command's ThrownExceptions stream emitted.</summary>
        public Collection<Exception> Thrown { get; }

        /// <summary>Gets every result delivered to command subscribers.</summary>
        public List<int> Results { get; }

        /// <summary>Gets the number of ICommand.CanExecuteChanged events raised.</summary>
        public int CanExecuteChangedCount { get; private set; }

        /// <summary>Gets the latest CanExecute emission.</summary>
        public bool LastCanExecute => CanExecute[^1];

        /// <summary>Gets the latest IsExecuting emission.</summary>
        public bool LastIsExecuting => IsExecuting[^1];

        /// <summary>Starts an execution backed by a fresh signal.</summary>
        public void Start()
        {
            _throwNext = false;
            var record = new ExecutionRecord();
            Executions.Add(record);
            record.Subscription = Command.Execute(Executions.Count).Subscribe(record.Observer);
        }

        /// <summary>Starts an execution whose execute delegate throws.</summary>
        public void StartThrowing()
        {
            _throwNext = true;
            var record = new ExecutionRecord { Active = false, ExpectedErrors = 1 };
            Executions.Add(record);
            record.Subscription = Command.Execute(Executions.Count).Subscribe(record.Observer);
            _throwNext = false;
        }

        /// <inheritdoc/>
        public void Dispose() => Command.Dispose();
    }

    /// <summary>A model of the expected command state that a script step is applied to.</summary>
    /// <param name="harness">The harness whose command the steps are applied to.</param>
    private sealed class CommandModel(CommandHarness harness)
    {
        /// <summary>The script step that sets the user canExecute value to false.</summary>
        private const int StepCanExecuteFalse = 1;

        /// <summary>The script step that starts a new execution.</summary>
        private const int StepStart = 2;

        /// <summary>The script step that emits a result from an execution.</summary>
        private const int StepEmit = 3;

        /// <summary>The script step that completes an execution.</summary>
        private const int StepComplete = 4;

        /// <summary>The script step that faults an execution.</summary>
        private const int StepError = 5;

        /// <summary>The script step that disposes the subscription of an execution.</summary>
        private const int StepDispose = 6;

        /// <summary>The counter that makes every emitted value unique.</summary>
        private int _counter;

        /// <summary>Gets the number of executions the model considers running.</summary>
        public int InFlight { get; private set; }

        /// <summary>Gets the user canExecute value the model last sent.</summary>
        public bool UserCanExecute { get; private set; }

        /// <summary>Gets the number of exceptions the command should have reported.</summary>
        public int ExpectedThrown { get; private set; }

        /// <summary>Gets the results command subscribers should have seen, in order.</summary>
        public List<int> ExpectedResults { get; } = [];

        /// <summary>Applies one script step to the command and to the model.</summary>
        /// <param name="step">The kind of step.</param>
        /// <param name="target">Selects which execution the step targets.</param>
        public void Apply(int step, int target)
        {
            var execution = harness.Executions.Count == 0 ? null : harness.Executions[target % harness.Executions.Count];
            switch (step)
            {
                case StepCanExecuteTrue or StepCanExecuteFalse:
                {
                    UserCanExecute = step == StepCanExecuteTrue;
                    harness.UserCanExecute.OnNext(UserCanExecute);
                    break;
                }

                case StepStart:
                {
                    harness.Start();
                    InFlight++;
                    break;
                }

                case StepStartThrowing:
                {
                    harness.StartThrowing();
                    ExpectedThrown++;
                    break;
                }

                default:
                {
                    if (execution is not null)
                    {
                        ApplyToExecution(step, execution);
                    }

                    break;
                }
            }
        }

        /// <summary>Applies a step that targets one existing execution.</summary>
        /// <param name="step">The kind of step.</param>
        /// <param name="execution">The targeted execution.</param>
        private void ApplyToExecution(int step, ExecutionRecord execution)
        {
            if (step == StepDispose)
            {
                execution.Subscription!.Dispose();
                if (execution.Active)
                {
                    execution.Active = false;
                    InFlight--;
                }

                return;
            }

            if (!execution.Active)
            {
                return;
            }

            switch (step)
            {
                case StepEmit:
                {
                    _counter++;
                    execution.Source!.OnNext(_counter);
                    execution.Expected.Add(_counter);
                    ExpectedResults.Add(_counter);
                    break;
                }

                case StepComplete:
                {
                    execution.Source!.OnCompleted();
                    execution.Active = false;
                    execution.ExpectedCompletions = 1;
                    InFlight--;
                    break;
                }

                case StepError:
                {
                    execution.Source!.OnError(new InvalidOperationException("boom"));
                    execution.Active = false;
                    execution.ExpectedErrors = 1;
                    ExpectedThrown++;
                    InFlight--;
                    break;
                }
            }
        }
    }

    /// <summary>The model and observations for a single execution.</summary>
    private sealed class ExecutionRecord
    {
        /// <summary>Gets the observer attached to the execution.</summary>
        public RecordingObserver Observer { get; } = new();

        /// <summary>Gets the values the model expects the caller to receive.</summary>
        public List<int> Expected { get; } = [];

        /// <summary>Gets or sets the signal the execute delegate returned.</summary>
        public Signal<int>? Source { get; set; }

        /// <summary>Gets or sets the subscription returned to the caller.</summary>
        public IDisposable? Subscription { get; set; }

        /// <summary>Gets or sets a value indicating whether the model considers the execution still running.</summary>
        public bool Active { get; set; } = true;

        /// <summary>Gets or sets the number of errors the caller should have seen.</summary>
        public int ExpectedErrors { get; set; }

        /// <summary>Gets or sets the number of completions the caller should have seen.</summary>
        public int ExpectedCompletions { get; set; }
    }

    /// <summary>An observer that records everything it receives.</summary>
    private sealed class RecordingObserver : IObserver<int>
    {
        /// <summary>Gets the values received.</summary>
        public List<int> Values { get; } = [];

        /// <summary>Gets the number of errors received.</summary>
        public int Errors { get; private set; }

        /// <summary>Gets the number of completions received.</summary>
        public int Completions { get; private set; }

        /// <inheritdoc/>
        public void OnNext(int value) => Values.Add(value);

        /// <inheritdoc/>
        public void OnError(Exception error) => Errors++;

        /// <inheritdoc/>
        public void OnCompleted() => Completions++;
    }
}

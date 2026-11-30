// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;

namespace ReactiveUI.Tests.Suspension;

/// <summary>Checks one-time state loading and cleanup across suspension lifecycle pulses.</summary>
public partial class SuspensionHostExtensionsAotTests
{
    /// <summary>Lifecycle events driven through a suspension host.</summary>
    private enum LifecyclePulse
    {
        /// <summary>Launch the application.</summary>
        Launch = 0,

        /// <summary>Resume the application.</summary>
        Resume = 1,

        /// <summary>Unpause the application without restoring persisted state.</summary>
        Unpause = 2,

        /// <summary>Save current state.</summary>
        Persist = 3,

        /// <summary>Invalidate saved state.</summary>
        Invalidate = 4,
    }

    /// <summary>The first launch, resume or save loads state; every save and invalidate reaches the driver.</summary>
    /// <returns>A task that checks the driver and host after every pulse.</returns>
    [Test]
    public Task LifecyclePulsesLoadOnceAndSaveTheCurrentState() =>
        Gen.Select(Gen.Enum<LifecyclePulse>().Array[1, 25], Gen.Bool, Gen.Int).SampleSerialAsync(static sample =>
            CheckLifecycleAsync(sample.Item1, sample.Item2, sample.Item3));

    /// <summary>Only the latest setup arms the next load, and that load is consumed once.</summary>
    /// <returns>A task that checks the loaded state and records which driver handled each load.</returns>
    [Test]
    public Task EnsureAppStateLoadedConsumesOnlyTheLatestSetup() =>
        Gen.Int.Array[2, 15].SampleSerialAsync(CheckPendingLoadsAsync);

    /// <summary>A faulted save releases the persist token whether the factory or the resulting observable fails.</summary>
    /// <returns>A task that checks every token across both failure modes.</returns>
    [Test]
    public Task SaveFailuresReleaseEachPersistTokenExactlyOnce() =>
        Gen.Bool.Array[1, 15].SampleSerialAsync(CheckSaveFailuresAsync);

    /// <summary>Raises persist pulses with alternating save failure modes.</summary>
    /// <param name="failures">Whether each failure occurs in the operation factory.</param>
    /// <returns>A task that checks whether all persist tokens are released.</returns>
    private static async Task CheckSaveFailuresAsync(bool[] failures)
    {
        using var persist = new Signal<IDisposable>();
        using var host = new SuspensionHost<TestAppState>
        {
            AppStateValue = new(),
            IsLaunchingNew = Signal.Silent<RxVoid>(),
            IsResuming = Signal.Silent<RxVoid>(),
            ShouldPersistState = persist,
            ShouldInvalidateState = Signal.Silent<RxVoid>(),
        };
        var driver = new TestSuspensionDriver<TestAppState>();
        using var lifecycle = host.SetupDefaultSuspendResume(TestAppStateContext.Default.TestAppState, driver);
        var error = new InvalidOperationException("Save failed.");
        foreach (var throwFromFactory in failures)
        {
            driver.SaveResult = () => throwFromFactory ? throw error : Signal.Fail<RxVoid>(error, Sequencer.Immediate);
            var token = new PersistToken();
            persist.OnNext(token);
            await Assert.That(token.Disposals).IsEqualTo(1);
        }

        await Assert.That(driver.SaveStateCallCount).IsEqualTo(failures.Length);
    }

    /// <summary>Checks rearming and running a load through the public suspension host API.</summary>
    /// <param name="values">The successive states to arm in pairs.</param>
    /// <returns>A task that checks the state loaded in each round.</returns>
    private static async Task CheckPendingLoadsAsync(int[] values)
    {
        using var host = new SuspensionHost<TestAppState>
        {
            IsLaunchingNew = Signal.Silent<RxVoid>(),
            IsResuming = Signal.Silent<RxVoid>(),
            ShouldPersistState = Signal.Silent<IDisposable>(),
            ShouldInvalidateState = Signal.Silent<RxVoid>(),
        };
        host.EnsureAppStateLoaded();
        await Assert.That(host.AppStateValue).IsNull();
        foreach (var value in values)
        {
            var overwritten = new TestSuspensionDriver<TestAppState> { StateToLoad = new() { Value = ~value } };
            var current = new TestSuspensionDriver<TestAppState> { StateToLoad = new() { Value = value } };
            using var first = host.SetupDefaultSuspendResume(TestAppStateContext.Default.TestAppState, overwritten);
            using var second = host.SetupDefaultSuspendResume(TestAppStateContext.Default.TestAppState, current);
            host.EnsureAppStateLoaded();
            await Assert.That(host.AppStateValue).IsSameReferenceAs(current.StateToLoad);
            host.AppStateValue = null;
            host.EnsureAppStateLoaded();
            await Assert.That(host.AppStateValue).IsNull();
            await Assert.That(overwritten.LoadStateCallCount).IsEqualTo(0);
            await Assert.That(current.LoadStateCallCount).IsEqualTo(1);
        }
    }

    /// <summary>Runs a lifecycle script with a successful or failed state load.</summary>
    /// <param name="pulses">The generated lifecycle events.</param>
    /// <param name="failLoad">Whether to simulate a driver load error.</param>
    /// <param name="value">The value placed in the persisted state.</param>
    /// <returns>A task that checks the observed transitions.</returns>
    private static async Task CheckLifecycleAsync(LifecyclePulse[] pulses, bool failLoad, int value)
    {
        using var launch = new Signal<RxVoid>();
        using var resume = new Signal<RxVoid>();
        using var unpause = new Signal<RxVoid>();
        using var persist = new Signal<IDisposable>();
        using var invalidate = new Signal<RxVoid>();
        var fallback = new TestAppState { Value = ~value };
        var stored = new TestAppState { Value = value };
        var driver = new TestSuspensionDriver<TestAppState> { StateToLoad = stored, ShouldThrowOnLoad = failLoad };
        var currentState = failLoad ? fallback : stored;
        using var host = new SuspensionHost<TestAppState>
        {
            IsLaunchingNew = launch,
            IsResuming = resume,
            IsUnpausing = unpause,
            ShouldPersistState = persist,
            ShouldInvalidateState = invalidate,
            CreateNewAppStateTyped = () => fallback,
        };
        using var lifecycle = host.SetupDefaultSuspendResume(TestAppStateContext.Default.TestAppState, driver);
        var loaded = false;
        var saves = 0;
        var invalidations = 0;
        foreach (var pulse in pulses.Append(LifecyclePulse.Persist))
        {
            if (pulse == LifecyclePulse.Persist)
            {
                var token = new PersistToken();
                persist.OnNext(token);
                await Assert.That(token.Disposals).IsEqualTo(1);
                saves++;
                loaded = true;
                await Assert.That(driver.LastSavedState).IsSameReferenceAs(currentState);
                currentState = new() { Value = saves };
                host.AppStateValue = currentState;
            }
            else if (pulse == LifecyclePulse.Invalidate)
            {
                invalidate.OnNext(RxVoid.Default);
                invalidations++;
            }
            else
            {
                var source = pulse switch
                {
                    LifecyclePulse.Launch => launch,
                    LifecyclePulse.Resume => resume,
                    _ => unpause,
                };
                source.OnNext(RxVoid.Default);
                loaded |= pulse != LifecyclePulse.Unpause;
            }

            await Assert.That(driver.LoadStateCallCount).IsEqualTo(loaded ? 1 : 0);
            await Assert.That(driver.SaveStateCallCount).IsEqualTo(saves);
            await Assert.That(driver.InvalidateStateCallCount).IsEqualTo(invalidations);
        }
    }

    /// <summary>A persist token that detects duplicate disposal.</summary>
    private sealed class PersistToken : IDisposable
    {
        /// <summary>Gets the number of disposal calls.</summary>
        public int Disposals { get; private set; }

        /// <inheritdoc/>
        public void Dispose() => Disposals++;
    }
}

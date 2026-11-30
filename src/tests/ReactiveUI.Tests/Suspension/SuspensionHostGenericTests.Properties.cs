// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Suspension;

/// <summary>Checks typed state projection and replacement of the host's lifecycle sources.</summary>
public partial class SuspensionHostGenericTests
{
    /// <summary>The object-based API accepts typed state, rejects other values, and projects typed factories.</summary>
    /// <returns>A task that checks state identity and rejected values.</returns>
    [Test]
    public Task UntypedStateAndFactoryPreserveTypeAndIdentity() =>
        Gen.Int.SampleAsync(static async value =>
        {
            using var host = new SuspensionHost<DummyAppState>();
            ISuspensionHost untyped = host;
            var state = new DummyAppState { Value = value };
            untyped.AppState = state;
            await Assert.That(host.AppStateValue).IsSameReferenceAs(state);
            await Assert.That(() => untyped.AppState = value).Throws<InvalidCastException>();
            await Assert.That(untyped.AppState).IsSameReferenceAs(state);
            untyped.CreateNewAppState = () => state;
            await Assert.That(host.CreateNewAppStateTyped?.Invoke()).IsSameReferenceAs(state);
            untyped.CreateNewAppState = () => value;
            await Assert.That(() => host.CreateNewAppStateTyped?.Invoke()).Throws<InvalidCastException>();
        });

    /// <summary>Existing subscribers receive lifecycle pulses only from the most recently assigned source.</summary>
    /// <returns>A task that checks pulses from alternating active and stale sources.</returns>
    [Test]
    public Task ReplacingResumeSourceSwitchesExistingSubscribers() =>
        Gen.Bool.Array[1, 20].SampleAsync(static async useSecond =>
        {
            using var first = new Signal<RxVoid>();
            using var second = new Signal<RxVoid>();
            using var host = new SuspensionHost<DummyAppState> { IsResuming = first };
            var pulses = 0;
            using var subscription = host.IsResuming.Subscribe(_ => pulses++);
            var expected = 0;
            foreach (var useSecondSource in useSecond)
            {
                var active = useSecondSource ? second : first;
                var stale = useSecondSource ? first : second;
                host.IsResuming = active;
                stale.OnNext(RxVoid.Default);
                await Assert.That(pulses).IsEqualTo(expected);
                active.OnNext(RxVoid.Default);
                expected++;
                await Assert.That(pulses).IsEqualTo(expected);
            }
        });
}

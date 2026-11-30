// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;

namespace ReactiveUI.Tests.Activation;

/// <summary>Checks the merge of activation and deactivation signals.</summary>
public partial class CanActivateViewFetcherTests
{
    /// <summary>Both sources contribute values until both complete or either reports an error.</summary>
    /// <returns>A task that checks order and terminal notifications.</returns>
    [Test]
    public Task ActivationSignalsMergeInArrivalOrder() =>
        Gen.Select(Gen.Bool.Array[1, 25], Gen.Bool, Gen.Bool).SampleAsync(static async (pulses, completeActivationFirst, fail) =>
        {
            var view = new TestCanActivateView();
            var observer = new RecordingObserver<bool>();
            using var subscription = new CanActivateViewFetcher().GetActivationForView(view).Subscribe(observer);
            foreach (var value in pulses)
            {
                if (value)
                {
                    view.Activate();
                }
                else
                {
                    view.Deactivate();
                }
            }

            var first = (Signal<RxVoid>)(completeActivationFirst ? view.Activated : view.Deactivated);
            var second = (Signal<RxVoid>)(completeActivationFirst ? view.Deactivated : view.Activated);
            first.OnCompleted();
            await Assert.That(observer.Completions).IsEqualTo(0);
            second.OnNext(RxVoid.Default);
            await Assert.That(observer.Values.SequenceEqual(pulses.Append(!completeActivationFirst))).IsTrue();

            var error = new InvalidOperationException("Activation source failed.");
            if (fail)
            {
                second.OnError(error);
                await Assert.That(observer.Errors.SequenceEqual([error])).IsTrue();
            }
            else
            {
                second.OnCompleted();
                await Assert.That(observer.Errors).IsEmpty();
            }

            await Assert.That(observer.Completions).IsEqualTo(fail ? 0 : 1);
        });
}

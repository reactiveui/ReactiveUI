// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities.Schedulers;

namespace ReactiveUI.Testing.Tests;

/// <summary>Checks scheduler scope restoration at every level of nesting.</summary>
public sealed partial class SchedulerExtensionTests
{
    /// <summary>Async scheduler scopes restore both schedulers, including during exception unwinding.</summary>
    /// <returns>A task that checks the schedulers seen on the way into and out of the scopes.</returns>
    [Test]
    public Task AsyncSchedulerScopesRestoreEveryPreviousScheduler() =>
        Gen.Select(Gen.Int[1, 12], Gen.Bool).SampleAsync(
            static async (depth, fail) =>
            {
                var error = new InvalidOperationException("Inside nested schedulers.");
                var action = () => CheckSchedulerScopeAsync(depth, fail ? error : null);
                if (fail)
                {
                    var thrown = await Assert.That(action).Throws<InvalidOperationException>();
                    await Assert.That(thrown).IsSameReferenceAs(error);
                }
                else
                {
                    await Assert.That(action).ThrowsNothing();
                }
            },
            threads: 1);

    /// <summary>Checks both ambient schedulers before and after an async child scope.</summary>
    /// <param name="depth">The remaining number of scopes.</param>
    /// <param name="error">The optional error from the innermost scope.</param>
    /// <returns>A task representing the nested scope.</returns>
    private static async Task CheckSchedulerScopeAsync(int depth, Exception? error)
    {
        var main = RxSchedulers.MainThreadScheduler;
        var taskpool = RxSchedulers.TaskpoolScheduler;
        try
        {
            await new VirtualTimeScheduler().WithAsync(async scheduler =>
            {
                await Assert.That(RxSchedulers.MainThreadScheduler).IsSameReferenceAs(scheduler);
                await Assert.That(RxSchedulers.TaskpoolScheduler).IsSameReferenceAs(scheduler);
                if (depth > 1)
                {
                    await CheckSchedulerScopeAsync(depth - 1, error);
                }
                else if (error is not null)
                {
                    throw error;
                }
            });
        }
        finally
        {
            await Assert.That(RxSchedulers.MainThreadScheduler).IsSameReferenceAs(main);
            await Assert.That(RxSchedulers.TaskpoolScheduler).IsSameReferenceAs(taskpool);
        }
    }
}

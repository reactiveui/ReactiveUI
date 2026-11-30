// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Testing.Tests;

/// <summary>Checks that nested message bus scopes restore their predecessors.</summary>
public partial class MessageBusExtensionsTests
{
    /// <summary>Nested message buses restore in LIFO order, including when the innermost action throws.</summary>
    /// <returns>A task that checks the sequence of current buses during entry and exit.</returns>
    [Test]
    public Task NestedMessageBusScopesRestoreEveryPreviousBus() =>
        Gen.Select(Gen.Int[1, 12], Gen.Bool).SampleAsync(
            static async (depth, fail) =>
            {
                var original = MessageBus.Current;
                var buses = Enumerable.Range(0, depth).Select(static _ => new MessageBus()).ToArray();
                var exits = new List<IMessageBus>();
                var entries = new List<IMessageBus>();
                var error = new InvalidOperationException("Inside nested message buses.");
                var action = () => WalkMessageBusScopes(buses, 0, fail ? error : null, entries, exits);
                if (fail)
                {
                    var thrown = await Assert.That(action).Throws<InvalidOperationException>();
                    await Assert.That(thrown).IsSameReferenceAs(error);
                }
                else
                {
                    await Assert.That(action).ThrowsNothing();
                }

                await Assert.That(entries.SequenceEqual(buses)).IsTrue();
                await Assert.That(exits.SequenceEqual(buses.SkipLast(1).Reverse().Cast<IMessageBus>().Append(original))).IsTrue();
                await Assert.That(MessageBus.Current).IsSameReferenceAs(original);
            },
            threads: 1);

    /// <summary>Enters each override on the same thread and records the bus visible after each scope exits.</summary>
    /// <param name="buses">The generated overrides.</param>
    /// <param name="index">The next override to enter.</param>
    /// <param name="error">The optional exception thrown in the innermost scope.</param>
    /// <param name="entries">The buses visible on entry.</param>
    /// <param name="exits">The buses visible on exit.</param>
    private static void WalkMessageBusScopes(MessageBus[] buses, int index, Exception? error, List<IMessageBus> entries, List<IMessageBus> exits)
    {
        if (index == buses.Length)
        {
            if (error is not null)
            {
                throw error;
            }

            return;
        }

        try
        {
            buses[index].With(() =>
            {
                entries.Add(MessageBus.Current);
                WalkMessageBusScopes(buses, index + 1, error, entries, exits);
            });
        }
        finally
        {
            exits.Add(MessageBus.Current);
        }
    }
}

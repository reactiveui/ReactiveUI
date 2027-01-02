// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Threading.Tasks;
using Microsoft.Reactive.Testing;
using ReactiveUI.Testing;
using SharedViewModel.Services;

namespace SharedViewModel.Tests;

/// <summary>Verifies clock ticks using independently controlled virtual time.</summary>
public sealed partial class ClockTests
{
    /// <summary>Virtual scheduler milliseconds in one second.</summary>
    private const int MillisecondsPerSecond = 1000;

    /// <summary>Checks that each elapsed second advances the sequential tick.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Tick_AdvancesOncePerSecond()
    {
        var scheduler = new TestScheduler();
        var clock = new Clock(scheduler);
        long? value = null;
        using var subscription = clock.Tick.Subscribe(next => value = next);
        await Assert.That(value).IsNull();
        scheduler.AdvanceByMs(MillisecondsPerSecond);
        await Assert.That(value).IsEqualTo(0L);
        scheduler.AdvanceByMs(MillisecondsPerSecond);
        await Assert.That(value).IsEqualTo(1L);
    }

    /// <summary>Checks that the default clock creates a tick sequence on the application scheduler.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Constructor_UsesTheApplicationScheduler() =>
        await Assert.That(new Clock().Tick).IsNotNull();

    /// <summary>Checks that a missing scheduler is rejected.</summary>
    /// <returns>A task representing the test.</returns>
    [Test]
    public async Task Constructor_RejectsAMissingScheduler() =>
        _ = await Assert.That(static () => new Clock(null!)).Throws<ArgumentNullException>();
}

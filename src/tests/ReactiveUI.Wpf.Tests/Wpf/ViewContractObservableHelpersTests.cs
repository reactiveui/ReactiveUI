// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Tests.Utilities.Logging;
using Splat;
using TUnit.Core.Executors;
using TUnit.Core.Interfaces;

namespace ReactiveUI.Tests.Wpf;

/// <summary>Tests for <see cref="ViewContractObservableHelpers"/>.</summary>
[NotInParallel]
public partial class ViewContractObservableHelpersTests
{
    /// <summary>The initial orientation returned by the platform.</summary>
    private const string Portrait = "portrait";

    /// <summary>The changed orientation emitted by the host.</summary>
    private const string Landscape = "landscape";

    /// <summary>The runtime size-change signals, including a consecutive duplicate.</summary>
    private static readonly string?[] RuntimeSignals = [Portrait, Landscape, Landscape];

    /// <summary>The distinct runtime contracts expected from the helper.</summary>
    private static readonly string?[] ExpectedRuntimeContracts = [Portrait, Landscape];

    /// <summary>Verifies that test mode suppresses platform view-contract signals.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    public async Task Create_TestMode_ReturnsSilentObservable()
    {
        var wasTestMode = ModeDetector.InUnitTestRunner();
        ModeDetector.OverrideModeDetector(new FixedModeDetector(true));
        try
        {
            var values = ViewContractObservableHelpers.Create(static () => Portrait, Signal.Emit<string?>(Landscape)).Collect();
            await Assert.That(values).IsEmpty();
        }
        finally
        {
            ModeDetector.OverrideModeDetector(new FixedModeDetector(wasTestMode));
        }
    }

    /// <summary>Verifies that runtime mode starts with the current orientation and removes consecutive duplicates.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [TestExecutor<RuntimeModeTestExecutor>]
    public async Task Create_RuntimeMode_StartsWithOrientationAndRemovesDuplicates()
    {
        var values = ViewContractObservableHelpers.Create(
                static () => Portrait,
                Signal.FromEnumerable(RuntimeSignals))
            .Collect();

        await Assert.That(values).IsEquivalentTo(ExpectedRuntimeContracts);
    }

    /// <summary>Verifies that the registered platform orientation callback is returned.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Test]
    [TestExecutor<LoggingRegistrationExecutor>]
    public async Task GetPlatformOrientation_RegisteredPlatform_ReturnsPlatformCallback()
    {
        var platform = new FixedPlatformOperations();
        AppLocator.CurrentMutable.RegisterConstant<IPlatformOperations>(platform);
        try
        {
            var getOrientation = ViewContractObservableHelpers.GetPlatformOrientation(new LoggerHost().Log());
            await Assert.That(getOrientation()).IsEqualTo(Landscape);
        }
        finally
        {
            AppLocator.CurrentMutable.UnregisterCurrent<IPlatformOperations>();
        }
    }

    /// <summary>Verifies that a missing platform is logged and represented by a null orientation callback.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    /// <exception cref="InvalidOperationException">The logging executor did not provide a test logger.</exception>
    [Test]
    [TestExecutor<LoggingRegistrationExecutor>]
    public async Task GetPlatformOrientation_MissingPlatform_LogsErrorAndReturnsNullCallback()
    {
        var logger = TestContext.Current?.GetTestLogger()
                     ?? throw new InvalidOperationException("The logging executor did not provide a test logger.");

        var getOrientation = ViewContractObservableHelpers.GetPlatformOrientation(new LoggerHost().Log());

        using (Assert.Multiple())
        {
            await Assert.That(getOrientation()).IsNull();
            await Assert.That(logger.Messages.Exists(static message => message.LogLevel == LogLevel.Error)).IsTrue();
        }
    }

    /// <summary>Runs a test with runtime mode enabled and restores test mode afterward.</summary>
    public sealed class RuntimeModeTestExecutor : ITestExecutor
    {
        /// <inheritdoc/>
        public async ValueTask ExecuteTest(TestContext context, Func<ValueTask> action)
        {
            var wasTestMode = ModeDetector.InUnitTestRunner();
            ModeDetector.OverrideModeDetector(new FixedModeDetector(false));
            try
            {
                await action();
            }
            finally
            {
                ModeDetector.OverrideModeDetector(new FixedModeDetector(wasTestMode));
            }
        }
    }

    /// <summary>Returns a fixed unit-test mode value.</summary>
    /// <param name="isTestMode">The mode value to return.</param>
    private sealed class FixedModeDetector(bool isTestMode) : IModeDetector
    {
        /// <inheritdoc/>
        public bool? InUnitTestRunner() => isTestMode;
    }

    /// <summary>Returns a fixed platform orientation.</summary>
    private sealed class FixedPlatformOperations : IPlatformOperations
    {
        /// <inheritdoc/>
        public string GetOrientation() => Landscape;
    }

    /// <summary>Provides a logging category for helper tests.</summary>
    private sealed class LoggerHost : IEnableLogger;
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;
using ReactiveUI.Tests.Utilities.Logging;

namespace ReactiveUI.Tests.Mixins;

/// <summary>Checks the original prefix, logged notifications and typed error recovery.</summary>
public partial class ObservableLoggingMixinTests
{
    /// <summary>Logging does not alter values or completion and records each notification.</summary>
    /// <returns>A task that checks the output sequence and the number of log entries.</returns>
    [Test]
    public Task LogPreservesEveryNotification() =>
        Gen.Int.Array[1, 15].SampleSerialAsync(static async values =>
        {
            var log = CreatePropertyLogger();
            var infoBefore = log.InfoCount;
            var observer = new RecordingObserver<int>();
            using var subscription = Signal.FromEnumerable(values).Log(log, TestMessage).Subscribe(observer);

            await Assert.That(observer.Values.SequenceEqual(values)).IsTrue();
            await Assert.That(observer.Completions).IsEqualTo(1);
            await Assert.That(observer.Errors).IsEmpty();
            await Assert.That(log.InfoCount - infoBefore).IsEqualTo(values.Length + 1);
        });

    /// <summary>Only matching failures use the fallback, and values before the failure are retained.</summary>
    /// <returns>A task that checks the fallback or untouched error against the generated case.</returns>
    [Test]
    public Task LoggedCatchRecoversOnlyTheSelectedExceptionType() =>
        Gen.Select(Gen.Int.Array[1, 15], Gen.Int.Array[0, 15], Gen.Bool).SampleSerialAsync(static async sample =>
        {
            var (prefix, fallback, matches) = sample;
            using var source = new Signal<int>();
            var log = CreatePropertyLogger();
            var observer = new RecordingObserver<int>();
            Exception error = matches ? new InvalidOperationException("Matching.") : new ArgumentException("Unmatched.");
            Exception? handled = null;
            using var subscription = source.LoggedCatch<int, TestEnableLogger, InvalidOperationException>(
                log,
                ex =>
                {
                    handled = ex;
                    return Signal.FromEnumerable(fallback);
                }).Subscribe(observer);
            foreach (var value in prefix)
            {
                source.OnNext(value);
            }

            source.OnError(error);
            await Assert.That(observer.Values.SequenceEqual(matches ? prefix.Concat(fallback) : prefix)).IsTrue();
            await Assert.That(ReferenceEquals(handled, matches ? error : null)).IsTrue();
            await Assert.That(observer.Errors.SequenceEqual(matches ? [] : [error])).IsTrue();
            await Assert.That(observer.Completions).IsEqualTo(matches ? 1 : 0);
        });

    /// <summary>Gets the logger installed for this test.</summary>
    /// <returns>The logger that counts observable notifications.</returns>
    /// <exception cref="InvalidOperationException">The test executor did not supply a logger.</exception>
    private static TestEnableLogger CreatePropertyLogger() =>
        new(TestContext.Current?.GetTestLogger() ?? throw new InvalidOperationException("The logging executor did not provide a test logger."));
}

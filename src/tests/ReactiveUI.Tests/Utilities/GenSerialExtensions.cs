// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Utilities;

/// <summary>Runs property checks one sample at a time for tests that drive global state such as a shared virtual scheduler.</summary>
public static class GenSerialExtensions
{
    /// <summary>Provides serial sampling for a generator.</summary>
    /// <typeparam name="T">The generated type.</typeparam>
    /// <param name="gen">The generator.</param>
    extension<T>(Gen<T> gen)
    {
        /// <summary>Samples the generator on a single thread so samples never overlap.</summary>
        /// <param name="assert">The check run against each sample.</param>
        /// <returns>A task that completes when every sample has been checked.</returns>
        public Task SampleSerialAsync(Func<T, Task> assert) => gen.SampleAsync(assert, threads: 1);
    }
}

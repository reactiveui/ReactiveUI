// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Builder.Tests;

/// <summary>Checks the one-time publication of cache limits.</summary>
[NotInParallel]
public class RxCacheSizeTests
{
    /// <summary>Defaults apply before setup, while the first explicitly published pair wins after reset.</summary>
    /// <returns>A task that checks the default path and the generated limits.</returns>
    [Test]
    public Task FirstPublishedCacheLimitsAreRetained() =>
        Gen.Select(Gen.Int[1, 1000], Gen.Int[1, 1000]).Array[2, 15].SampleAsync(
            static async sizes =>
            {
                const int DefaultSmall = 64;
                const int DefaultBig = 256;
                RxCacheSize.ResetForTesting();
                try
                {
                    await Assert.That(RxCacheSize.SmallCacheLimit).IsEqualTo(DefaultSmall);
                    await Assert.That(RxCacheSize.BigCacheLimit).IsEqualTo(DefaultBig);
                    RxCacheSize.ResetForTesting();

                    var (expectedSmall, expectedBig) = sizes[0];
                    foreach (var (small, big) in sizes)
                    {
                        RxCacheSize.Initialize(small, big);
                        await Assert.That(RxCacheSize.SmallCacheLimit).IsEqualTo(expectedSmall);
                        await Assert.That(RxCacheSize.BigCacheLimit).IsEqualTo(expectedBig);
                    }
                }
                finally
                {
                    RxCacheSize.ResetForTesting();
                }
            },
            threads: 1);
}

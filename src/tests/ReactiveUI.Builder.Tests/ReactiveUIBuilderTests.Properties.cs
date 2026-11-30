// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Splat;

namespace ReactiveUI.Builder.Tests;

/// <summary>Checks cache size arguments accepted by the ReactiveUI builder.</summary>
public class ReactiveUIBuilderTests
{
    /// <summary>Only positive cache sizes are accepted, and the exception names the invalid parameter.</summary>
    /// <returns>A task that checks both cache size parameters.</returns>
    [Test]
    public Task CacheSizesValidateBothLimits() =>
        Gen.Select(Gen.Int[1, int.MaxValue], Gen.Int[1, int.MaxValue], Gen.Int[int.MinValue, 0])
            .SampleAsync(static async (small, big, invalid) =>
            {
                using var resolver = new ModernDependencyResolver();
                var builder = new ReactiveUIBuilder(resolver, resolver);
                await Assert.That(builder.WithCacheSizes(small, big)).IsSameReferenceAs(builder);

                var invalidSmall = await Assert.That(() => builder.WithCacheSizes(invalid, big)).Throws<ArgumentOutOfRangeException>();
                var invalidBig = await Assert.That(() => builder.WithCacheSizes(small, invalid)).Throws<ArgumentOutOfRangeException>();
                await Assert.That(invalidSmall?.ParamName).IsEqualTo("smallCacheLimit");
                await Assert.That(invalidBig?.ParamName).IsEqualTo("bigCacheLimit");
            });
}

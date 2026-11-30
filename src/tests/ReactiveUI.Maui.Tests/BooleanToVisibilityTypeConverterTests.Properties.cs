// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.Maui;

namespace ReactiveUI.Maui.Tests;

/// <summary>Checks boolean and visibility conversion with flags and unrecognized hints.</summary>
public class BooleanToVisibilityTypeConverterTests
{
    /// <summary>The visibility flags select the expected enum value and preserve the boolean on round trip.</summary>
    /// <returns>A task that verifies both conversion directions.</returns>
    [Test]
    public Task BooleanVisibilityRoundTripsWithUnknownAndKnownHints() =>
        Gen.Select(Gen.Bool, Gen.Int, Gen.Bool).SampleAsync(static async (input, bits, useEnumHint) =>
        {
            var hint = useEnumHint ? (BooleanToVisibilityHint)bits : BooleanToVisibilityHint.None;
            var conversionHint = useEnumHint ? hint : (object)bits;
            var hiddenValue = (hint & BooleanToVisibilityHint.UseHidden) != 0 ? Visibility.Hidden : Visibility.Collapsed;
            var visible = input ^ ((hint & BooleanToVisibilityHint.Inverse) != 0);
            var forward = new BooleanToVisibilityTypeConverter();
            var backward = new VisibilityToBooleanTypeConverter();

            await Assert.That(forward.GetAffinityForObjects()).IsEqualTo(BindingAffinity.DefaultInternalTypeConverter);
            await Assert.That(forward.TryConvert(input, conversionHint, out var visibility)).IsTrue();
            await Assert.That(visibility).IsEqualTo(visible ? Visibility.Visible : hiddenValue);
            await Assert.That(backward.TryConvert(visibility, conversionHint, out var roundTrip)).IsTrue();
            await Assert.That(roundTrip).IsEqualTo(input);
        });
}

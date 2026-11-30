// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using Microsoft.Maui;

namespace ReactiveUI.Maui.Tests;

/// <summary>Checks classification of known and unknown visibility values.</summary>
public class VisibilityToBooleanTypeConverterTests
{
    /// <summary>Only Visible is true by default, including when the input is not a defined enum value.</summary>
    /// <returns>A task that checks normal and inverse conversion.</returns>
    [Test]
    public Task VisibilityClassificationMatchesTheVisibleConstant() =>
        Gen.Select(Gen.Int, Gen.Bool).SampleAsync(static async (numeric, invert) =>
        {
            var converter = new VisibilityToBooleanTypeConverter();
            var hint = invert ? BooleanToVisibilityHint.Inverse : BooleanToVisibilityHint.None;
            await Assert.That(converter.GetAffinityForObjects()).IsEqualTo(BindingAffinity.DefaultInternalTypeConverter);
            foreach (var visibility in Enum.GetValues<Visibility>().Append((Visibility)numeric))
            {
                await Assert.That(converter.TryConvert(visibility, hint, out var actual)).IsTrue();
                await Assert.That(actual).IsEqualTo((visibility == Visibility.Visible) ^ invert);
            }
        });
}

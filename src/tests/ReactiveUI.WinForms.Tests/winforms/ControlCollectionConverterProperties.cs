// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.WinForms.Tests.Winforms;

/// <summary>Runs the same binding model against both WinForms control collection converters.</summary>
internal static class ControlCollectionConverterProperties
{
    /// <summary>Checks generated source and target types against a known list of accepted enumerable types.</summary>
    /// <param name="converter">The converter under test.</param>
    /// <param name="collectionType">The supported control collection type.</param>
    /// <returns>A task that checks the affinity.</returns>
    internal static Task AffinityMatchesSupportedTypesAsync(ISetMethodBindingConverter converter, Type collectionType) =>
        Gen.Select(
            Gen.OneOf(
                ((Type?)typeof(List<Button>), true),
                (typeof(Label[]), true),
                (typeof(Button), false),
                (typeof(List<Control>), false),
                (typeof(List<int>), false),
                (null, false)),
            Gen.OneOf(collectionType, typeof(string), (Type?)null))
            .SampleAsync(async (source, target) =>
            {
                const int SupportedAffinity = 10;
                var (sourceType, supported) = source;
                var expected = supported && target == collectionType ? SupportedAffinity : 0;
                await Assert.That(converter.GetAffinityForObjects(sourceType, target)).IsEqualTo(expected);
            });

    /// <summary>Checks one replacement in an isolated panel.</summary>
    /// <typeparam name="TPanel">The control that owns the target collection.</typeparam>
    /// <param name="converter">The converter under test.</param>
    /// <param name="count">The number of new controls.</param>
    /// <returns>Whether the target matches the generated input.</returns>
    internal static bool ReplacesContentInOrder<TPanel>(ISetMethodBindingConverter converter, int count)
        where TPanel : Panel, new()
    {
        using var panel = new TPanel();
        using var previous = new Label();
        panel.Controls.Add(previous);
        var buttons = Enumerable.Range(0, count).Select(static _ => new Button()).ToArray();
        var result = converter.PerformSet(panel.Controls, buttons, null);
        return ReferenceEquals(result, panel.Controls) && panel.Controls.Cast<Control>().SequenceEqual(buttons);
    }
}

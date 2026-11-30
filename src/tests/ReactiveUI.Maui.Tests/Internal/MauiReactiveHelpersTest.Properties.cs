// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Maui.Internal;

namespace ReactiveUI.Maui.Tests.Internal;

/// <summary>Checks the filtering and lifetime of MAUI property-change observables.</summary>
public sealed partial class MauiReactiveHelpersTest
{
    /// <summary>Only exact property names and wildcard notifications emit, until disposal.</summary>
    /// <returns>A task that checks the initial value and each generated property notification.</returns>
    [Test]
    public Task PropertyPulsesAndValuesMatchOrdinalNameFilter() =>
        Gen.Select(Gen.OneOf((string?)null, string.Empty, nameof(TestViewModel.Name), "name", "Other"), Gen.Int)
            .Array[1, 25].SampleAsync(static async notifications =>
            {
                var model = new TestViewModel();
                var pulses = 0;
                var current = 0;
                var values = new List<int>();
                var expected = new List<int> { current };
                using (MauiReactiveHelpers.CreatePropertyChangedPulse(model, nameof(TestViewModel.Name)).Subscribe(_ => pulses++))
                using (MauiReactiveHelpers.CreatePropertyValueObservable(model, nameof(TestViewModel.Name), () => current).Subscribe(values.Add))
                {
                    foreach (var (propertyName, next) in notifications)
                    {
                        current = next;
                        model.OnPropertyChanged(propertyName);
                        if (string.IsNullOrEmpty(propertyName) || propertyName == nameof(TestViewModel.Name))
                        {
                            expected.Add(current);
                        }
                    }
                }

                model.Name = "Detached";
                await Assert.That(pulses).IsEqualTo(expected.Count - 1);
                await Assert.That(values.SequenceEqual(expected)).IsTrue();
            });
}

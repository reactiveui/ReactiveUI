// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Platforms.Apple;

/// <summary>Checks formatting and marking of collection updates.</summary>
public class UpdateTests
{
    /// <summary>Formatting uses the action prefix and invariant digits without including the duplicate marker.</summary>
    /// <returns>A task that checks inserts and deletes with the generated index.</returns>
    [Test]
    public Task UpdateTextIsCultureInvariant() =>
        Gen.Int.SampleAsync(static async index =>
        {
            var originalCulture = System.Globalization.CultureInfo.CurrentCulture;
            try
            {
                System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ar-EG");
                var formattedIndex = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                var addition = Update.CreateAdd(index);
                var deletion = Update.CreateDelete(index);

                await Assert.That(addition.ToString()).IsEqualTo($"A{formattedIndex}");
                await Assert.That(deletion.ToString()).IsEqualTo($"D{formattedIndex}");
                await Assert.That(addition.AsDuplicate().ToString()).IsEqualTo(addition.ToString());
                await Assert.That(deletion.AsDuplicate().IsDuplicate).IsTrue();
                await Assert.That(deletion.IsDuplicate).IsFalse();
            }
            finally
            {
                System.Globalization.CultureInfo.CurrentCulture = originalCulture;
            }
        });
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.WinForms.Tests.Winforms;

/// <summary>Checks the table converter's accepted binding types and replacement order.</summary>
public partial class TableContentSetMethodBindingConverterTests
{
    /// <summary>Only enumerables of control subclasses receive affinity for a table control collection.</summary>
    /// <returns>A task that checks supported and rejected type pairs.</returns>
    [Test]
    public Task TableAffinityMatchesSupportedTypes() =>
        ControlCollectionConverterProperties.AffinityMatchesSupportedTypesAsync(new TableContentSetMethodBindingConverter(), typeof(TableLayoutControlCollection));

    /// <summary>Setting table content replaces every previous control in source order.</summary>
    /// <returns>A task that checks control replacement on the WinForms thread.</returns>
    [Test]
    public async Task PerformSetReplacesTableContentInSourceOrder() =>
        await Assert.That(static () => Gen.Int[0, 8].Sample(
            static count => ControlCollectionConverterProperties.ReplacesContentInOrder<TableLayoutPanel>(new TableContentSetMethodBindingConverter(), count),
            threads: 1)).ThrowsNothing();
}

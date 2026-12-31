// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Tests.WinUI.Mocks;

/// <summary>The view registered for <see cref="PlainTestViewModel"/> under a contract.</summary>
/// <remarks>Kept out of the generated view lookup, which holds PlainTestView for this view model.</remarks>
[ExcludeFromViewRegistration]
public class ContractPlainTestView : IViewFor<PlainTestViewModel>
{
    /// <inheritdoc/>
    object? IViewFor.ViewModel
    {
        get => ViewModel;
        set => ViewModel = (PlainTestViewModel?)value;
    }

    /// <inheritdoc/>
    public PlainTestViewModel? ViewModel { get; set; }
}

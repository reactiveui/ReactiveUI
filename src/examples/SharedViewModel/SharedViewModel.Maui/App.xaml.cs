// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace SharedViewModel.Maui;

/// <summary>Hosts the platform application's feedback view.</summary>
[System.Diagnostics.DebuggerDisplay("App Windows = {Windows.Count}")]
public partial class App : Application
{
    /// <summary>Initializes a new instance of the App class.</summary>
    public App() => InitializeComponent();

    /// <inheritdoc/>
    protected override Window CreateWindow(IActivationState? activationState) => new(new AppShell());
}

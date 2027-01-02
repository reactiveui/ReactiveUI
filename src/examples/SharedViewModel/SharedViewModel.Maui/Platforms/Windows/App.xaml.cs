// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace SharedViewModel.Maui.WinUI;

/// <summary>Hosts the MAUI application in WinUI.</summary>
[System.Diagnostics.DebuggerDisplay("MAUI Windows application")]
public partial class App : MauiWinUIApplication
{
    /// <summary>Initializes a new instance of the App class.</summary>
    public App() => InitializeComponent();

    /// <inheritdoc/>
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

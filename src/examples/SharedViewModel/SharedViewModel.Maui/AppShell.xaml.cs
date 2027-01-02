// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace SharedViewModel.Maui;

/// <summary>Provides the navigation shell for the MAUI feedback view.</summary>
[System.Diagnostics.DebuggerDisplay("AppShell CurrentPage = {CurrentPage}")]
public partial class AppShell : Shell
{
    /// <summary>Initializes a new instance of the AppShell class.</summary>
    public AppShell() => InitializeComponent();
}

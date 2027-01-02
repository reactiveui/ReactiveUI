// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Android.App;
using Android.Runtime;

namespace SharedViewModel.Maui;

/// <summary>Creates the MAUI application for the Android runtime.</summary>
[Application]
public class MainApplication : MauiApplication
{
    /// <summary>Initializes a new instance of the MainApplication class.</summary>
    /// <param name="handle">The native application handle supplied by Android.</param>
    /// <param name="ownership">The runtime's handle ownership policy.</param>
    public MainApplication(IntPtr handle, JniHandleOwnership ownership)
        : base(handle, ownership)
    {
    }

    /// <inheritdoc/>
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}

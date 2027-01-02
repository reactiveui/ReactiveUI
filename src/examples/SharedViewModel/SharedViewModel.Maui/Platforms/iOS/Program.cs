// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using UIKit;

namespace SharedViewModel.Maui;

/// <summary>Starts the platform feedback application.</summary>
public static class Program
{
    /// <summary>Starts the platform application.</summary>
    /// <param name="args">The command-line arguments.</param>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}

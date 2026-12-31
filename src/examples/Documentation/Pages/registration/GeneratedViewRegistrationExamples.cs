// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Documentation.Registration;

/// <summary>
/// Shows compile-time view registration via <c>[RegisterView]</c>, replacing reflection-based assembly scanning with
/// trim- and Native AOT-safe generated code. The generated code adds the marked views to the view locator when the
/// assembly loads, so there is nothing to call.
/// </summary>
public static class GeneratedViewRegistrationExamples
{
    /// <summary>Asks the view locator for the default view and for the contracted singleton view.</summary>
    public static void RegisterViewsWithSourceGenerator()
    {
        IViewLocator locator = ViewLocator.GetCurrent();
        GeneratedPlaylistViewModel viewModel = new();

        IViewFor? defaultView = locator.ResolveView(viewModel);
        IViewFor? firstCompact = locator.ResolveView(viewModel, "compact");
        IViewFor? secondCompact = locator.ResolveView(viewModel, "compact");

        Console.WriteLine(defaultView?.GetType().Name);
        Console.WriteLine(firstCompact?.GetType().Name);
        Console.WriteLine(ReferenceEquals(firstCompact, secondCompact));

        // Output:
        // GeneratedPlaylistView
        // GeneratedCompactPlaylistView
        // True
    }
}

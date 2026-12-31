// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Maui;

namespace ReactiveUI.Documentation.PlatformMaui;

/// <summary>A <see cref="ReactiveTitleBar{TViewModel}"/> for the recipe book desktop window.</summary>
/// <remarks>The app builds this itself, so the generated view lookup leaves it out.</remarks>
[ExcludeFromViewRegistration]
[System.Diagnostics.DebuggerDisplay("RecipeTitleBar")]
public sealed class RecipeTitleBar : ReactiveTitleBar<RecipeBookScreen>;

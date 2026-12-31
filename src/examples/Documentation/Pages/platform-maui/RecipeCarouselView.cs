// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Maui;

namespace ReactiveUI.Documentation.PlatformMaui;

/// <summary>A <see cref="ReactiveCarouselView{TViewModel}"/> that swipes through the recipe list.</summary>
/// <remarks>RecipeListContentView is the generated view for RecipeListViewModel, and only one view per contract can be.</remarks>
[ExcludeFromViewRegistration]
[System.Diagnostics.DebuggerDisplay("RecipeCarouselView")]
public sealed class RecipeCarouselView : ReactiveCarouselView<RecipeListViewModel>;

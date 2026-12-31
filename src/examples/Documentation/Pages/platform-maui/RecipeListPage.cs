// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Maui;

namespace ReactiveUI.Documentation.PlatformMaui;

/// <summary>The view for <see cref="RecipeListViewModel"/>. The view locator finds it because it implements <see cref="IViewFor{T}"/>.</summary>
/// <remarks>RecipeListContentView is the generated view for RecipeListViewModel, and only one view per contract can be.</remarks>
[ExcludeFromViewRegistration]
[System.Diagnostics.DebuggerDisplay("RecipeListPage")]
public sealed class RecipeListPage : ReactiveContentPage<RecipeListViewModel>;

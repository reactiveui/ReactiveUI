// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using ReactiveUI.Reactive.Blazor;
using SharedViewModel.ViewModels;

namespace SharedViewModel.Blazor.Views;

/// <summary>Displays and binds the shared feedback form on this platform.</summary>
public partial class FeedbackView : ReactiveInjectableComponentBase<FeedbackViewModel>
{
    /// <summary>Initializes a new instance of the FeedbackView class.</summary>
    public FeedbackView() => this.WhenActivated();
}

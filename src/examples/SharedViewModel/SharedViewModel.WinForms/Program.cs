// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;
using System.Windows.Forms;
using ReactiveUI.Reactive.Builder;
using SharedViewModel.Services;
using SharedViewModel.ViewModels;
using SharedViewModel.WinForms.Services;
using SharedViewModel.WinForms.Views;

namespace SharedViewModel.WinForms;

/// <summary>Starts the platform feedback application.</summary>
public static class Program
{
    /// <summary>Starts the platform application.</summary>
    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        _ = RxAppBuilder.CreateReactiveUIBuilder().WithWinForms().BuildApp();
        using var viewModel = new FeedbackViewModel(new WinFormsSender(), new Clock());
        using var view = new FeedbackView { ViewModel = viewModel };
        Application.Run(view);
    }
}

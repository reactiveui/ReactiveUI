// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows;
using ReactiveUI.Reactive.Builder;
using SharedViewModel.Services;
using SharedViewModel.ViewModels;
using SharedViewModel.Wpf.Services;
using SharedViewModel.Wpf.Views;

namespace SharedViewModel.Wpf;

/// <summary>Hosts the platform application's feedback view.</summary>
public partial class App : Application
{
    /// <inheritdoc/>
    protected override void OnStartup(StartupEventArgs e)
    {
        _ = RxAppBuilder.CreateReactiveUIBuilder().WithWpf().BuildApp();
        var viewModel = new FeedbackViewModel(new WpfSender(), new Clock());
        var view = new FeedbackView { ViewModel = viewModel };
        view.Closed += (_, _) => viewModel.Dispose();
        view.Show();
        base.OnStartup(e);
    }
}

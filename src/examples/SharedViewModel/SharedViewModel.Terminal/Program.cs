// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Reactive.Concurrency;
using ReactiveUI.Reactive.Builder;
using SharedViewModel.Services;
using SharedViewModel.Terminal.Services;
using SharedViewModel.Terminal.Views;
using SharedViewModel.ViewModels;

namespace SharedViewModel.Terminal;

/// <summary>Starts the platform feedback application.</summary>
public static class Program
{
    /// <summary>Starts the platform application.</summary>
    /// <param name="args">The command-line arguments.</param>
    public static void Main(string[] args)
    {
        using var application = Application.Create();
        _ = application.Init();
        _ = RxAppBuilder.CreateReactiveUIBuilder().WithCoreServices().BuildApp();
        RxSchedulers.MainThreadScheduler = new TerminalScheduler(application);
        RxSchedulers.TaskpoolScheduler = TaskPoolScheduler.Default;
        using var viewModel = new FeedbackViewModel(new TerminalSender(), new Clock());
        using var view = new FeedbackView(viewModel);
        _ = application.Run(view);
    }
}

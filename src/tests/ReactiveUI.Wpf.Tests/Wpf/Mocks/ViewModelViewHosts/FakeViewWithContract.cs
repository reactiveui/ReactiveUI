// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Windows;
using UserControl = System.Windows.Controls.UserControl;

namespace ReactiveUI.Tests.Wpf.Mocks.ViewModelViewHosts;

/// <summary>Container for mock views and a view model used by view-host contract resolution tests.</summary>
public static class FakeViewWithContract
{
    /// <summary>The contract name for <see cref="ViewA"/>.</summary>
    internal const string ContractA = "ContractA";

    /// <summary>The contract name for <see cref="ViewB"/>.</summary>
    internal const string ContractB = "ContractB";

    /// <summary>A mock view model shared by the contract views.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Major Code Smell", "SST1436:Classes should not be empty", Justification = "Marker type for tests.")]
    public sealed class MyViewModel : ReactiveObject;

    /// <summary>Used as the default view with no contracted.</summary>
    public sealed class View0 : UserControl, IViewFor<MyViewModel>
    {
        /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(MyViewModel), typeof(View0), new(null));

        /// <summary>Gets or sets the ViewModel.</summary>
        public MyViewModel? ViewModel
        {
            get => (MyViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        /// <inheritdoc/>
        object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (MyViewModel?)value; }
    }

    /// <summary>The view with ContractA.</summary>
    /// <remarks>Kept out of the generated view lookup, which holds View0 for this view model.</remarks>
    [ExcludeFromViewRegistration]
    public sealed class ViewA : UserControl, IViewFor<MyViewModel>
    {
        /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(MyViewModel), typeof(ViewA), new(null));

        /// <summary>Gets or sets the ViewModel.</summary>
        public MyViewModel? ViewModel
        {
            get => (MyViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        /// <inheritdoc/>
        object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (MyViewModel?)value; }
    }

    /// <summary>The view as ContractB.</summary>
    /// <remarks>Kept out of the generated view lookup, which holds View0 for this view model.</remarks>
    [ExcludeFromViewRegistration]
    public sealed class ViewB : UserControl, IViewFor<MyViewModel>
    {
        /// <summary>Identifies the <see cref="ViewModel"/> dependency property.</summary>
        public static readonly DependencyProperty ViewModelProperty =
            DependencyProperty.Register(nameof(ViewModel), typeof(MyViewModel), typeof(ViewB), new(null));

        /// <summary>Gets or sets the ViewModel.</summary>
        public MyViewModel? ViewModel
        {
            get => (MyViewModel)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        /// <inheritdoc/>
        object? IViewFor.ViewModel { get => ViewModel; set => ViewModel = (MyViewModel?)value; }
    }
}

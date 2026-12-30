// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using TUnit.Core.Executors;

namespace ReactiveUI.WinForms.Tests.Winforms;

/// <summary>Tests for <see cref="ReactiveForm{TViewModel}"/>.</summary>
[NotInParallel]
[TestExecutor<WinFormsTestExecutor>]
public class ReactiveFormTest
{
    /// <summary>Tests that ReactiveForm is a Windows Form.</summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [Test]
    public async Task Constructor_CreatesForm()
    {
        using var form = new ReactiveForm<TestViewModel>();

        await Assert.That(form).IsAssignableTo<Form>();
    }

    /// <summary>Tests that the strongly typed view model can be set and retrieved.</summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [Test]
    public async Task ViewModel_CanBeSetAndRetrieved()
    {
        using var form = new ReactiveForm<TestViewModel>();
        var viewModel = new TestViewModel();

        form.ViewModel = viewModel;

        await Assert.That(form.ViewModel).IsSameReferenceAs(viewModel);
    }

    /// <summary>Tests that the non-generic view contract shares the strongly typed view model.</summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation.</returns>
    [Test]
    public async Task IViewForViewModel_SharesTypedViewModel()
    {
        using var form = new ReactiveForm<TestViewModel>();
        IViewFor view = form;
        var viewModel = new TestViewModel();

        view.ViewModel = viewModel;

        using (Assert.Multiple())
        {
            await Assert.That(form.ViewModel).IsSameReferenceAs(viewModel);
            await Assert.That(view.ViewModel).IsSameReferenceAs(viewModel);
        }
    }

    /// <summary>Test view model for testing.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Minor Code Smell", "SST1436:Classes should not be empty", Justification = "Marker type for tests.")]
    private sealed class TestViewModel;
}

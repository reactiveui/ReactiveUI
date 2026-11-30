// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Blazor.Tests;

/// <summary>Checks render and subscription lifetimes across sequences of view model changes.</summary>
public partial class ViewModelReactivitySinkTests
{
    /// <summary>Operations on the component or one of its two view models.</summary>
    private enum ViewModelOperation
    {
        /// <summary>Assign the first view model.</summary>
        AssignFirst = 0,

        /// <summary>Assign the second view model.</summary>
        AssignSecond = 1,

        /// <summary>Clear the view model.</summary>
        Clear = 2,

        /// <summary>Raise a property change on the first view model.</summary>
        NotifyFirst = 3,

        /// <summary>Raise a property change on the second view model.</summary>
        NotifySecond = 4,

        /// <summary>Reannounce the component's view model.</summary>
        Reannounce = 5,

        /// <summary>Announce an unrelated component property.</summary>
        NotifyComponent = 6,
    }

    /// <summary>Only the current view model can render, even across clears, reassignments, and disposal.</summary>
    /// <returns>A task that compares the render and handler counts to the model.</returns>
    [Test]
    public Task NotificationScriptRendersOnlyForCurrentViewModel() =>
        Gen.Enum<ViewModelOperation>().Array[1, 30].SampleAsync(static async operations =>
        {
            var models = new[] { new ViewModelStub(), new ViewModelStub() };
            var component = new ComponentStub { ViewModel = models[0] };
            var actualRenders = 0;
            var expectedRenders = 0;
            var current = 0;
            var sink = CreateSink(component, () => actualRenders++);
            foreach (var operation in operations.Append(ViewModelOperation.Clear).Append(ViewModelOperation.AssignFirst))
            {
                switch (operation)
                {
                    case ViewModelOperation.AssignFirst or ViewModelOperation.AssignSecond:
                        {
                            current = operation == ViewModelOperation.AssignFirst ? 0 : 1;
                            component.ViewModel = models[current];
                            expectedRenders++;
                            break;
                        }

                    case ViewModelOperation.Clear:
                        {
                            current = -1;
                            component.ViewModel = null;
                            break;
                        }

                    case ViewModelOperation.NotifyFirst or ViewModelOperation.NotifySecond:
                        {
                            var modelIndex = operation == ViewModelOperation.NotifyFirst ? 0 : 1;
                            models[modelIndex].RaisePropertyChanged(ObservedPropertyName);
                            expectedRenders += modelIndex == current ? 1 : 0;
                            break;
                        }

                    default:
                        {
                            var reannounce = operation == ViewModelOperation.Reannounce;
                            component.RaisePropertyChanged(reannounce ? ViewModelPropertyName : ObservedPropertyName);
                            expectedRenders += reannounce && current >= 0 ? 1 : 0;
                            break;
                        }
                }

                await Assert.That(actualRenders).IsEqualTo(expectedRenders);
                for (var i = 0; i < models.Length; i++)
                {
                    await Assert.That(models[i].AttachCount - models[i].DetachCount).IsEqualTo(i == current ? 1 : 0);
                }
            }

            sink.Dispose();
            sink.Dispose();
            component.ViewModel = models[1];
            foreach (var model in models)
            {
                model.RaisePropertyChanged(ObservedPropertyName);
                await Assert.That(model.DetachCount).IsEqualTo(model.AttachCount);
            }

            await Assert.That(component.DetachCount).IsEqualTo(1);
            await Assert.That(actualRenders).IsEqualTo(expectedRenders);
        });
}

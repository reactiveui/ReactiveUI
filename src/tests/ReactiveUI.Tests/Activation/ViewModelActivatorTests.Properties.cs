// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Activation;

/// <summary>Checks that activation lifetimes track the reference count.</summary>
public partial class ViewModelActivatorTests
{
    /// <summary>Changes made to the activation reference count.</summary>
    private enum ActivationOperation
    {
        /// <summary>Retain an activation reference.</summary>
        Activate = 0,

        /// <summary>Release an activation reference through its handle.</summary>
        DisposeHandle = 1,

        /// <summary>Release an activation reference directly.</summary>
        Deactivate = 2,

        /// <summary>Reset all activation references.</summary>
        ForceDeactivate = 3,
    }

    /// <summary>Only the first activation runs the block, and the last deactivation releases it.</summary>
    /// <returns>A task that checks each transition against a reference-count model.</returns>
    [Test]
    public Task ActivationTransitionsFollowReferenceCount() =>
        Gen.Select(Gen.Enum<ActivationOperation>(), Gen.Int[0, 1000]).Array[1, 40].SampleAsync(static async operations =>
        {
            using var activator = new ViewModelActivator();
            var activations = 0;
            var deactivations = 0;
            var blockRuns = 0;
            var blockDisposals = new System.Runtime.CompilerServices.StrongBox<int>();
            var expectedActivations = 0;
            var expectedDeactivations = 0;
            var refs = 0;
            var released = new HashSet<int>();
            var handles = new List<IDisposable>();
            using var activate = activator.Activated.Subscribe(_ => activations++);
            using var deactivate = activator.Deactivated.Subscribe(_ => deactivations++);
            activator.AddActivationBlock(() =>
            {
                blockRuns++;
                return [Scope.Create(blockDisposals, static count => count.Value++)];
            });

            foreach (var (operation, seed) in operations.Prepend((ActivationOperation.Activate, 0)))
            {
                var wasActive = refs > 0;
                if (operation == ActivationOperation.Activate)
                {
                    handles.Add(activator.Activate());
                    refs++;
                    expectedActivations += wasActive ? 0 : 1;
                }
                else if (operation == ActivationOperation.ForceDeactivate)
                {
                    activator.Deactivate(ignoreRefCount: true);
                    refs = 0;
                }
                else if (operation == ActivationOperation.Deactivate)
                {
                    activator.Deactivate();
                    refs = Math.Max(0, refs - 1);
                }
                else
                {
                    var index = seed % handles.Count;
                    handles[index].Dispose();
                    refs = released.Add(index) ? Math.Max(0, refs - 1) : refs;
                }

                expectedDeactivations += operation == ActivationOperation.ForceDeactivate || (wasActive && refs == 0) ? 1 : 0;
                await Assert.That(activations).IsEqualTo(expectedActivations);
                await Assert.That(deactivations).IsEqualTo(expectedDeactivations);
                await Assert.That(blockRuns).IsEqualTo(expectedActivations);
                await Assert.That(blockDisposals.Value).IsEqualTo(expectedActivations - (refs > 0 ? 1 : 0));
            }
        });
}

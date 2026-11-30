// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;

namespace ReactiveUI.Tests.ChangeSets;

/// <summary>Checks count-change detection and filtering over a stream of batches.</summary>
public class ChangeSetMixinsTests
{
    /// <summary>Only batches containing an add or remove pass through, in order, and the terminal event passes unchanged.</summary>
    /// <returns>A task that compares both APIs with the same plain reason predicate.</returns>
    [Test]
    public Task CountChangeFilterMatchesAddOrRemovePredicate() =>
        Gen.Select(Gen.Enum<ReactiveChangeReason>().Array[0, 5].Array[1, 15], Gen.Bool).SampleAsync(static async (batches, fail) =>
        {
            using var source = new Signal<IReactiveChangeSet<int>>();
            var observer = new RecordingObserver<IReactiveChangeSet<int>>();
            using var subscription = source.WhenCountChanged().Subscribe(observer);
            var expected = new List<IReactiveChangeSet<int>>();
            foreach (var reasons in batches)
            {
                var changes = reasons.Select(static reason => new ReactiveChange<int>(reason, 0, default, 0, -1)).ToList();
                var batch = new ReactiveChangeSet<int>(changes);
                var matches = Array.Exists(reasons, static reason => reason is ReactiveChangeReason.Add or ReactiveChangeReason.Remove);
                await Assert.That(batch.CountHasChanged()).IsEqualTo(matches);
                source.OnNext(batch);
                if (matches)
                {
                    expected.Add(batch);
                }
            }

            var error = new InvalidOperationException("Change stream failed.");
            if (fail)
            {
                source.OnError(error);
            }
            else
            {
                source.OnCompleted();
            }

            await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            await Assert.That(observer.Errors.SequenceEqual(fail ? [error] : [])).IsTrue();
            await Assert.That(observer.Completions).IsEqualTo(fail ? 0 : 1);
        });
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Specialized;
using CsCheck;

namespace ReactiveUI.Tests.ChangeSets;

/// <summary>Tests the collection notification event bridge.</summary>
public class CollectionChangedExtensionsTests
{
    /// <summary>The observable forwards each event's identity until its subscription is disposed.</summary>
    /// <returns>A task that checks the received notifications.</returns>
    [Test]
    public Task CollectionNotificationsPreserveSenderAndArguments() =>
        Gen.Int.Array[1, 20].SampleAsync(static async items =>
        {
            var source = new ObservableCollection<int>();
            var events = new List<NotifyCollectionChangedEventArgs>();
            var received = new List<CollectionChanged>();
            source.CollectionChanged += (_, args) => events.Add(args);
            using (source.ObserveCollectionChanges().Subscribe(received.Add))
            {
                foreach (var item in items)
                {
                    source.Add(item);
                }
            }

            source.Clear();

            await Assert.That(received.Count).IsEqualTo(items.Length);
            for (var i = 0; i < items.Length; i++)
            {
                await Assert.That(received[i].Sender).IsSameReferenceAs(source);
                await Assert.That(received[i].EventArgs).IsSameReferenceAs(events[i]);
            }
        });
}

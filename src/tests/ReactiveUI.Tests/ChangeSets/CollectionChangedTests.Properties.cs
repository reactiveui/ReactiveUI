// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Specialized;
using CsCheck;

namespace ReactiveUI.Tests.ChangeSets;

/// <summary>Tests equality of collection notifications.</summary>
public class CollectionChangedTests
{
    /// <summary>Equal notifications share both references, not just equivalent values.</summary>
    /// <returns>A task that checks all equality surfaces and the hash agreement.</returns>
    [Test]
    public Task EqualityRequiresTheSameSenderAndEventArguments() =>
        Gen.Int.SampleAsync(static async item =>
        {
            var sender = new object();
            var args = new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, item);
            var left = new CollectionChanged(sender, args);
            var same = new CollectionChanged(sender, args);
            var otherSender = new CollectionChanged(null, args);
            var otherArgs = new CollectionChanged(sender, new(NotifyCollectionChangedAction.Add, item));

            await Assert.That(left == same).IsTrue();
            await Assert.That(left.Equals((object)same)).IsTrue();
            await Assert.That(left.GetHashCode()).IsEqualTo(same.GetHashCode());
            await Assert.That(left != otherSender).IsTrue();
            await Assert.That(left != otherArgs).IsTrue();
            await Assert.That(left.Equals(sender)).IsFalse();
        });
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Collections.Specialized;
using System.ComponentModel;

#if REACTIVE_SHIM
namespace ReactiveUI.Reactive.Winforms;
#else
namespace ReactiveUI.Winforms;
#endif

/// <summary>Provides conversions from collection-changed notifications to list-changed notifications.</summary>
internal static class ObservableCollectionChangedToListChangedExtensions
{
    /// <summary>Provides extension methods that convert <see cref="NotifyCollectionChangedEventArgs"/> to <see cref="ListChangedEventArgs"/>.</summary>
    /// <param name="ea">The collection-changed event arguments.</param>
    extension(NotifyCollectionChangedEventArgs ea)
    {
        /// <summary>Transforms a NotifyCollectionChangedEventArgs into zero or more ListChangedEventArgs.</summary>
        /// <returns>An enumerable of <see cref="ListChangedEventArgs"/>.</returns>
        internal IEnumerable<ListChangedEventArgs> AsListChangedEventArgs()
        {
            switch (ea.Action)
            {
                case NotifyCollectionChangedAction.Replace
                    when ea.NewStartingIndex >= 0 && ea.NewItems is { Count: 1 } && ea.OldItems is { Count: 1 }:
                    {
                        yield return new(ListChangedType.ItemChanged, ea.NewStartingIndex);
                        break;
                    }

                case NotifyCollectionChangedAction.Move when ea.OldStartingIndex >= 0 && ea.NewItems is { Count: 1 }:
                    {
                        yield return new(ListChangedType.ItemMoved, ea.NewStartingIndex, ea.OldStartingIndex);
                        break;
                    }

                case NotifyCollectionChangedAction.Reset or NotifyCollectionChangedAction.Replace or NotifyCollectionChangedAction.Move:
                    {
                        // ListChanged has no single item event for a range move or replacement.
                        yield return new(ListChangedType.Reset, -1);
                        break;
                    }

                case NotifyCollectionChangedAction.Remove when ea.OldItems is not null:
                    {
                        foreach (var change in TranslateRange(ListChangedType.ItemDeleted, ea.OldStartingIndex, ea.OldItems.Count))
                        {
                            yield return change;
                        }

                        break;
                    }

                case NotifyCollectionChangedAction.Add when ea.NewItems is not null:
                    {
                        foreach (var change in TranslateRange(ListChangedType.ItemAdded, ea.NewStartingIndex, ea.NewItems.Count))
                        {
                            yield return change;
                        }

                        break;
                    }

                default:
                    {
                        // Add/Remove with null items, or any future action, yields nothing.
                        break;
                    }
            }
        }
    }

    /// <summary>Converts a contiguous range to item notifications when its starting index is known.</summary>
    /// <param name="type">Whether the items were added or deleted.</param>
    /// <param name="start">The first affected index, or -1 if unknown.</param>
    /// <param name="count">The number of affected items.</param>
    /// <returns>The item notifications, or a refresh when the range cannot be located.</returns>
    private static IEnumerable<ListChangedEventArgs> TranslateRange(ListChangedType type, int start, int count)
    {
        if (count == 0)
        {
            yield break;
        }

        if (start < 0)
        {
            yield return new(ListChangedType.Reset, -1);
            yield break;
        }

        // Each deletion shifts the next item in the removed range into the same index.
        var step = type == ListChangedType.ItemDeleted ? 0 : 1;
        for (var i = 0; i < count; i++)
        {
            yield return new(type, start + (step * i));
        }
    }
}

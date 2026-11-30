// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

namespace ReactiveUI.Tests.Utilities;

/// <summary>An observer that records every notification it receives without ever throwing.</summary>
/// <typeparam name="T">The element type.</typeparam>
public sealed class RecordingObserver<T> : IObserver<T>
{
    /// <summary>Gets the values received, in order.</summary>
    public List<T> Values { get; } = [];

    /// <summary>Gets the errors received, in order.</summary>
    public List<Exception> Errors { get; } = [];

    /// <summary>Gets the number of completions received.</summary>
    public int Completions { get; private set; }

    /// <inheritdoc/>
    public void OnNext(T value) => Values.Add(value);

    /// <inheritdoc/>
    public void OnError(Exception error) => Errors.Add(error);

    /// <inheritdoc/>
    public void OnCompleted() => Completions++;
}

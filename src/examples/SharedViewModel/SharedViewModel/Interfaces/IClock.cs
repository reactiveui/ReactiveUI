// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System;

namespace SharedViewModel.Interfaces;

/// <summary>Provides observable elapsed seconds.</summary>
public interface IClock
{
    /// <summary>Gets the sequential ticks emitted by the clock.</summary>
    IObservable<long> Tick { get; }
}

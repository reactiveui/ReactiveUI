// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;

namespace SharedViewModel.Interfaces;

/// <summary>Submits feedback through a platform service.</summary>
public interface ISender
{
    /// <summary>Sends the entered feedback.</summary>
    /// <param name = "title">The feedback title.</param>
    /// <param name = "message">The feedback message.</param>
    /// <param name = "section">The selected category.</param>
    /// <param name = "bug">Whether the feedback describes an issue.</param>
    /// <returns>A task that completes when the feedback is sent.</returns>
    Task Send(string title, string message, int section, bool bug);
}

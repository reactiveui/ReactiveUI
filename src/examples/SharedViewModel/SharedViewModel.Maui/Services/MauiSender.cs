// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using SharedViewModel.Interfaces;

namespace SharedViewModel.Maui.Services;

/// <summary>Displays submitted feedback in a MAUI alert.</summary>
/// <param name="view">The page that displays feedback alerts.</param>
public sealed class MauiSender(Page view) : ISender
{
    /// <inheritdoc/>
    public async Task Send(string title, string message, int section, bool bug)
    {
        var content = $"{message}, Bug: {bug}, Section: {section}";
        await view.DisplayAlertAsync(title, content, "Ok");
    }
}

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Threading.Tasks;
using System.Windows.Forms;
using SharedViewModel.Interfaces;

namespace SharedViewModel.WinForms.Services;

/// <summary>Displays submitted feedback in a Windows Forms message box.</summary>
public sealed class WinFormsSender : ISender
{
    /// <inheritdoc/>
    public Task Send(string title, string message, int section, bool bug)
    {
        var content = $"{message}, Bug: {bug}, Section: {section}";
        _ = MessageBox.Show(content, title);
        return Task.CompletedTask;
    }
}

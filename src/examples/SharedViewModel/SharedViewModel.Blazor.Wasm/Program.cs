// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using ReactiveUI.Reactive.Builder;
using SharedViewModel.Blazor;
using SharedViewModel.Blazor.Wasm;

_ = RxAppBuilder.CreateReactiveUIBuilder().WithBlazorWasm().BuildApp();

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<App>("#app");

builder.RootComponents.Add<HeadOutlet>("head::after");

_ = builder.Services
    .AddScoped(sp => new HttpClient { BaseAddress = new(builder.HostEnvironment.BaseAddress) })
    .AddAppServices();

await builder.Build().RunAsync();

// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;
using ReactiveUI.Tests.Utilities;

#if REACTIVE_SHIM
using MessageBusType = ReactiveUI.Reactive.MessageBus;
#else
using MessageBusType = ReactiveUI.MessageBus;
#endif

namespace ReactiveUI.Tests.MessageBus;

/// <summary>Property-based tests for the routing and replay contracts of <see cref="MessageBus" />.</summary>
public class MessageBusTests
{
    /// <summary>The step that sends a message.</summary>
    private const int StepSend = 0;

    /// <summary>The step that starts a Listen subscription.</summary>
    private const int StepListen = 1;

    /// <summary>The step that starts a ListenIncludeLatest subscription.</summary>
    private const int StepListenLatest = 2;

    /// <summary>The step that registers a message source.</summary>
    private const int StepRegisterSource = 3;

    /// <summary>The step that emits a value from the latest registered source of a key.</summary>
    private const int StepEmitFromSource = 4;

    /// <summary>The step that faults or completes the latest registered source of a key.</summary>
    private const int StepEndSource = 5;

    /// <summary>The divisor that separates even numbers from odd ones.</summary>
    private const int EvenDivisor = 2;

    /// <summary>The number of message types used.</summary>
    private const int TypeCount = 2;

    /// <summary>The longest generated script.</summary>
    private const int MaxSteps = 40;

    /// <summary>The span of generated values.</summary>
    private const int ValueSpan = 100;

    /// <summary>The contracts a script can use, including null and the empty string.</summary>
    private static readonly string?[] Contracts = [null, string.Empty, "a"];

    /// <summary>A random script of (step, type, contract, value) steps.</summary>
    private static readonly Gen<List<(int Step, int Type, int Contract, int Value)>> ScriptGen =
        Gen.Select(
            Gen.Int[StepSend, StepEndSource],
            Gen.Int[0, TypeCount - 1],
            Gen.Int[0, Contracts.Length - 1],
            Gen.Int[0, ValueSpan],
            static (step, type, contract, value) => (step, type, contract, value))
            .List[0, MaxSteps];

    /// <summary>Listeners must receive exactly the messages on their own key after subscribing, and Listen must skip the value that existed at subscribe time.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task ListenersReceiveOnlyTheirOwnKeyInOrder() =>
        ScriptGen.SampleAsync(static async script =>
        {
            var bus = new MessageBusType();
            var latest = new Dictionary<(int Type, int Contract), object?>();
            var touched = new HashSet<(int Type, int Contract)>();
            var listeners = new List<(int Type, int Contract, RecordingObserver<object?> Observer, List<object?> Expected)>();
            var sources = new Dictionary<(int Type, int Contract), (Signal<int> Ints, Signal<string> Strings)>();
            var ended = new HashSet<(int Type, int Contract)>();

            foreach (var (step, type, contract, value) in script)
            {
                var key = (type, contract);
                switch (step)
                {
                    case StepSend:
                    {
                        Send(bus, type, contract, value);
                        Record(key, value, latest, listeners, touched);
                        break;
                    }

                    case StepListen or StepListenLatest:
                    {
                        var observer = new RecordingObserver<object?>();
                        Listen(bus, type, contract, step == StepListenLatest, observer);
                        _ = touched.Add(key);
                        listeners.Add((type, contract, observer, step == StepListenLatest ? [Current(key, latest)] : []));
                        break;
                    }

                    case StepRegisterSource:
                    {
                        sources[key] = RegisterSource(bus, type, contract);
                        _ = ended.Remove(key);
                        _ = touched.Add(key);
                        break;
                    }

                    case StepEmitFromSource when sources.TryGetValue(key, out var source) && !ended.Contains(key):
                    {
                        EmitFrom(source, type, value);
                        Record(key, value, latest, listeners, touched);
                        break;
                    }

                    case StepEndSource when sources.TryGetValue(key, out var source):
                    {
                        EndSource(source, type, value);
                        _ = ended.Add(key);
                        break;
                    }
                }
            }

            await Verify(bus, listeners, touched);
        });

    /// <summary>The skip-first observer must forward everything but the first value, and forward errors and completion.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task SkipFirstObserverMatchesSkipOne() =>
        Gen.Select(Gen.Int.List[0, MaxSteps], Gen.Int[0, EvenDivisor], static (values, ending) => (values, ending))
            .SampleAsync(static async input =>
            {
                var downstream = new RecordingObserver<int>();
                var observer = new SkipFirstObserver<int>(downstream);
                input.values.ForEach(observer.OnNext);
                if (input.ending == 1)
                {
                    observer.OnError(new InvalidOperationException("failed"));
                }
                else if (input.ending == EvenDivisor)
                {
                    observer.OnCompleted();
                }

                await Assert.That(downstream.Values.SequenceEqual(input.values.Skip(1))).IsTrue();
                await Assert.That(downstream.Errors.Count).IsEqualTo(input.ending == 1 ? 1 : 0);
                await Assert.That(downstream.Completions).IsEqualTo(input.ending == EvenDivisor ? 1 : 0);
            });

    /// <summary>Asserts what every listener received and which keys the bus reports as registered.</summary>
    /// <param name="bus">The bus.</param>
    /// <param name="listeners">The listeners and their expectations.</param>
    /// <param name="touched">The touched keys.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    private static async Task Verify(
        MessageBusType bus,
        List<(int Type, int Contract, RecordingObserver<object?> Observer, List<object?> Expected)> listeners,
        HashSet<(int Type, int Contract)> touched)
    {
        foreach (var (_, _, observer, expected) in listeners)
        {
            await Assert.That(observer.Values.SequenceEqual(expected)).IsTrue();
            await Assert.That(observer.Errors).IsEmpty();
            await Assert.That(observer.Completions).IsEqualTo(0);
        }

        for (var type = 0; type < TypeCount; type++)
        {
            for (var contract = 0; contract < Contracts.Length; contract++)
            {
                await Assert.That(bus.IsRegistered(TypeOf(type), Contracts[contract])).IsEqualTo(touched.Contains((type, contract)));
            }
        }
    }

    /// <summary>Gets the CLR type used for a type index.</summary>
    /// <param name="type">The type index.</param>
    /// <returns>The message type.</returns>
    private static Type TypeOf(int type) => type == 0 ? typeof(int) : typeof(string);

    /// <summary>Gets the value the model holds for a key, or the default for the type.</summary>
    /// <param name="key">The key.</param>
    /// <param name="latest">The model of latest values.</param>
    /// <returns>The current value.</returns>
    private static object? Current((int Type, int Contract) key, Dictionary<(int Type, int Contract), object?> latest)
    {
        if (latest.TryGetValue(key, out var value))
        {
            return value;
        }

        return key.Type == 0 ? 0 : null;
    }

    /// <summary>Records a sent message in the model and the expectations of matching listeners.</summary>
    /// <param name="key">The key sent on.</param>
    /// <param name="value">The number sent.</param>
    /// <param name="latest">The model of latest values.</param>
    /// <param name="listeners">The listeners and their expectations.</param>
    /// <param name="touched">The touched keys.</param>
    private static void Record(
        (int Type, int Contract) key,
        int value,
        Dictionary<(int Type, int Contract), object?> latest,
        List<(int Type, int Contract, RecordingObserver<object?> Observer, List<object?> Expected)> listeners,
        HashSet<(int Type, int Contract)> touched)
    {
        object? message = key.Type == 0 ? value : $"s{value}";
        latest[key] = message;
        _ = touched.Add(key);
        foreach (var (type, contract, _, expected) in listeners)
        {
            if ((type, contract) == key)
            {
                expected.Add(message);
            }
        }
    }

    /// <summary>Sends a message of the chosen type.</summary>
    /// <param name="bus">The bus.</param>
    /// <param name="type">The type index.</param>
    /// <param name="contract">The contract index.</param>
    /// <param name="value">The number to send.</param>
    private static void Send(MessageBusType bus, int type, int contract, int value)
    {
        if (type == 0)
        {
            bus.SendMessage(value, Contracts[contract]);
            return;
        }

        bus.SendMessage($"s{value}", Contracts[contract]);
    }

    /// <summary>Starts a listener of the chosen type.</summary>
    /// <param name="bus">The bus.</param>
    /// <param name="type">The type index.</param>
    /// <param name="contract">The contract index.</param>
    /// <param name="includeLatest">Whether to replay the latest value.</param>
    /// <param name="observer">Receives the messages boxed.</param>
    private static void Listen(MessageBusType bus, int type, int contract, bool includeLatest, RecordingObserver<object?> observer)
    {
        if (type == 0)
        {
            var ints = includeLatest ? bus.ListenIncludeLatest<int>(Contracts[contract]) : bus.Listen<int>(Contracts[contract]);
            _ = ints.Subscribe(TestObserver.Create<int>(value => observer.OnNext(value)));
            return;
        }

        var strings = includeLatest ? bus.ListenIncludeLatest<string>(Contracts[contract]) : bus.Listen<string>(Contracts[contract]);
        _ = strings.Subscribe(TestObserver.Create<string>(observer.OnNext));
    }

    /// <summary>Registers a source of the chosen type.</summary>
    /// <param name="bus">The bus.</param>
    /// <param name="type">The type index.</param>
    /// <param name="contract">The contract index.</param>
    /// <returns>Both source signals; only the one matching the type is registered.</returns>
    private static (Signal<int> Ints, Signal<string> Strings) RegisterSource(MessageBusType bus, int type, int contract)
    {
        var sources = (new Signal<int>(), new Signal<string>());
        _ = type == 0 ? bus.RegisterMessageSource(sources.Item1, Contracts[contract]) : bus.RegisterMessageSource(sources.Item2, Contracts[contract]);
        return sources;
    }

    /// <summary>Emits a value from a registered source.</summary>
    /// <param name="source">The signals.</param>
    /// <param name="type">The type index.</param>
    /// <param name="value">The number to emit.</param>
    private static void EmitFrom((Signal<int> Ints, Signal<string> Strings) source, int type, int value)
    {
        if (type == 0)
        {
            source.Ints.OnNext(value);
            return;
        }

        source.Strings.OnNext($"s{value}");
    }

    /// <summary>Faults or completes a registered source depending on the value.</summary>
    /// <param name="source">The signals.</param>
    /// <param name="type">The type index.</param>
    /// <param name="value">An odd number faults the source; an even number completes it.</param>
    private static void EndSource((Signal<int> Ints, Signal<string> Strings) source, int type, int value)
    {
        if (type == 0)
        {
            EndSignal(source.Ints, value);
            return;
        }

        EndSignal(source.Strings, value);
    }

    /// <summary>Faults or completes a signal.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="signal">The signal.</param>
    /// <param name="value">An odd number faults the signal; an even number completes it.</param>
    private static void EndSignal<T>(Signal<T> signal, int value)
    {
        if (value % EvenDivisor == 0)
        {
            signal.OnCompleted();
            return;
        }

        signal.OnError(new InvalidOperationException("source failed"));
    }
}

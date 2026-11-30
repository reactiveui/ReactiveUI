// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.ReactiveObjects;

/// <summary>Property-based tests for the suppress and delay behaviour of <see cref="ReactiveObject" />.</summary>
public partial class ReactiveObjectTests
{
    /// <summary>The step that sets a property.</summary>
    private const int StepSet = 0;

    /// <summary>The step that opens a suppress scope.</summary>
    private const int StepOpenSuppress = 1;

    /// <summary>The step that disposes a suppress scope.</summary>
    private const int StepCloseSuppress = 2;

    /// <summary>The step that opens a delay scope.</summary>
    private const int StepOpenDelay = 3;

    /// <summary>The step that disposes a delay scope.</summary>
    private const int StepCloseDelay = 4;

    /// <summary>The number of properties on the test object.</summary>
    private const int PropertyCount = 3;

    /// <summary>The span of values a property takes; small so equal values repeat.</summary>
    private const int ValueSpan = 3;

    /// <summary>The longest generated script.</summary>
    private const int MaxScriptSteps = 40;

    /// <summary>Random scripts of (step, property or scope index, value).</summary>
    private static readonly Gen<List<(int Step, int Index, int Value)>> NotificationScriptGen =
        Gen.Select(Gen.Int[StepSet, StepCloseDelay], Gen.Int[0, MaxScriptSteps], Gen.Int[0, ValueSpan - 1], static (step, index, value) => (step, index, value))
            .List[0, MaxScriptSteps];

    /// <summary>Random scripts must raise exactly the events a suppress and delay model predicts on every stream.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task SuppressAndDelayScriptsMatchTheNotificationModel() =>
        NotificationScriptGen.SampleAsync(static async script =>
        {
            var target = new NotifyingObject();
            var model = new NotificationModel();
            var changing = new List<string>();
            var changed = new List<string>();
            var changingEvents = new List<string>();
            var changedEvents = new List<string>();
            using var changingSubscription = target.Changing.Subscribe(args => changing.Add(args.PropertyName!));
            using var changedSubscription = target.Changed.Subscribe(args => changed.Add(args.PropertyName!));
            target.PropertyChanging += (_, args) => changingEvents.Add(args.PropertyName!);
            target.PropertyChanged += (_, args) => changedEvents.Add(args.PropertyName!);
            var suppress = new List<IDisposable>();
            var delay = new List<IDisposable>();

            foreach (var (step, index, value) in script)
            {
                model.Apply(target, step, index, value, suppress, delay);
                await Assert.That(target.AreChangeNotificationsEnabled()).IsEqualTo(model.OpenSuppress == 0);
            }

            await Assert.That(changing.SequenceEqual(model.Changing)).IsTrue();
            await Assert.That(changingEvents.SequenceEqual(model.Changing)).IsTrue();
            await Assert.That(changed.SequenceEqual(model.Changed)).IsTrue();
            await Assert.That(changedEvents.SequenceEqual(model.Changed)).IsTrue();
        });

    /// <summary>Setting a property must raise Changing then Changed exactly when the value differs, and always return the new value.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task RaiseAndSetIfChangedRaisesInOrderOnlyForDifferentValues() =>
        Gen.Int[0, ValueSpan - 1].List[0, MaxScriptSteps].SampleAsync(static async values =>
        {
            var target = new NotifyingObject();
            var log = new List<string>();
            target.PropertyChanging += (_, args) => log.Add($"changing {args.PropertyName}");
            target.PropertyChanged += (_, args) => log.Add($"changed {args.PropertyName}");
            var expected = new List<string>();
            var current = 0;

            foreach (var value in values)
            {
                var returned = target.SetFirst(value);
                if (value != current)
                {
                    expected.Add("changing First");
                    expected.Add("changed First");
                }

                current = value;
                await Assert.That(returned).IsEqualTo(value);
                await Assert.That(target.First).IsEqualTo(value);
            }

            await Assert.That(log.SequenceEqual(expected)).IsTrue();
        });

    /// <summary>Disposing the same scope again must not change the counters, whatever the scope kind.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task DisposingAScopeTwiceDoesNotDriveCountersNegative() =>
        Gen.Int[1, PropertyCount].SampleAsync(static async repeats =>
        {
            var target = new NotifyingObject();
            var other = target.SuppressChangeNotifications();
            var scope = target.SuppressChangeNotifications();

            for (var i = 0; i < repeats; i++)
            {
                scope.Dispose();
            }

            await Assert.That(target.AreChangeNotificationsEnabled()).IsFalse();
            other.Dispose();
            await Assert.That(target.AreChangeNotificationsEnabled()).IsTrue();
        });

    /// <summary>A reactive object with a few int properties.</summary>
    private sealed class NotifyingObject : ReactiveObject
    {
        /// <summary>Backing field for <see cref="First" />.</summary>
        private int _first;

        /// <summary>Gets or sets the first value.</summary>
        public int First
        {
            get => _first;
            set => this.RaiseAndSetIfChanged(ref _first, value);
        }

        /// <summary>Gets or sets the second value.</summary>
        public int Second
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Gets or sets the third value.</summary>
        public int Third
        {
            get;
            set => this.RaiseAndSetIfChanged(ref field, value);
        }

        /// <summary>Sets the first value and returns what the setter helper returned.</summary>
        /// <param name="value">The new value.</param>
        /// <returns>The value returned by the helper.</returns>
        public int SetFirst(int value) => this.RaiseAndSetIfChanged(ref _first, value, nameof(First));

        /// <summary>Sets a property by index.</summary>
        /// <param name="index">The property index.</param>
        /// <param name="value">The new value.</param>
        /// <returns>The name of the property that was addressed.</returns>
        public string Set(int index, int value)
        {
            switch (index % PropertyCount)
            {
                case 0:
                {
                    First = value;
                    return nameof(First);
                }

                case 1:
                {
                    Second = value;
                    return nameof(Second);
                }

                default:
                {
                    Third = value;
                    return nameof(Third);
                }
            }
        }
    }

    /// <summary>The expected notifications for a script of sets, suppress scopes and delay scopes.</summary>
    private sealed class NotificationModel
    {
        /// <summary>The changing names raised while delayed.</summary>
        private readonly List<string> _bufferedChanging = [];

        /// <summary>The changed names raised while delayed.</summary>
        private readonly List<string> _bufferedChanged = [];

        /// <summary>Whether each delay scope opened so far is still open.</summary>
        private readonly List<bool> _delayOpen = [];

        /// <summary>Whether each suppress scope opened so far is still open.</summary>
        private readonly List<bool> _suppressOpen = [];

        /// <summary>The model's view of the property values.</summary>
        private readonly int[] _values = new int[PropertyCount];

        /// <summary>Gets the number of open suppress scopes.</summary>
        public int OpenSuppress { get; private set; }

        /// <summary>Gets the expected Changing names.</summary>
        public List<string> Changing { get; } = [];

        /// <summary>Gets the expected Changed names.</summary>
        public List<string> Changed { get; } = [];

        /// <summary>Applies one script step to the object and the model.</summary>
        /// <param name="target">The object under test.</param>
        /// <param name="step">The step kind.</param>
        /// <param name="index">A property or scope selector.</param>
        /// <param name="value">The value to set.</param>
        /// <param name="suppress">The suppress scopes opened on the object.</param>
        /// <param name="delay">The delay scopes opened on the object.</param>
        public void Apply(NotifyingObject target, int step, int index, int value, List<IDisposable> suppress, List<IDisposable> delay)
        {
            switch (step)
            {
                case StepSet:
                {
                    var name = target.Set(index, value);
                    OnSet(index % PropertyCount, name, value);
                    break;
                }

                case StepOpenSuppress:
                {
                    suppress.Add(target.SuppressChangeNotifications());
                    _suppressOpen.Add(true);
                    OpenSuppress++;
                    break;
                }

                case StepCloseSuppress when suppress.Count > 0:
                {
                    var which = index % suppress.Count;
                    suppress[which].Dispose();
                    if (_suppressOpen[which])
                    {
                        _suppressOpen[which] = false;
                        OpenSuppress--;
                    }

                    break;
                }

                case StepOpenDelay:
                {
                    delay.Add(target.DelayChangeNotifications());
                    _delayOpen.Add(true);
                    break;
                }

                case StepCloseDelay when delay.Count > 0:
                {
                    var which = index % delay.Count;
                    delay[which].Dispose();
                    if (_delayOpen[which])
                    {
                        _delayOpen[which] = false;
                        FlushWhenIdle();
                    }

                    break;
                }
            }
        }

        /// <summary>Keeps the last occurrence of each name, ordered by that last occurrence.</summary>
        /// <param name="names">The buffered names.</param>
        /// <returns>The distinct names.</returns>
        private static IEnumerable<string> LastOccurrences(List<string> names) =>
            names.Where((name, position) => names.LastIndexOf(name) == position);

        /// <summary>Records what a property set raises given the current scopes.</summary>
        /// <param name="slot">The property slot.</param>
        /// <param name="name">The property name.</param>
        /// <param name="value">The assigned value.</param>
        private void OnSet(int slot, string name, int value)
        {
            if (_values[slot] == value)
            {
                return;
            }

            _values[slot] = value;
            if (OpenSuppress > 0)
            {
                return;
            }

            if (_delayOpen.Contains(true))
            {
                _bufferedChanging.Add(name);
                _bufferedChanged.Add(name);
                return;
            }

            Changing.Add(name);
            Changed.Add(name);
        }

        /// <summary>Flushes the buffered notifications once the last delay scope has closed.</summary>
        private void FlushWhenIdle()
        {
            if (_delayOpen.Contains(true))
            {
                return;
            }

            Changing.AddRange(LastOccurrences(_bufferedChanging));
            Changed.AddRange(LastOccurrences(_bufferedChanged));
            _bufferedChanging.Clear();
            _bufferedChanged.Clear();
        }
    }
}

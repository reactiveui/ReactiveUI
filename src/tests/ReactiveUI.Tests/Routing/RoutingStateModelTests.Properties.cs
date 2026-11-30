// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using CsCheck;

namespace ReactiveUI.Tests.Routing;

/// <summary>Property-based tests that compare <see cref="RoutingState" /> and its focus mixins with a list model of the stack.</summary>
public class RoutingStateModelTests
{
    /// <summary>The operation that navigates forward to a view model.</summary>
    private const int OpNavigate = 0;

    /// <summary>The operation that clears the stack directly.</summary>
    private const int OpClear = 6;

    /// <summary>The number of view models available to a script.</summary>
    private const int PoolSize = 4;

    /// <summary>The longest generated script.</summary>
    private const int MaxOperations = 30;

    /// <summary>The largest initial stack.</summary>
    private const int MaxInitial = 3;

    /// <summary>The fewest entries that allow going back.</summary>
    private const int MinimumToGoBack = 2;

    /// <summary>A random initial stack and a random script of (operation, view model, position) steps.</summary>
    private static readonly Gen<(List<int> Initial, List<(int Op, int Item, int Position)> Script)> ScriptGen =
        Gen.Select(
            Gen.Int[0, PoolSize - 1].List[0, MaxInitial],
            Gen.Select(Gen.Int[OpNavigate, OpClear], Gen.Int[0, PoolSize - 1], Gen.Int[0, MaxOperations], static (op, item, position) => (op, item, position)).List[0, MaxOperations],
            static (initial, script) => (initial, script));

    /// <summary>Random navigation scripts must keep the stack and every derived observable equal to the list model.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task NavigationScriptsMatchTheListModel() =>
        ScriptGen.SampleAsync(static async input =>
        {
            var world = new World(input.Initial);
            var current = world.Router.CurrentViewModel.Collect();
            var stacks = world.Router.NavigationStackChanged.Collect();
            var canBack = world.Router.CanNavigateBack.Collect();
            var snapshots = new List<IRoutableViewModel[]>();

            foreach (var (op, item, position) in input.Script)
            {
                var back = world.Apply(op, item, position, snapshots);
                await Assert.That(world.Router.NavigationStack.SequenceEqual(world.Model)).IsTrue();
                await Assert.That(ReferenceEquals(world.Router.GetCurrentViewModel(), Top(world.Model))).IsTrue();
                await Assert.That(ReferenceEquals(world.Router.FindViewModelInStack<ViewModelA>(), world.Model.OfType<ViewModelA>().LastOrDefault())).IsTrue();
                await Assert.That(ReferenceEquals(world.Router.FindViewModelInStack<ViewModelB>(), world.Model.OfType<ViewModelB>().LastOrDefault())).IsTrue();
                if (back is not null)
                {
                    await Assert.That(ReferenceEquals(back.Values.Single(), Top(world.Model))).IsTrue();
                }
            }

            var initialTop = Top(input.Initial.Select(index => world.Pool[index]).ToList());
            var expectedCurrent = new List<IRoutableViewModel?> { initialTop };
            expectedCurrent.AddRange(snapshots.Select(Top));
            await Assert.That(current.SequenceEqual(expectedCurrent)).IsTrue();

            await Assert.That(stacks.Count).IsEqualTo(snapshots.Count);
            await Assert.That(stacks.Zip(snapshots, static (actual, wanted) => actual.SequenceEqual(wanted)).All(static same => same)).IsTrue();

            var expectedCanBack = new List<bool> { input.Initial.Count >= MinimumToGoBack };
            foreach (var snapshot in snapshots)
            {
                var value = snapshot.Length >= MinimumToGoBack;
                if (value != expectedCanBack[^1])
                {
                    expectedCanBack.Add(value);
                }
            }

            await Assert.That(canBack.SequenceEqual(expectedCanBack)).IsTrue();
        });

    /// <summary>Arrival and departure observables and the focus scope must follow the stack snapshots.</summary>
    /// <returns>A <see cref="Task" /> representing the asynchronous operation.</returns>
    [Test]
    public Task FocusObservablesAndScopeFollowTheSnapshots() =>
        ScriptGen.SampleAsync(static async input =>
        {
            var world = new World(input.Initial);
            var watched = world.Pool[0];
            var arrivals = new Recorder<RxVoid>();
            var departures = new Recorder<RxVoid>();
            var scopes = new ScopeTracker();
            using var arrivalSubscription = watched.WhenNavigatedToObservable().Subscribe(arrivals);
            using var departureSubscription = watched.WhenNavigatingFromObservable().Subscribe(departures);
            var scope = watched.WhenNavigatedTo(scopes.Create);
            var snapshots = new List<IRoutableViewModel[]>();
            var initial = world.Router.NavigationStack.ToArray();
            var live = Top(initial) == watched;
            var previousCount = initial.Length;

            foreach (var (op, item, position) in input.Script)
            {
                var before = snapshots.Count;
                _ = world.Apply(op, item, position, snapshots);
                foreach (var snapshot in snapshots.Skip(before))
                {
                    if (snapshot.Length == previousCount)
                    {
                        continue;
                    }

                    previousCount = snapshot.Length;
                    live = Top(snapshot) == watched;
                }

                await Assert.That(scopes.Live).IsEqualTo(live ? 1 : 0);
                await Assert.That(scopes.MaxLive).IsLessThanOrEqualTo(1);
            }

            var expectedArrivals = Simulate(initial, snapshots, watched, departure: false);
            var expectedDepartures = Simulate(initial, snapshots, watched, departure: true);
            await Assert.That(arrivals.Values.Count).IsEqualTo(expectedArrivals.Emissions);
            await Assert.That(arrivals.Completions).IsEqualTo(expectedArrivals.Completed ? 1 : 0);
            await Assert.That(departures.Values.Count).IsEqualTo(expectedDepartures.Emissions);
            await Assert.That(departures.Completions).IsEqualTo(expectedDepartures.Completed ? 1 : 0);

            scope.Dispose();
            await Assert.That(scopes.Live).IsEqualTo(0);
            var created = scopes.Created;
            _ = world.Apply(OpNavigate, 0, 0, snapshots);
            await Assert.That(scopes.Created).IsEqualTo(created);
        });

    /// <summary>Gets the last element of a list.</summary>
    /// <param name="stack">The list.</param>
    /// <returns>The last element, or <see langword="null"/> when empty.</returns>
    private static IRoutableViewModel? Top(IReadOnlyList<IRoutableViewModel> stack) => stack.Count > 0 ? stack[^1] : null;

    /// <summary>Replays snapshots through an independent description of the arrival and departure rules.</summary>
    /// <param name="initial">The stack when the observable was subscribed.</param>
    /// <param name="snapshots">The stack after each later change.</param>
    /// <param name="watched">The watched view model.</param>
    /// <param name="departure">Whether departures rather than arrivals are reported.</param>
    /// <returns>The number of emissions and whether the observable completed.</returns>
    private static (int Emissions, bool Completed) Simulate(IRoutableViewModel[] initial, List<IRoutableViewModel[]> snapshots, IRoutableViewModel watched, bool departure)
    {
        var emissions = 0;
        var wasIn = false;
        var previousCount = 0;
        IRoutableViewModel? previousTop = null;

        foreach (var snapshot in new[] { initial }.Concat(snapshots))
        {
            var isIn = snapshot.Contains(watched);
            if (wasIn && !isIn)
            {
                return (emissions, true);
            }

            wasIn = isIn;
            var changed = snapshot.Length != previousCount;
            previousCount = snapshot.Length;
            if (!changed)
            {
                continue;
            }

            var top = Top(snapshot);
            if (departure ? previousTop == watched : top == watched)
            {
                emissions++;
            }

            previousTop = top;
        }

        return (emissions, false);
    }

    /// <summary>A router, a list model of its stack and the view models scripts draw from.</summary>
    private sealed class World
    {
        /// <summary>The operation that navigates back.</summary>
        private const int OpBack = 1;

        /// <summary>The operation that navigates and resets.</summary>
        private const int OpReset = 2;

        /// <summary>The operation that adds directly to the stack.</summary>
        private const int OpAdd = 3;

        /// <summary>The operation that inserts directly into the stack.</summary>
        private const int OpInsert = 4;

        /// <summary>The operation that removes directly from the stack.</summary>
        private const int OpRemoveAt = 5;

        /// <summary>Initializes a new instance of the <see cref="World" /> class.</summary>
        /// <param name="initial">The pool indexes of the starting stack.</param>
        public World(List<int> initial)
        {
            Router = new(Sequencer.Immediate);
            var screen = new Screen(Router);
            var kindAFirst = new ViewModelA(screen);
            var kindBFirst = new ViewModelB(screen);
            Pool = [kindAFirst, kindBFirst, kindAFirst.Sibling(), kindBFirst.Sibling()];
            foreach (var index in initial)
            {
                Router.NavigationStack.Add(Pool[index]);
                Model.Add(Pool[index]);
            }
        }

        /// <summary>Gets the router under test.</summary>
        public RoutingState Router { get; }

        /// <summary>Gets the view models scripts draw from.</summary>
        public IRoutableViewModel[] Pool { get; }

        /// <summary>Gets the list model of the navigation stack.</summary>
        public List<IRoutableViewModel> Model { get; } = [];

        /// <summary>Applies an operation to the router and the model.</summary>
        /// <param name="op">The operation.</param>
        /// <param name="item">The pool index of the view model involved.</param>
        /// <param name="position">A position used by insert and remove.</param>
        /// <param name="snapshots">Receives the stack after every change the operation causes.</param>
        /// <returns>The recorder of a back navigation's result, otherwise <see langword="null"/>.</returns>
        public Recorder<IRoutableViewModel>? Apply(int op, int item, int position, List<IRoutableViewModel[]> snapshots)
        {
            var viewModel = Pool[item];
            Recorder<IRoutableViewModel>? back = null;
            switch (op)
            {
                case OpNavigate:
                {
                    _ = Run(Router.Navigate.Execute(viewModel));
                    Model.Add(viewModel);
                    snapshots.Add([.. Model]);
                    break;
                }

                case OpBack when Model.Count >= MinimumToGoBack:
                {
                    back = Run(Router.NavigateBack.Execute());
                    Model.RemoveAt(Model.Count - 1);
                    snapshots.Add([.. Model]);
                    break;
                }

                case OpReset:
                {
                    _ = Run(Router.NavigateAndReset.Execute(viewModel));
                    Model.Clear();
                    snapshots.Add([]);
                    Model.Add(viewModel);
                    snapshots.Add([.. Model]);
                    break;
                }

                default:
                {
                    ApplyDirect(op, viewModel, position, snapshots);
                    break;
                }
            }

            return back;
        }

        /// <summary>Subscribes to a navigation result and records it.</summary>
        /// <param name="execution">The navigation to run.</param>
        /// <returns>The recorder of the navigation's result.</returns>
        private static Recorder<IRoutableViewModel> Run(IObservable<IRoutableViewModel> execution)
        {
            var recorder = new Recorder<IRoutableViewModel>();
            _ = execution.Subscribe(recorder);
            return recorder;
        }

        /// <summary>Applies an operation that mutates the stack collection directly.</summary>
        /// <param name="op">The operation.</param>
        /// <param name="viewModel">The view model involved.</param>
        /// <param name="position">A position used by insert and remove.</param>
        /// <param name="snapshots">Receives the stack after the change.</param>
        private void ApplyDirect(int op, IRoutableViewModel viewModel, int position, List<IRoutableViewModel[]> snapshots)
        {
            if (op == OpAdd)
            {
                Router.NavigationStack.Add(viewModel);
                Model.Add(viewModel);
            }
            else if (op == OpInsert)
            {
                var index = position % (Model.Count + 1);
                Router.NavigationStack.Insert(index, viewModel);
                Model.Insert(index, viewModel);
            }
            else if (op == OpRemoveAt && Model.Count > 0)
            {
                var index = position % Model.Count;
                Router.NavigationStack.RemoveAt(index);
                Model.RemoveAt(index);
            }
            else if (op == OpClear)
            {
                Router.NavigationStack.Clear();
                Model.Clear();
            }
            else
            {
                return;
            }

            snapshots.Add([.. Model]);
        }
    }

    /// <summary>A screen that exposes a router.</summary>
    /// <param name="router">The router.</param>
    private sealed class Screen(RoutingState router) : IScreen
    {
        /// <inheritdoc/>
        public RoutingState Router { get; } = router;
    }

    /// <summary>A routable view model of the first kind.</summary>
    /// <param name="screen">The host screen.</param>
    private sealed class ViewModelA(IScreen screen) : ReactiveObject, IRoutableViewModel
    {
        /// <inheritdoc/>
        public string? UrlPathSegment => "a";

        /// <inheritdoc/>
        public IScreen HostScreen { get; } = screen;

        /// <summary>Creates another view model of the same kind on the same screen.</summary>
        /// <returns>The new view model.</returns>
        public ViewModelA Sibling() => new(HostScreen);
    }

    /// <summary>A routable view model of the second kind.</summary>
    /// <param name="screen">The host screen.</param>
    private sealed class ViewModelB(IScreen screen) : ReactiveObject, IRoutableViewModel
    {
        /// <inheritdoc/>
        public string? UrlPathSegment => "b";

        /// <inheritdoc/>
        public IScreen HostScreen { get; } = screen;

        /// <summary>Creates another view model of the same kind on the same screen.</summary>
        /// <returns>The new view model.</returns>
        public ViewModelB Sibling() => new(HostScreen);
    }

    /// <summary>Tracks how many focus scopes are alive.</summary>
    private sealed class ScopeTracker
    {
        /// <summary>Gets the number of scopes created.</summary>
        public int Created { get; private set; }

        /// <summary>Gets the number of scopes alive now.</summary>
        public int Live { get; private set; }

        /// <summary>Gets the most scopes ever alive at once.</summary>
        public int MaxLive { get; private set; }

        /// <summary>Creates a tracked scope.</summary>
        /// <returns>A disposable that ends the scope.</returns>
        public IDisposable Create()
        {
            Created++;
            Live++;
            MaxLive = Math.Max(MaxLive, Live);
            return new Scope(this);
        }

        /// <summary>One tracked scope.</summary>
        /// <param name="owner">The tracker.</param>
        private sealed class Scope(ScopeTracker owner) : IDisposable
        {
            /// <summary>Whether the scope has ended.</summary>
            private int _ended;

            /// <inheritdoc/>
            public void Dispose()
            {
                if (Interlocked.Exchange(ref _ended, 1) != 0)
                {
                    return;
                }

                owner.Live--;
            }
        }
    }

    /// <summary>An observer that records everything it receives.</summary>
    /// <typeparam name="T">The element type.</typeparam>
    private sealed class Recorder<T> : IObserver<T>
    {
        /// <summary>Gets the values received.</summary>
        public List<T> Values { get; } = [];

        /// <summary>Gets the number of completions received.</summary>
        public int Completions { get; private set; }

        /// <inheritdoc/>
        public void OnNext(T value) => Values.Add(value);

        /// <inheritdoc/>
        public void OnError(Exception error)
        {
            // Errors are not expected from navigation and are not part of the model.
        }

        /// <inheritdoc/>
        public void OnCompleted() => Completions++;
    }
}

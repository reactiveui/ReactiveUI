// Copyright (c) .NET Foundation and Contributors. All rights reserved.
// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using Android.Views;
using ReactiveUI.AndroidX;

namespace ReactiveUI.Documentation.PlatformAndroid;

/// <summary>Shows one lesson in the timetable's <see cref="LessonsRecyclerAdapter"/>.</summary>
/// <remarks>LessonDetailFragment is the generated view for LessonViewModel, and only one view can be.</remarks>
[ExcludeFromViewRegistration]
[System.Diagnostics.DebuggerDisplay("{ViewModel}")]
public sealed class LessonViewHolder : ReactiveRecyclerViewViewHolder<LessonViewModel>
{
    /// <summary>Every subscription this holder owns, torn down together when the holder is disposed.</summary>
    private readonly DisposableBag _subscriptions = new();

    /// <summary>Initializes a new instance of the <see cref="LessonViewHolder"/> class.</summary>
    /// <param name="itemView">The inflated row layout for one lesson.</param>
    public LessonViewHolder(View itemView)
        : base(itemView)
    {
        // Implicit strategy: any writable View-typed property (SubjectLabel, RoomLabel) is wired to the
        // like-named resource in the inflated row layout.
        this.WireUpControls();

        _subscriptions.Add(this.WhenAnyValue(static holder => holder.ViewModel).Subscribe(lesson =>
        {
            SubjectLabel!.Text = lesson?.Subject;
            RoomLabel!.Text = lesson is null ? null : $"Room {lesson.Room}";
        }));

        _subscriptions.Add(Selected.Subscribe(static position => TimetableLog.Info($"Lesson row {position} tapped.")));
        _subscriptions.Add(SelectedWithViewModel.Subscribe(static lesson => TimetableLog.Info($"Selected lesson: {lesson?.Subject}.")));
        _subscriptions.Add(LongClicked.Subscribe(static position => TimetableLog.Info($"Lesson row {position} long-clicked.")));
        _subscriptions.Add(LongClickedWithViewModel.Subscribe(static lesson => TimetableLog.Info($"Long-clicked lesson: {lesson?.Subject}.")));
        _subscriptions.Add(Activated.Subscribe(static _ => TimetableLog.Info("Lesson row attached to the window.")));
        _subscriptions.Add(Deactivated.Subscribe(static _ => TimetableLog.Info("Lesson row detached from the window.")));

        // The IReactiveObject surface every reactive Android base class carries: Changed and Changing report every
        // property this holder itself raises a notification for (here, ViewModel, whenever RecyclerView recycles
        // this row onto a new item), and ThrownExceptions reports anything an OnNext handler on those streams throws.
        _subscriptions.Add(Changed.Subscribe(static change => TimetableLog.Info($"Lesson row property changed: {change.PropertyName}.")));
        _subscriptions.Add(Changing.Subscribe(static change => TimetableLog.Info($"Lesson row property changing: {change.PropertyName}.")));
        _subscriptions.Add(ThrownExceptions.Subscribe(static error => TimetableLog.Info($"Lesson row reported an exception: {error.Message}.")));

        // SuppressChangeNotifications pauses Changed/Changing for its duration - useful when several properties
        // are about to be filled in at once and only the final state matters. AreChangeNotificationsEnabled()
        // reports whether a suppression is currently active.
        using (SuppressChangeNotifications())
        {
            TimetableLog.Info($"Change notifications enabled while suppressed: {AreChangeNotificationsEnabled()}.");
        }

        TimetableLog.Info($"Change notifications enabled once the suppression ends: {AreChangeNotificationsEnabled()}.");
        TimetableLog.Info($"Lesson row view: {View.GetType().Name}.");
    }

    /// <summary>Gets or sets the label showing the lesson's subject.</summary>
    public TextView? SubjectLabel { get; set; }

    /// <summary>Gets or sets the label showing the lesson's room.</summary>
    public TextView? RoomLabel { get; set; }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _subscriptions.Dispose();
        }

        base.Dispose(disposing);
    }
}

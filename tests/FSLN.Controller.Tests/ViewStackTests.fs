namespace FSLN.Controller.Tests

open NUnit.Framework
open FSLN.Controller
open FSLN.Controller.Tests.TestProcesses

[<TestFixture>]
type ViewStackTests() =

    let mutable tracker = ProcessTracker.Create()
    let mutable stack = ViewStack.Create(tracker)

    [<SetUp>]
    member _.SetUp() : unit =
        tracker <- ProcessTracker.Create()
        stack <- ViewStack.Create(tracker)

    [<TearDown>]
    member _.TearDown() : unit = stack.PopAsync(stack.Count).Wait()

    [<Test>]
    member _.PushKeepsCoveredProcessRunning() : unit =
        let bottom = stack.PushAsync(one_pane (runs_for 30) 1, quiet_state).Result.Left
        stack.PushAsync(one_pane (runs_for 31) 1, quiet_state).Result |> ignore
        Assert.That(bottom.HasExitSignal, Is.False)
        Assert.That(tracker.TrackedCount, Is.EqualTo(2))
        Assert.That(stack.Count, Is.EqualTo(2))

    [<Test>]
    member _.PopRestoresCoveredViewWithSameProcess() : unit =
        let bottom = stack.PushAsync(one_pane (runs_for 30) 1, quiet_state).Result.Left
        stack.PushAsync(one_pane (runs_for 31) 1, quiet_state).Result |> ignore
        stack.PopAsync(1).Wait()
        Assert.That(obj.ReferenceEquals(stack.Current.Value.Left, bottom), Is.True)
        Assert.That(bottom.HasExitSignal, Is.False)
        Assert.That(tracker.TrackedCount, Is.EqualTo(1))
        Assert.That(tracker.StartedCount, Is.EqualTo(2))

    [<Test>]
    member _.PopTwoLevelsAfterSharedProcessExitsStartsNothing() : unit =
        stack.PushAsync(one_pane (runs_for 3) 1, quiet_state).Result |> ignore

        stack.PushAsync({ Left = (runs_for 3, 2); Right = Some(runs_for 30, 1) }, quiet_state).Result |> ignore

        Assert.That(tracker.StartedCount, Is.EqualTo(2))
        wait_for_exit stack.Current.Value.Left
        stack.PopAsync(2).Wait()
        Assert.That(stack.Count, Is.EqualTo(0))
        Assert.That(tracker.TrackedCount, Is.EqualTo(0))
        Assert.That(tracker.StartedCount, Is.EqualTo(2))

    [<Test>]
    member _.RestartExitedReplacesOnlyExitedPane() : unit =
        let view =
            stack.PushAsync({ Left = (exits_at_once, 0); Right = Some(runs_for 30, 1) }, quiet_state).Result

        let old_left = view.Left
        let right = view.Right.Value
        wait_for_exit old_left
        stack.RestartExitedAsync(quiet_state).Wait()
        Assert.That(obj.ReferenceEquals(stack.Current.Value.Left, old_left), Is.False)
        Assert.That(obj.ReferenceEquals(stack.Current.Value.Right.Value, right), Is.True)
        Assert.That(tracker.StartedCount, Is.EqualTo(3))
        Assert.That(tracker.TrackedCount, Is.EqualTo(2))

    [<Test>]
    member _.PopMoreThanCountEmptiesStack() : unit =
        stack.PushAsync(one_pane (runs_for 30) 1, quiet_state).Result |> ignore
        stack.PopAsync(5).Wait()
        Assert.That(stack.Count, Is.EqualTo(0))
        Assert.That(tracker.TrackedCount, Is.EqualTo(0))

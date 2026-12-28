namespace FSLN.Controller.Tests

open NUnit.Framework
open FSLN.Controller
open FSLN.Controller.Tests.TestProcesses

[<TestFixture>]
type ProcessTrackerTests() =

    [<Test>]
    member _.AcquireSameCommandSharesProcess() : unit =
        let tracker = ProcessTracker.Create()
        let a = tracker.Acquire(runs_for 30, quiet_state).Result
        let b = tracker.Acquire(runs_for 30, quiet_state).Result
        Assert.That(obj.ReferenceEquals(a, b), Is.True)
        Assert.That(tracker.TrackedCount, Is.EqualTo(1))
        Assert.That(tracker.StartedCount, Is.EqualTo(1))
        tracker.Release(a).Wait()
        tracker.Release(b).Wait()
        Assert.That(tracker.TrackedCount, Is.EqualTo(0))

    [<Test>]
    member _.AcquireAfterExitStartsNewProcessAndKeepsOld() : unit =
        let tracker = ProcessTracker.Create()
        let a = tracker.Acquire(exits_at_once, quiet_state).Result
        wait_for_exit a
        let b = tracker.Acquire(exits_at_once, quiet_state).Result
        Assert.That(obj.ReferenceEquals(a, b), Is.False)
        Assert.That(tracker.TrackedCount, Is.EqualTo(2))
        Assert.That(tracker.StartedCount, Is.EqualTo(2))
        tracker.Release(a).Wait()
        tracker.Release(b).Wait()
        Assert.That(tracker.TrackedCount, Is.EqualTo(0))

    [<Test>]
    member _.ReleaseKeepsProcessWhileStillReferenced() : unit =
        let tracker = ProcessTracker.Create()
        let a = tracker.Acquire(runs_for 30, quiet_state).Result
        let b = tracker.Acquire(runs_for 30, quiet_state).Result
        tracker.Release(a).Wait()
        Assert.That(tracker.TrackedCount, Is.EqualTo(1))
        Assert.That(a.HasExitSignal, Is.False)
        tracker.Release(b).Wait()
        Assert.That(tracker.TrackedCount, Is.EqualTo(0))

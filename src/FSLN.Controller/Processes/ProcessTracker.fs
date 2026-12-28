namespace FSLN.Controller

open System.Collections.Generic
open System.Threading
open System.Threading.Tasks
open FSLN.Controller

type ProcessTracker =
    private
        {
            Live: Dictionary<string, Process>
            RefCounts: Dictionary<Process, int>
            Loops: Dictionary<Process, Task>
            Gate: SemaphoreSlim
            mutable Started: int
        }

    static member Create() : ProcessTracker =
        {
            Live = Dictionary()
            RefCounts = Dictionary(HashIdentity.Reference)
            Loops = Dictionary(HashIdentity.Reference)
            Gate = new SemaphoreSlim(1, 1)
            Started = 0
        }

    member this.TrackedCount: int = this.RefCounts.Count
    member this.StartedCount: int = this.Started

    member this.Acquire(config: ProcessConfig, state: IState) : Task<Process> =
        task {
            do! this.Gate.WaitAsync()

            try
                match this.Live.TryGetValue(config.Command) with
                | true, existing when not existing.HasExitSignal ->
                    this.RefCounts.[existing] <- this.RefCounts.[existing] + 1
                    return existing
                | _ ->
                    let! fresh = Process.StartAsync(config)
                    this.Started <- this.Started + 1
                    this.Loops.[fresh] <- fresh.StartRenderLoop(state)
                    this.Live.[config.Command] <- fresh
                    this.RefCounts.[fresh] <- 1
                    return fresh
            finally
                this.Gate.Release() |> ignore
        }

    member this.Release(proc: Process) : Task =
        task {
            do! this.Gate.WaitAsync()

            try
                match this.RefCounts.TryGetValue(proc) with
                | true, count when count > 1 -> this.RefCounts.[proc] <- count - 1
                | true, _ ->
                    this.RefCounts.Remove(proc) |> ignore
                    this.Loops.Remove(proc) |> ignore

                    match this.Live.TryGetValue(proc.Config.Command) with
                    | true, live when obj.ReferenceEquals(live, proc) -> this.Live.Remove(proc.Config.Command) |> ignore
                    | _ -> ()

                    proc.Destroy()
                | false, _ -> () // Can be double-called in execeptional cases but not a clean exit
            finally
                this.Gate.Release() |> ignore
        }

    member this.WaitForExit() : Task =
        task {
            try
                do! Task.WhenAll(this.Loops.Values |> Array.ofSeq)
            with _ ->
                ()
        }

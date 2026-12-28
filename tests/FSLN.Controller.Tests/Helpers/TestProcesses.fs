namespace FSLN.Controller.Tests

open System
open FSLN.Controller

module TestProcesses =

    let quiet_state: IState =
        { new IState with
            member _.IsVisible(_: Process) : bool = false
            member _.Rerender() : unit = ()
        }

    let runs_for (seconds: int) : ProcessConfig =
        let command =
            if OperatingSystem.IsWindows() then
                sprintf "ping -n %d 127.0.0.1" (seconds + 1)
            else
                sprintf "sleep %d" seconds

        { Command = command; WaitForKeypress = false }

    let exits_at_once: ProcessConfig =
        { Command = "echo done"; WaitForKeypress = false }

    let wait_for_exit (proc: Process) : unit =
        if not(proc.ExitSignal.Task.Wait(TimeSpan.FromSeconds(15.0))) then
            failwith "process did not exit within 15 s"

        proc.UpdateState()

    let one_pane (config: ProcessConfig) (depth: int) : ViewConfig =
        { Left = (config, depth); Right = None }

namespace FSLN.Controller.Tests

open System
open System.Threading
open NUnit.Framework
open FSLN.Controller
open FSLN.Controller.Tests.TestProcesses

[<TestFixture>]
type ViewTests() =

    [<Test>]
    member _.IsRightPaneMatchesTheIdGivenToTheRightProcess() : unit =
        let tracker = ProcessTracker.Create()
        let stack = ViewStack.Create(tracker)

        let print_id =
            if OperatingSystem.IsWindows() then
                "echo %FSLN_PANE%& ping -n 31 127.0.0.1 >nul"
            else
                "echo $FSLN_PANE; sleep 30"

        let config =
            { Left = (runs_for 30, 1); Right = Some({ Command = print_id; WaitForKeypress = false }, 1) }

        let view = stack.PushAsync(config, quiet_state).Result

        try
            let first_line () : string =
                let line = view.Right.Value.Terminal.Buffer.Lines.[0]

                Seq.init 36 (fun column -> line.[column].Content) |> String.concat ""

            Assert.That(
                SpinWait.SpinUntil((fun () -> first_line() = view.Right.Value.Id), 10000),
                Is.True,
                "the right process did not print its id"
            )

            Assert.That(view.IsRightPane(view.Right.Value.Id), Is.True)
            Assert.That(view.IsRightPane(view.Left.Id), Is.False)
        finally
            stack.PopAsync(stack.Count).Wait()

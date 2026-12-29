namespace FSLN.Controller.Tests

open System
open System.Threading
open System.Threading.Tasks
open NUnit.Framework
open FSLN.Controller
open FSLN.Shared

[<TestFixture>]
type PipeCommandServerTests() =

    [<Test>]
    member _.ClientFromEnvironmentReachesNamedServer() : unit =
        let pipe_name = sprintf "fsln-test-%s" (Guid.NewGuid().ToString("N"))
        let server = PipeCommandServer(pipe_name)
        let received = TaskCompletionSource<PipeCommand>()
        server.OnCommandReceived.Add(fun command -> received.TrySetResult(command) |> ignore)
        server.StartAsync().Wait()

        let previous = Environment.GetEnvironmentVariable(PipeClient.PipeNameVariable)
        let previous_pane = Environment.GetEnvironmentVariable(PipeClient.PaneIdVariable)
        let mutable connected_client: PipeClient option = None

        try
            Environment.SetEnvironmentVariable(PipeClient.PipeNameVariable, pipe_name)
            Environment.SetEnvironmentVariable(PipeClient.PaneIdVariable, "test-pane")

            let mutable result = PipeClient.TryConnectFromEnvironment()
            let mutable attempt = 1

            while (Result.isError result) && attempt < 50 do
                Thread.Sleep(20)
                result <- PipeClient.TryConnectFromEnvironment()
                attempt <- attempt + 1

            match result with
            | Error error -> Assert.Fail(sprintf "Could not connect to test server: %s" error)
            | Ok client ->
                connected_client <- Some client
                client.SendMessage("echo hi")
                Assert.That(received.Task.Wait(5000), Is.True)
                Assert.That(received.Task.Result.Command, Is.EqualTo("echo hi"))
                Assert.That(received.Task.Result.SourceId, Is.EqualTo("test-pane"))
        finally
            Environment.SetEnvironmentVariable(PipeClient.PipeNameVariable, previous)
            Environment.SetEnvironmentVariable(PipeClient.PaneIdVariable, previous_pane)

            match connected_client with
            | Some client -> (client :> IDisposable).Dispose()
            | None -> ()

            server.StopAsync().Wait()

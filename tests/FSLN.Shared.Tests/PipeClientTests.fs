namespace FSLN.Shared.Tests

open System
open NUnit.Framework
open FSLN.Shared

[<TestFixture>]
type PipeClientTests() =

    [<Test>]
    member _.ConnectFromEnvironmentWithoutVariableFails() : unit =
        let previous = Environment.GetEnvironmentVariable(PipeClient.PipeNameVariable)

        try
            Environment.SetEnvironmentVariable(PipeClient.PipeNameVariable, null)

            match PipeClient.TryConnectFromEnvironment() with
            | Error _ -> ()
            | Ok client ->
                (client :> IDisposable).Dispose()
                Assert.Fail("Expected connection to fail without a pipe name.")
        finally
            Environment.SetEnvironmentVariable(PipeClient.PipeNameVariable, previous)

    [<Test>]
    member _.ConnectFromEnvironmentWithUnknownPipeFails() : unit =
        let previous = Environment.GetEnvironmentVariable(PipeClient.PipeNameVariable)

        try
            let pipe_name = sprintf "fsln-test-missing-%s" (Guid.NewGuid().ToString("N"))
            Environment.SetEnvironmentVariable(PipeClient.PipeNameVariable, pipe_name)

            match PipeClient.TryConnectFromEnvironment() with
            | Error _ -> ()
            | Ok client ->
                (client :> IDisposable).Dispose()
                Assert.Fail("Expected connection to an unknown pipe to fail.")
        finally
            Environment.SetEnvironmentVariable(PipeClient.PipeNameVariable, previous)

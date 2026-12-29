namespace FSLN.Shared

open System
open System.IO
open System.IO.Pipes
open System.Text

type PipeClient private (pipe: NamedPipeClientStream, writer: StreamWriter) =
    static member val PipeNameVariable: string = "FSLN_PIPE"
    static member val PaneIdVariable: string = "FSLN_PANE"

    member this.SendMessage(message: string) : unit =
        if message.Contains('\r') || message.Contains('\n') then
            failwith "Message cannot contain CR or LF"

        lock
            writer
            (fun () ->
                writer.Write(message)
                writer.Write('\n')
                writer.Flush()
            )

    static member TryConnect(name: string) : Result<PipeClient, string> =
        let pipe =
            new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None)

        try
            pipe.Connect(0)

            let encoding = UTF8Encoding(false)
            let reader = new StreamReader(pipe, encoding, false, 1024, true)
            let writer = new StreamWriter(pipe, encoding, 1024, true)

            let source_id =
                match Environment.GetEnvironmentVariable(PipeClient.PaneIdVariable) with
                | null
                | "" -> Environment.ProcessId.ToString()
                | pane_id -> pane_id

            writer.WriteLine(source_id)
            writer.Flush()

            let confirmation = reader.ReadLine()

            if confirmation <> "" then
                failwith $"Unexpected controller confirmation: '{confirmation}'"

            Ok(new PipeClient(pipe, writer))
        with error ->
            pipe.Dispose()
            Error(error.Message)

    static member TryConnectFromEnvironment() : Result<PipeClient, string> =
        match Environment.GetEnvironmentVariable(PipeClient.PipeNameVariable) with
        | null
        | "" -> Error "Not running inside of controller."
        | name -> PipeClient.TryConnect(name)

    interface IDisposable with
        member _.Dispose() : unit =
            writer.Dispose()
            pipe.Dispose()

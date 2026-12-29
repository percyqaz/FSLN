open System
open System.IO
open FSLN.Shared
open FSLN.Files

let entry_point (working_directory: string, config: string seq) : unit =
    let state = State.Create(working_directory, Keymap())
    let render = View(state)

    state.CommandBuffer.AppendCommands(config)
    state.CommandBuffer.Dispatch(state.DispatchMessage, state.Keymap)

    Console.Write(AnsiCodes.EnterSecondScreen)
    let input_thread = InputThread()

    while state.Running do
        render.Redraw()

        match input_thread.TryReadKey(2000) with
        | true, input ->
            try
                state.AddKey(input)
                state.CommandBuffer.Dispatch(state.DispatchMessage, state.Keymap)
            with
            | BufferTooLongException _ as error ->
                eprintfn "%s" error.Message
                state.Running <- false
            | error -> state.StatusLine <- sprintf "Error: %s" error.Message
        | false, _ -> state.Refresh()

    Console.Write(AnsiCodes.LeaveSecondScreen + AnsiCodes.CursorVisible)

let config = ConfigFile.FromUserFile(".fsln", "files")
entry_point(Directory.GetCurrentDirectory(), config.Commands)

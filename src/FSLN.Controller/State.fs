namespace FSLN.Controller

open System
open System.Collections.Concurrent
open System.Text
open System.Threading.Tasks
open FSLN.Shared
open FSLN.Controller

type State =
    private
        {
            mutable Running: bool
            Config: Config
            ProcessTracker: ProcessTracker
            CommandQueue: ConcurrentQueue<PipeCommand>
            Views: ViewStack
            Keymap: Keymap
            mutable StatusLine: string
            CommandBuffer: CommandBuffer
        }

    member private this.ShowCurrentView() : unit =
        match this.Views.Current with
        | None -> this.Running <- false
        | Some view ->
            lock
                this
                (fun () ->
                    view.InvalidateSize()
                    view.AutoResize() |> ignore
                    this.Render()
                )

    member this.OpenViewAsync(config: ViewConfig) : Task =
        task {
            let! _ = this.Views.PushAsync(config, this)
            this.ShowCurrentView()
        }

    member this.HandleCloseAsync(depth: int) : Task =
        task {
            if depth = 0 then do! this.Views.RestartExitedAsync(this) else do! this.Views.PopAsync(depth)

            this.ShowCurrentView()
        }

    member private this.Render() : unit =
        lock
            this
            (fun () ->
                match this.Views.Current with
                | Some view ->
                    Console.Write(
                        view.Render(StringBuilder(), this.StatusLine, this.CommandBuffer.ToString()).ToString()
                    )
                | None -> ()
            )

    member private this.HandleKey(view: View, key: ConsoleKeyInfo) : unit =
        let alt = key.Modifiers &&& ConsoleModifiers.Alt <> ConsoleModifiers.None

        match key.KeyChar with
        | ';' when alt -> this.CommandBuffer.AddKey(ConsoleKeyInfo(':', ConsoleKey.OemComma, false, false, false))
        | _ when this.CommandBuffer.ToString() <> "" -> this.CommandBuffer.AddKey(key)
        | 'h' when alt && view.Right.IsSome -> view.FocusedPane <- LeftPane
        | 'l' when alt && view.Right.IsSome -> view.FocusedPane <- RightPane
        | _ -> view.Focused.SendKey(key)

        if this.CommandBuffer.ToString() <> "" then
            this.CommandBuffer.Dispatch(
                (fun msg ->
                    this
                        .DispatchCommandAsync(
                            msg.Substring(1),
                            this.Views.Current |> Option.exists(fun view -> view.FocusedPane = RightPane)
                        )
                        .GetAwaiter()
                        .GetResult()
                ),
                this.Keymap
            )

    member private this.ReadInput(view: View) : unit =
        let is_current () =
            this.Views.Current |> Option.exists(fun current -> obj.ReferenceEquals(current, view))

        let mutable reading = Console.KeyAvailable

        if reading then
            while reading do
                this.HandleKey(view, Console.ReadKey(true))
                reading <- Console.KeyAvailable && is_current() && view.Focused.State.IsRunning

            this.Render()

    member this.RunAsync(starting_view: string) : Task =

        let main_loop () =
            task {
                match this.Views.Current with
                | None -> ()
                | Some current_view ->
                    current_view.Left.UpdateState()
                    current_view.Right |> Option.iter(_.UpdateState())

                    this.ReadInput(current_view)

                    if current_view.Left.State.IsExited then
                        do! this.HandleCloseAsync(snd current_view.Config.Left)
                    else
                        match current_view.Right with
                        | Some pane when pane.State.IsExited ->
                            do! this.HandleCloseAsync(snd current_view.Config.Right.Value)
                        | _ -> ()

                    match this.Views.Current with
                    | Some view ->
                        lock
                            this
                            (fun () ->
                                if view.AutoResize() then
                                    this.Render()
                            )
                    | None -> ()

                while not(this.CommandQueue.IsEmpty) do
                    match this.CommandQueue.TryDequeue() with
                    | true, cmd ->
                        let is_right =
                            this.Views.Current
                            |> Option.exists(fun view ->
                                view.Right |> Option.exists(fun right -> right.Pty.Pid = cmd.SourcePID)
                            )

                        do! this.DispatchCommandAsync(cmd.Command, is_right)
                    | false, _ -> ()
            }

        task {
            match this.Config.ResolveViewConfig(None, starting_view) with
            | Ok config -> do! this.OpenViewAsync(config)
            | Error reason -> failwithf "Cannot start with view '%s': %s" starting_view reason

            let old_cursor = Console.CursorVisible
            Console.Write("\u001b[?1049h\u001b[2J\u001b[H\u001b[?25l")
            Console.CursorVisible <- false

            let cancel_handler =
                Console.CancelKeyPress.Subscribe(fun args ->
                    args.Cancel <- true

                    match this.Views.Current with
                    | Some view -> view.Focused.SendInterrupt()
                    | None -> ()
                )

            try
                try
                    this.Render()

                    while this.Running do
                        do! main_loop()
                        do! Task.Delay(8)

                    cancel_handler.Dispose()
                    do! this.ProcessTracker.WaitForExit()
                with _ ->
                    this.Views.PopAsync(this.Views.Count).GetAwaiter().GetResult()
            finally
                cancel_handler.Dispose()
                Console.Write("\u001b[0m\u001b[?25h\u001b[?1049l")
                Console.CursorVisible <- old_cursor
        }

    member this.DispatchCommandAsync(command: string, is_right_side: bool) : Task =
        task {
            let split = command.Split(' ', 2)
            let cmd = split.[0].Trim()
            let args = if split.Length > 1 then split.[1].Trim() else ""

            match cmd with
            | "q"
            | "exit" -> do! this.HandleCloseAsync(1)
            | "echo" -> this.StatusLine <- args
            | "show" ->
                match this.Config.ResolveViewConfig(this.Views.Current |> Option.map _.Config, args) with
                | Error reason -> this.StatusLine <- reason
                | Ok view -> do! this.OpenViewAsync(view)
            | "aside" when is_right_side ->
                match this.Config.ResolveViewConfig(this.Views.Current |> Option.map _.Config, args + " | .") with
                | Error reason -> this.StatusLine <- reason
                | Ok view -> do! this.OpenViewAsync(view)
            | "aside" ->
                match this.Config.ResolveViewConfig(this.Views.Current |> Option.map _.Config, ". | " + args) with
                | Error reason -> this.StatusLine <- reason
                | Ok view -> do! this.OpenViewAsync(view)
            | "atop" when is_right_side ->
                match this.Config.ResolveViewConfig(this.Views.Current |> Option.map _.Config, ". | " + args) with
                | Error reason -> this.StatusLine <- reason
                | Ok view -> do! this.OpenViewAsync(view)
            | "atop" ->
                let has_right_pane = this.Views.Current |> Option.exists _.Right.IsSome
                let expr = if has_right_pane then args + " | ." else args

                match this.Config.ResolveViewConfig(this.Views.Current |> Option.map _.Config, expr) with
                | Error reason -> this.StatusLine <- reason
                | Ok view -> do! this.OpenViewAsync(view)
            | _ -> this.StatusLine <- sprintf "Unrecognised command: '%s'" cmd

            this.Render()
        }

    member this.QueueCommand(command: PipeCommand) : unit = this.CommandQueue.Enqueue(command)

    static member TryCreate() : Result<State, string> =

        let config =
            try
                let config = Config()

                for line in ConfigFile.FromUserFile(".fsln", "views").Commands do
                    match config.ParseConfigLine(line) with
                    | Ok() -> ()
                    | Error reason -> failwithf "Error: %s\nAt line: %s" reason line

                Ok config
            with error ->
                Error $"Could not read controller configuration: {error.Message}"

        match config with
        | Error reason -> Error reason
        | Ok config ->
            let tracker = ProcessTracker.Create()

            Ok
                {
                    Running = true
                    Config = config
                    ProcessTracker = tracker
                    Views = ViewStack.Create(tracker)
                    CommandQueue = ConcurrentQueue()
                    StatusLine = ""
                    Keymap = Keymap()
                    CommandBuffer = CommandBuffer()
                }

    interface IState with
        override this.Rerender() : unit = this.Render()

        override this.IsVisible(proc: Process) : bool =
            match this.Views.Current with
            | Some view ->
                obj.ReferenceEquals(view.Left, proc)
                || view.Right |> Option.exists(fun right -> obj.ReferenceEquals(right, proc))
            | None -> false

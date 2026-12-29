namespace FSLN.Controller

open System.Threading.Tasks
open FSLN.Controller

type ViewStack =
    private
        {
            Views: ResizeArray<View>
            Tracker: ProcessTracker
        }

    static member Create(tracker: ProcessTracker) : ViewStack =
        { Views = ResizeArray(); Tracker = tracker }

    member this.Count: int = this.Views.Count

    member this.Current: View option =
        lock this.Views (fun () -> if this.Views.Count = 0 then None else Some this.Views.[this.Views.Count - 1])

    member this.PushAsync(config: ViewConfig, state: IState) : Task<View> =
        task {
            let! left = this.Tracker.Acquire(fst config.Left, state)

            let! right =
                task {
                    match config.Right with
                    | None -> return None
                    | Some right ->
                        let! pane = this.Tracker.Acquire(fst right, state)
                        return Some pane
                }

            let view =
                {
                    Config = config
                    Left = left
                    Right = right
                    FocusedPane = LeftPane
                    Height = 0
                    Width = 0
                }

            lock this.Views (fun () -> this.Views.Add(view))
            return view
        }

    member this.PopAsync(depth: int) : Task =
        task {
            let mutable remaining = depth

            while remaining > 0 && this.Views.Count > 0 do
                let view = this.Views.[this.Views.Count - 1]
                lock this.Views (fun () -> this.Views.RemoveAt(this.Views.Count - 1))
                do! this.Tracker.Release(view.Left)

                match view.Right with
                | Some right -> do! this.Tracker.Release(right)
                | None -> ()

                remaining <- remaining - 1
        }

    member this.RestartExitedAsync(state: IState) : Task =
        task {
            match this.Current with
            | None -> ()
            | Some view ->
                if view.Left.State.IsExited then
                    let old = view.Left
                    let! fresh = this.Tracker.Acquire(old.Config, state)
                    view.Left <- fresh
                    do! this.Tracker.Release(old)

                match view.Right with
                | Some old when old.State.IsExited ->
                    let! fresh = this.Tracker.Acquire(old.Config, state)
                    view.Right <- Some fresh
                    do! this.Tracker.Release(old)
                | _ -> ()
        }

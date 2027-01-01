namespace FSLN.Solution

open System
open System.IO

type FolderWatcher(path: string) =

    let mutable latest_change = 0L

    let watcher =
        new FileSystemWatcher(
            path,
            IncludeSubdirectories = true,
            InternalBufferSize = 65536,
            NotifyFilter = (NotifyFilters.FileName ||| NotifyFilters.DirectoryName)
        )

    let note_change () : unit =
        let now = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        lock watcher (fun () -> latest_change <- max latest_change now)

    let is_relevant (relative_path: string) : bool =
        isNull relative_path || not(relative_path.Split([| '/'; '\\' |]) |> Array.exists Path.is_ignored_folder)

    do
        watcher.Created.Add(fun ev ->
            if is_relevant ev.Name then
                note_change()
        )

        watcher.Deleted.Add(fun ev ->
            if is_relevant ev.Name then
                note_change()
        )

        watcher.Renamed.Add(fun ev ->
            if is_relevant ev.Name || is_relevant ev.OldName then
                note_change()
        )

        watcher.Error.Add(fun _ -> note_change())
        watcher.EnableRaisingEvents <- true

    member this.LatestChange: int64 = lock watcher (fun () -> latest_change)

    interface IDisposable with
        member this.Dispose() : unit = watcher.Dispose()

namespace FSLN.Solution

open System
open System.IO

type FileSystemProject =
    {
        ProjectFilePath: string
        BaseDirectory: string
        Ordering: OrderFile
        Watcher: FolderWatcher
        mutable LastSeenUtc: int64
    }

    static member CreateFromFslnproj(workspace: Workspace, file: string) : FileSystemProject =
        let relative_path = File.ReadAllText(file).Trim()

        let project_path =
            Path.TrimEndingDirectorySeparator(Path.normalise(Path.Combine(workspace.RootPath, relative_path)))

        let watcher = new FolderWatcher(project_path)

        {
            ProjectFilePath = Path.normalise(file)
            BaseDirectory = project_path
            Ordering = workspace.Ordering
            Watcher = watcher
            LastSeenUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        }

    static member CreateFromCsproj(workspace: Workspace, file: string) : FileSystemProject =
        let project_containing_folder = Path.get_directory_name(file)
        let watcher = new FolderWatcher(project_containing_folder)

        {
            ProjectFilePath = Path.normalise(file)
            BaseDirectory = project_containing_folder
            Ordering = workspace.Ordering
            Watcher = watcher
            LastSeenUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        }

    member this.Save() : unit =
        this.Ordering.Save()
        this.LastSeenUtc <- DateTimeOffset.UtcNow.ToUnixTimeSeconds()

    member this.HasExternalChange() : bool =
        let ONE_SECOND_LEADWAY_FOR_THREAD = 1L
        this.Watcher.LatestChange > this.LastSeenUtc + ONE_SECOND_LEADWAY_FOR_THREAD

    interface IDisposable with
        member this.Dispose() : unit = (this.Watcher :> IDisposable).Dispose()

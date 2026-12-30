namespace FSLN.Solution

open System
open System.IO
open Microsoft.Build.Construction

type FSharpProject =
    {
        ProjectFilePath: string
        BaseDirectory: string
        RootElement: ProjectRootElement
        mutable LastSeenUtc: int64
    }

    static member Create(path_to_project: string) : FSharpProject =
        let project_containing_folder = Path.get_directory_name(path_to_project)
        let project_file = ProjectRootElement.Open(path_to_project)

        {
            ProjectFilePath = path_to_project.Replace('\\', '/')
            BaseDirectory = project_containing_folder
            RootElement = project_file
            LastSeenUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        }

    member this.Save() : unit =
        this.RootElement.Save()
        this.LastSeenUtc <- DateTimeOffset.UtcNow.ToUnixTimeSeconds()

    member this.HasExternalChange() : bool =
        let last_write =
            DateTimeOffset(File.GetLastWriteTimeUtc(this.ProjectFilePath)).ToUnixTimeSeconds()

        last_write > this.LastSeenUtc

namespace FSLN.Solution

type ProjectGuts =
    | FileSystem of FileSystemProject
    | FSharp of FSharpProject

    member this.ProjectFilePath: string =
        match this with
        | FileSystem fs -> fs.ProjectFilePath
        | FSharp fs -> fs.ProjectFilePath

    member this.BaseDirectory: string =
        match this with
        | FileSystem fs -> fs.BaseDirectory
        | FSharp fs -> fs.BaseDirectory

    member this.Save() : unit =
        match this with
        | FSharp fs -> fs.RootElement.Save()
        | FileSystem fs -> fs.Ordering.Save()

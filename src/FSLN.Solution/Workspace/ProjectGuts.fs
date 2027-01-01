namespace FSLN.Solution

open System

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

    member this.HasExternalChange() : bool =
        match this with
        | FileSystem fs -> fs.HasExternalChange()
        | FSharp fs -> fs.HasExternalChange()

    member this.Save() : unit =
        match this with
        | FSharp fs -> fs.Save()
        | FileSystem fs -> fs.Save()

    interface IDisposable with
        member this.Dispose() : unit =
            match this with
            | FSharp _ -> ()
            | FileSystem fs -> (fs :> IDisposable).Dispose()

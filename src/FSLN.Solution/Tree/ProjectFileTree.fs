namespace FSLN.Solution

open System
open System.IO
open Microsoft.Build.Construction

[<RequireQualifiedAccess>]
type Parent =
    | Project of ProjectFileTree
    | Folder of FileTreeFolder

    member this.FullFolderPath =
        match this with
        | Project project -> project.Guts.BaseDirectory
        | Folder folder -> folder.FullPath

    member this.Children =
        match this with
        | Project project -> project.Children
        | Folder folder -> folder.Children

and [<ReferenceEquality>] FileTreeFile =
    {
        mutable Name: string
        mutable FullPath: string
        mutable Parent: Parent
        mutable ProjectItemElement: ProjectItemElement option
    }

    member this.ParentProject: ProjectFileTree =
        match this.Parent with
        | Parent.Folder parent_folder -> parent_folder.ParentProject
        | Parent.Project parent_project -> parent_project

and [<ReferenceEquality>] FileTreeFolder =
    {
        mutable Name: string
        mutable FullPath: string
        mutable Parent: Parent
        Children: ResizeArray<FileTreeEntry>
    }

    member this.EnumerateFiles() : FileTreeFile seq =
        seq {
            for child in this.Children do
                match child with
                | File file -> yield file
                | Folder folder -> yield! folder.EnumerateFiles()
        }

    member this.EnumerateSubfolders() : FileTreeFolder seq =
        seq {
            for child in this.Children do
                match child with
                | File _ -> ()
                | Folder folder ->
                    yield folder
                    yield! folder.EnumerateSubfolders()
        }

    member this.ParentProject: ProjectFileTree =
        match this.Parent with
        | Parent.Folder parent_folder -> parent_folder.ParentProject
        | Parent.Project parent_project -> parent_project

and FileTreeEntry =
    | File of FileTreeFile
    | Folder of FileTreeFolder

    member this.Name
        with get () =
            match this with
            | File f -> f.Name
            | Folder f -> f.Name
        and set (v: string) =
            match this with
            | File f -> f.Name <- v
            | Folder f -> f.Name <- v

    member this.FullPath
        with get () =
            match this with
            | File f -> f.FullPath
            | Folder f -> f.FullPath
        and set (v: string) =
            match this with
            | File f -> f.FullPath <- v
            | Folder f -> f.FullPath <- v

    member this.Parent
        with get () =
            match this with
            | File f -> f.Parent
            | Folder f -> f.Parent
        and set (v: Parent) =
            match this with
            | File f -> f.Parent <- v
            | Folder f -> f.Parent <- v

    member this.ParentProject =
        match this with
        | File f -> f.ParentProject
        | Folder f -> f.ParentProject

and ProjectFileTree =
    {
        Name: string
        Guts: ProjectGuts
        Children: ResizeArray<FileTreeEntry>
        mutable LastSeenUtc: int64
    }

    member this.FullPath: string = this.Guts.ProjectFilePath

    member this.IncludePath(file_path: string) : string =
        file_path.Replace('\\', '/').Replace(Path.get_directory_name(this.FullPath) + "/", "").Replace('/', '\\')

    member this.Save() : unit =
        this.Guts.Save()
        this.LastSeenUtc <- DateTimeOffset.UtcNow.ToUnixTimeSeconds()

    member this.HasExternalChange() : bool =
        let last_write =
            DateTimeOffset(File.GetLastWriteTimeUtc(this.FullPath)).ToUnixTimeSeconds()

        last_write > this.LastSeenUtc

    member this.EnumerateFiles() : FileTreeFile seq =
        seq {
            for child in this.Children do
                match child with
                | File file -> yield file
                | Folder folder -> yield! folder.EnumerateFiles()
        }

    member this.EnumerateSubfolders() : FileTreeFolder seq =
        seq {
            for child in this.Children do
                match child with
                | File _ -> ()
                | Folder folder ->
                    yield folder
                    yield! folder.EnumerateSubfolders()
        }

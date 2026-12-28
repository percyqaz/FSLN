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
        | Project project -> Path.get_directory_name(project.FullPath)
        | Folder folder -> folder.FullPath

    member this.Children =
        match this with
        | Project project -> project.Children
        | Folder folder -> folder.Children

    member this.AddChild(child: FileTreeEntry) : unit =
        this.Children.Add(child.WithParent(this))

    member this.TryFindFile(name: string) : FileTreeFile option =
        this.Children
        |> Seq.tryPick(
            function
            | FileTreeEntry.File file when file.Name = name -> Some(file)
            | _ -> None
        )

    member this.TryFindFolder(name: string) : FileTreeFolder option =
        this.Children
        |> Seq.tryPick(
            function
            | FileTreeEntry.Folder folder when folder.Name = name -> Some(folder)
            | _ -> None
        )

and FileTreeFile =
    {
        Name: string
        FullPath: string
        ProjectItemElement: ProjectItemElement option
        Parent: Parent
    }

    member this.ParentProject: ProjectFileTree =
        match this.Parent with
        | Parent.Folder parent_folder -> parent_folder.ParentProject
        | Parent.Project parent_project -> parent_project

and FileTreeFolder =
    {
        Name: string
        FullPath: string
        Children: ResizeArray<FileTreeEntry>
        Parent: Parent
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

    member this.Name =
        match this with
        | File f -> f.Name
        | Folder f -> f.Name

    member this.WithName(name: string) : FileTreeEntry =
        match this with
        | File f -> File { f with Name = name }
        | Folder f -> Folder { f with Name = name }

    member this.FullPath =
        match this with
        | File f -> f.FullPath
        | Folder f -> f.FullPath

    member this.Parent =
        match this with
        | File f -> f.Parent
        | Folder f -> f.Parent

    member this.ParentProject =
        match this with
        | File f -> f.ParentProject
        | Folder f -> f.ParentProject

    member this.WithParent(parent: Parent) : FileTreeEntry =
        match this with
        | File f -> File { f with Parent = parent }
        | Folder f -> Folder { f with Parent = parent }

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

namespace FSLN.Solution

open System
open System.IO
open System.Runtime.CompilerServices
open Microsoft.Build.Construction
open FSLN.Solution

type FileTreeFileOperations =

    static let validate_name (name: string) : bool =
        name.Trim().TrimEnd('.').Replace("..", "") = name
        && String.forall (fun c -> Char.IsAsciiLetterOrDigit(c) || c = '.' || c = '_' || c = ' ') name

    static let rec resolve_path (parent: Parent, parts: string list) : Result<Parent * string, string> =
        match parts with
        | [ name ] -> if validate_name(name) then Ok(parent, name) else Error "Invalid file name"
        | path_segment :: remaining ->
            if path_segment = ".." then
                match parent with
                | Parent.Folder folder -> resolve_path(folder.Parent, remaining)
                | Parent.Project _ -> Error "Path is outside project!"

            elif validate_name(path_segment) then
                match parent.TryFindFolder(path_segment) with
                | Some existing_folder -> resolve_path(Parent.Folder(existing_folder), remaining)
                | None ->
                    let new_path =
                        match parent with
                        | Parent.Folder folder -> folder.FullPath
                        | Parent.Project project -> Path.get_directory_name(project.FullPath)
                        + "/"
                        + path_segment

                    let new_folder: FileTreeFolder =
                        {
                            Name = path_segment
                            Parent = parent
                            FullPath = new_path
                            Children = ResizeArray()
                        }

                    resolve_path(Parent.Folder(new_folder), remaining)
            else
                Error "Invalid path segment"

        | [] -> Error "empty parts passed!"

    static let rec find_lowest_neighbor (parent: Parent) : FileTreeFile option =
        let children = parent.Children

        if children.Count = 0 then
            match parent with
            | Parent.Project _ -> None
            | Parent.Folder folder -> find_lowest_neighbor(folder.Parent)
        else
            let last_child = children.[children.Count - 1]

            match last_child with
            | FileTreeEntry.File file -> Some file
            | FileTreeEntry.Folder folder -> find_lowest_neighbor(Parent.Folder(folder))

    static let insert_after_neighbor
        (project: ProjectFileTree, relative_path: string, neighbor: FileTreeFile option)
        : ProjectItemElement option =
        match project.Guts with
        | FileSystem _ -> None
        | FSharp fs ->
            let added_item = fs.RootElement.AddItem("Compile", relative_path)

            match neighbor with
            | Some { ProjectItemElement = Some neighbor_element } ->
                added_item.Parent.RemoveChild(added_item)
                neighbor_element.Parent.InsertAfterChild(added_item, neighbor_element)
            | _ -> ()

            Some added_item

    static let rec connect_to_tree (parent: Parent, item: FileTreeEntry) : unit =
        let children = parent.Children
        let parent_needs_connecting = children.Count = 0
        children.Add(item)

        if parent_needs_connecting then
            match parent with
            | Parent.Project _ -> ()
            | Parent.Folder folder -> connect_to_tree(folder.Parent, Folder folder)

    static let rec remove_from_tree (parent: Parent, item: FileTreeEntry) : unit =
        let children = parent.Children
        children.Remove(item) |> ignore
        let parent_needs_removing = children.Count = 0

        if parent_needs_removing then
            match parent with
            | Parent.Project _ -> ()
            | Parent.Folder folder -> remove_from_tree(folder.Parent, Folder folder)

    [<Extension>]
    static member TryAdd(project: ProjectFileTree, parent: Parent, new_name_or_path: string) : Result<unit, string> =
        let directory_parts =
            new_name_or_path.Replace('\\', '/').Split('/', StringSplitOptions.None) |> List.ofArray

        match resolve_path(parent, directory_parts) with
        | Error reason -> Error reason
        | Ok(new_parent, file_name) ->
            let new_parent_full_path =
                match new_parent with
                | Parent.Folder folder -> folder.FullPath
                | Parent.Project project -> Path.get_directory_name(project.FullPath)

            let added_item_full_path = new_parent_full_path + "/" + file_name

            if new_parent.TryFindFile(file_name).IsSome || File.Exists(added_item_full_path) then
                Error "File already exists"
            else

            let added_item_relative_path =
                added_item_full_path
                    .Replace(Path.get_directory_name(project.FullPath) + Path.AltDirectorySeparatorChar.ToString(), "")
                    .Replace('/', '\\')

            let added_project_item =
                insert_after_neighbor(project, added_item_relative_path, find_lowest_neighbor(new_parent))

            let tree_file =
                File
                    {
                        Name = file_name
                        FullPath = added_item_full_path
                        ProjectItemElement = added_project_item
                        Parent = new_parent
                    }

            Directory.CreateDirectory(Path.GetDirectoryName(added_item_full_path)) |> ignore
            File.Create(added_item_full_path).Dispose()
            project.Save()
            connect_to_tree(new_parent, tree_file)
            Ok()

    [<Extension>]
    static member TryMove
        (project: ProjectFileTree, file: FileTreeFile, new_name_or_path: string)
        : Result<unit, string> =
        let directory_parts =
            new_name_or_path.Replace('\\', '/').Split('/', StringSplitOptions.None) |> List.ofArray

        match resolve_path(file.Parent, directory_parts) with
        | Error reason -> Error reason
        | Ok(new_parent, file_name) ->
            let new_parent_full_path =
                match new_parent with
                | Parent.Folder folder -> folder.FullPath
                | Parent.Project project -> Path.get_directory_name(project.FullPath)

            let moved_item_full_path = new_parent_full_path + "/" + file_name

            if new_parent.TryFindFile(file_name).IsSome || File.Exists(moved_item_full_path) then
                Error "File already exists"
            else

            let moved_item_relative_path =
                moved_item_full_path
                    .Replace(Path.get_directory_name(project.FullPath) + Path.AltDirectorySeparatorChar.ToString(), "")
                    .Replace('/', '\\')

            let insertion_neighbor =
                if new_parent = file.Parent then Some file else find_lowest_neighbor(new_parent)

            let new_project_item =
                insert_after_neighbor(project, moved_item_relative_path, insertion_neighbor)

            match file.ProjectItemElement with
            | Some p -> p.Parent.RemoveChild(p)
            | None -> ()

            let new_tree_file =
                File
                    {
                        Name = file_name
                        FullPath = moved_item_full_path
                        ProjectItemElement = new_project_item
                        Parent = new_parent
                    }

            Directory.CreateDirectory(Path.GetDirectoryName(moved_item_full_path)) |> ignore
            File.Move(file.FullPath, moved_item_full_path)
            project.Save()
            connect_to_tree(new_parent, new_tree_file)
            remove_from_tree(file.Parent, File file)
            Ok()

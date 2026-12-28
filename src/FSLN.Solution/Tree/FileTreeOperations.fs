namespace FSLN.Solution

open System
open System.IO
open System.Runtime.CompilerServices
open Microsoft.Build.Construction
open FSLN.Solution

type FileTreeOperations =

    static let validate_name (name: string) : bool =
        name.Trim().TrimEnd('.').Replace("..", "") = name
        && String.forall (fun c -> Char.IsAsciiLetterOrDigit(c) || c = '.' || c = '_' || c = ' ') name

    static let merge_folders_if_needed
        (entry_one: FileTreeEntry, entry_two: FileTreeEntry, siblings: ResizeArray<FileTreeEntry>)
        : unit =
        match entry_one, entry_two with
        | Folder a, Folder b when a.FullPath = b.FullPath ->
            a.Children.AddRange(b.Children |> Seq.map _.WithParent(Parent.Folder(a)))
            siblings.Remove(entry_two) |> ignore
        | _ -> ()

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
    static member AddFile
        (project: ProjectFileTree, selected: FileTreeEntry, name: string)
        : Result<FileTreeFile, string> =
        if not(validate_name(name)) then
            Error "Invalid file name"
        else
            let parent, insert_pos =
                match selected with
                | FileTreeEntry.File file ->
                    let siblings = file.Parent.Children
                    let insert_pos = siblings.IndexOf(File file) + 1
                    file.Parent, insert_pos
                | FileTreeEntry.Folder folder ->
                    let insert_pos = folder.Children.Count
                    Parent.Folder(folder), insert_pos

            let new_full_path = parent.FullFolderPath + "/" + name

            if File.Exists(new_full_path) then
                Error("File already exists!")

            else
                File.Create(new_full_path).Dispose()

                let tree_item =
                    match project.Guts with
                    | FSharp fs ->
                        match find_lowest_neighbor(parent) |> Option.bind _.ProjectItemElement with
                        | Some insert_after ->
                            let new_item =
                                fs.RootElement.CreateItemElement("Compile", project.IncludePath(new_full_path))

                            insert_after.Parent.InsertAfterChild(new_item, insert_after)

                            Ok
                                {
                                    Name = name
                                    FullPath = new_full_path
                                    Parent = parent
                                    ProjectItemElement = Some new_item
                                }
                        | None -> Error("Don't know how to insert into empty fsproj")
                    | FileSystem _ ->
                        Ok
                            {
                                Name = name
                                FullPath = new_full_path
                                Parent = parent
                                ProjectItemElement = None
                            }

                match tree_item with
                | Error reason -> Error reason
                | Ok item ->
                    parent.Children.Insert(insert_pos, File item)
                    project.Save()
                    Ok item

    [<Extension>]
    static member Delete(project: ProjectFileTree, item: FileTreeEntry) : Result<FileTreeEntry, string> =

        let rec find_delete_root (to_delete: FileTreeEntry) : (FileTreeEntry * FileTreeEntry) option =
            let siblings = to_delete.Parent.Children

            if siblings.Count = 1 then
                match to_delete.Parent with
                | Parent.Project _ -> None
                | Parent.Folder parent_folder -> find_delete_root(Folder parent_folder)
            else
                let sibling_to_select = (siblings.IndexOf(to_delete) + 1) % siblings.Count
                Some(to_delete, siblings.[sibling_to_select])

        match find_delete_root(item) with
        | None -> Error "Can't delete last file in project!"
        | Some(to_delete, sibling_to_select) ->
            match to_delete with
            | Folder f ->
                for delete_file in f.EnumerateFiles() do
                    match delete_file.ProjectItemElement with
                    | Some project_item_element -> project_item_element.Parent.RemoveChild(project_item_element)
                    | None -> ()

                    File.Delete(delete_file.FullPath)
            | File f ->
                match f.ProjectItemElement with
                | Some project_item_element -> project_item_element.Parent.RemoveChild(project_item_element)
                | None -> ()

                File.Delete(f.FullPath)

            sibling_to_select.Parent.Children.Remove(to_delete) |> ignore
            project.Save()
            Ok(sibling_to_select)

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

    [<Extension>]
    static member private SwapOrder(project: ProjectFileTree, above: FileTreeEntry, below: FileTreeEntry) : unit =

        let swap_fsharp_order (above: FileTreeFile seq, below: FileTreeFile seq) : unit =
            let first_above_file = (Seq.head above).ProjectItemElement.Value
            let parent = first_above_file.Parent

            for file in below |> Seq.map _.ProjectItemElement.Value do
                file.Parent.RemoveChild(file)
                parent.InsertBeforeChild(file, first_above_file)

        let swap_file_system_order (ordering: OrderFile, above: FileTreeEntry, below: FileTreeEntry) : unit =
            let siblings = above.Parent.Children
            ordering.StorePreservingOrder(siblings |> Seq.map _.FullPath)
            ordering.PlaceAfter([ above.FullPath ], below.FullPath)

        match project.Guts with
        | FileSystem fs -> swap_file_system_order(fs.Ordering, above, below)
        | FSharp _ ->
            let inline as_file_seq (entry: FileTreeEntry) : FileTreeFile seq =
                match entry with
                | File file -> [ file ]
                | Folder folder -> folder.EnumerateFiles()

            swap_fsharp_order(as_file_seq(above), as_file_seq(below))

        project.Save()

    [<Extension>]
    static member MoveInside(project: ProjectFileTree, item: FileTreeEntry) : FileTreeEntry =
        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)

        if pos > 0 then
            match siblings.[pos - 1] with
            | FileTreeEntry.File _ -> item
            | FileTreeEntry.Folder folder ->

            let get_new_full_path (move_file: FileTreeEntry) : string =
                let relative_to_root = move_file.FullPath.Substring(item.FullPath.Length)
                folder.FullPath + "/" + item.Name + relative_to_root

            let rec transform_item (move: FileTreeEntry, parent: Parent) : FileTreeEntry =
                match move with
                | FileTreeEntry.File move_file ->
                    let new_full_path = get_new_full_path(FileTreeEntry.File(move_file))

                    match project.Guts with
                    | FileSystem _ -> ()
                    | FSharp _ ->
                        let project_item_element = move_file.ProjectItemElement.Value
                        project_item_element.Include <- project.IncludePath(new_full_path)

                    Directory.CreateDirectory(Path.GetDirectoryName(new_full_path)) |> ignore
                    File.Move(move_file.FullPath, new_full_path)

                    FileTreeEntry.File({ move_file with FullPath = new_full_path; Parent = parent })
                | FileTreeEntry.Folder move_folder ->
                    let new_full_path = get_new_full_path(FileTreeEntry.Folder(move_folder))

                    let new_folder =
                        { move_folder with FullPath = new_full_path; Parent = parent; Children = ResizeArray() }

                    for child in move_folder.Children do
                        new_folder.Children.Add(transform_item(child, Parent.Folder(new_folder)))

                    Folder new_folder

            siblings.RemoveAt(pos)
            let transformed = transform_item(item, Parent.Folder(folder))
            folder.Children.Add(transformed)

            if pos < siblings.Count then
                merge_folders_if_needed(siblings.[pos - 1], siblings.[pos], siblings)

            project.Save()
            transformed
        else
            item

    [<Extension>]
    static member MoveOutside(project: ProjectFileTree, item: FileTreeEntry) : FileTreeEntry =
        match item.Parent with
        | Parent.Project _ -> item
        | Parent.Folder containing_folder ->
            let new_parent = containing_folder.Parent

            let get_new_full_path (move_file: FileTreeEntry) : string =
                let relative_to_root =
                    move_file.FullPath.Substring(containing_folder.FullPath.Length)

                new_parent.FullFolderPath + relative_to_root

            let rec transform_item (move: FileTreeEntry, parent: Parent) : FileTreeEntry =
                match move with
                | FileTreeEntry.File move_file ->
                    let new_full_path = get_new_full_path(FileTreeEntry.File(move_file))

                    match project.Guts with
                    | FileSystem _ -> failwith "nyi"
                    | FSharp _ ->
                        let project_item_element = move_file.ProjectItemElement.Value
                        project_item_element.Include <- project.IncludePath(new_full_path)

                    Directory.CreateDirectory(Path.GetDirectoryName(new_full_path)) |> ignore
                    File.Move(move_file.FullPath, new_full_path)

                    FileTreeEntry.File({ move_file with FullPath = new_full_path; Parent = parent })
                | FileTreeEntry.Folder move_folder ->
                    let new_full_path = get_new_full_path(FileTreeEntry.Folder(move_folder))

                    let new_folder =
                        { move_folder with FullPath = new_full_path; Parent = parent; Children = ResizeArray() }

                    for child in move_folder.Children do
                        new_folder.Children.Add(transform_item(child, Parent.Folder(new_folder)))

                    Folder new_folder

            let new_siblings = new_parent.Children
            let new_pos = new_siblings.IndexOf(Folder containing_folder)
            new_siblings.RemoveAt(new_pos)

            let siblings = containing_folder.Children
            let pos = siblings.IndexOf(item)

            if pos + 1 < siblings.Count then
                let after_folder = { containing_folder with Children = ResizeArray() }

                for i = pos + 1 to siblings.Count - 1 do
                    after_folder.Children.Add(siblings.[i].WithParent(Parent.Folder(after_folder)))

                new_siblings.Insert(new_pos, Folder after_folder)

            let transformed = transform_item(item, new_parent)
            new_siblings.Insert(new_pos, transformed)

            if pos > 0 then
                let before_folder = { containing_folder with Children = ResizeArray() }

                for i = 0 to pos - 1 do
                    before_folder.Children.Add(siblings.[i].WithParent(Parent.Folder(before_folder)))

                new_siblings.Insert(new_pos, Folder before_folder)

            elif siblings.Count = 0 then
                Directory.Delete(containing_folder.FullPath)

            project.Save()
            transformed

    [<Extension>]
    static member MoveUp(project: ProjectFileTree, item: FileTreeEntry) : unit =
        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)

        if pos > 0 then
            siblings.RemoveAt(pos)
            siblings.Insert(pos - 1, item)

            let swapped_with = siblings.[pos]
            project.SwapOrder(swapped_with, item)

            if pos >= 2 then
                merge_folders_if_needed(siblings.[pos - 1], siblings.[pos - 2], siblings)

            if pos + 1 < siblings.Count then
                merge_folders_if_needed(siblings.[pos], siblings.[pos + 1], siblings)

    [<Extension>]
    static member MoveDown(project: ProjectFileTree, item: FileTreeEntry) : unit =
        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)

        if pos + 1 < siblings.Count then
            siblings.RemoveAt(pos)
            siblings.Insert(pos + 1, item)

            let swapped_with = siblings.[pos]
            project.SwapOrder(item, swapped_with)

            if pos + 2 < siblings.Count then
                merge_folders_if_needed(siblings.[pos + 1], siblings.[pos + 2], siblings)

            if pos >= 1 then
                merge_folders_if_needed(siblings.[pos - 1], siblings.[pos], siblings)

    [<Extension>]
    static member MoveUp(solution: Solution, project: ProjectFileTree) : unit =
        let siblings = solution.Projects
        let pos = siblings.IndexOf(project)

        if pos > 0 then
            siblings.RemoveAt(pos)
            siblings.Insert(pos - 1, project)

            solution.Ordering.StorePreservingOrder(siblings |> Seq.map _.FullPath)
            solution.Ordering.PlaceAfter([ siblings.[pos].FullPath ], project.FullPath)
            solution.Ordering.Save()

    [<Extension>]
    static member MoveDown(solution: Solution, project: ProjectFileTree) : unit =
        let siblings = solution.Projects
        let pos = siblings.IndexOf(project)

        if pos + 1 < siblings.Count then
            siblings.RemoveAt(pos)
            siblings.Insert(pos + 1, project)

            solution.Ordering.StorePreservingOrder(siblings |> Seq.map _.FullPath)
            solution.Ordering.PlaceAfter([ project.FullPath ], siblings.[pos].FullPath)
            solution.Ordering.Save()

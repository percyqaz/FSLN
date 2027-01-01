namespace FSLN.Solution

open System
open System.IO
open System.Runtime.CompilerServices
open FSLN.Solution

type FileTreeOperations =

    static let validate_name (name: string) : bool =
        name.Trim().TrimEnd('.').Replace("..", "") = name
        && String.forall (fun c -> Char.IsAsciiLetterOrDigit(c) || c = '.' || c = '_' || c = ' ') name

    static let delete_file_if_exists (path: string) : unit =
        if File.Exists(path) then
            File.Delete(path)

    static let rec merge_folders (ref: FileTreeEntry, siblings: ResizeArray<FileTreeEntry>) : FileTreeEntry =

        let try_merge (entry_a: FileTreeEntry, entry_b: FileTreeEntry) : FileTreeFolder option =
            match entry_a, entry_b with
            | Folder a, Folder b when a.FullPath = b.FullPath ->
                for child in b.Children do
                    match child with
                    | File file -> file.Parent <- Parent.Folder(a)
                    | Folder folder -> folder.Parent <- Parent.Folder(a)

                a.Children.AddRange(b.Children)
                siblings.Remove(entry_b) |> ignore
                Some a
            | _ -> None

        let mutable new_reference = ref
        let mutable i = 0

        while i + 1 < siblings.Count do
            let upper, lower = siblings.[i], siblings.[i + 1]

            match try_merge(upper, lower) with
            | Some merged_folder ->
                if lower = ref then
                    new_reference <- upper

                new_reference <- merge_folders(new_reference, merged_folder.Children)
            | None -> i <- i + 1

        new_reference

    [<TailCall>]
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

    static let swap_order (project: ProjectFileTree, above: FileTreeEntry, below: FileTreeEntry) : unit =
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
    static member NewFile
        (project: ProjectFileTree, selected: FileTreeEntry, name: string)
        : Result<FileTreeFile, string> =
        if not(validate_name(name)) then
            Error "Invalid name"
        else

        let parent =
            match selected with
            | FileTreeEntry.File file -> file.Parent
            | FileTreeEntry.Folder folder -> Parent.Folder(folder)

        let insert_pos =
            match project.Guts, selected with
            | FSharp _, FileTreeEntry.File _ -> parent.Children.IndexOf(selected) + 1
            | _ -> parent.Children.Count

        let new_full_path = parent.FullFolderPath + "/" + name

        if Path.Exists(new_full_path) then
            Error("Target already exists!")
        else

        File.Create(new_full_path).Dispose()

        let tree_item =
            match project.Guts with
            | FSharp fs ->
                let neighbor =
                    match selected with
                    | FileTreeEntry.File file -> Some file
                    | FileTreeEntry.Folder _ -> find_lowest_neighbor(parent)

                match neighbor |> Option.bind _.ProjectItemElement with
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
                | None -> Error("Can't insert into empty fsproj")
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

            match project.Guts with
            | FileSystem fs -> fs.Ordering.StorePreservingOrder(parent.Children |> Seq.map _.FullPath)
            | FSharp _ -> ()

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

                    delete_file_if_exists(delete_file.FullPath)
            | File f ->
                match f.ProjectItemElement with
                | Some project_item_element -> project_item_element.Parent.RemoveChild(project_item_element)
                | None -> ()

                delete_file_if_exists(f.FullPath)

            sibling_to_select.Parent.Children.Remove(to_delete) |> ignore
            project.Save()
            Path.delete_empty_folders(project.Guts.BaseDirectory)
            Ok(merge_folders(sibling_to_select, sibling_to_select.Parent.Children))

    [<Extension>]
    static member Rename
        (project: ProjectFileTree, item: FileTreeEntry, new_name: string)
        : Result<FileTreeEntry, string> =
        if not(validate_name(new_name)) then
            Error "Invalid name"
        else

        let new_full_path = item.Parent.FullFolderPath + "/" + new_name

        let get_new_full_path (move_item: FileTreeEntry) : string =
            let relative_to_root = move_item.FullPath.Substring(item.FullPath.Length)

            new_full_path + relative_to_root

        let new_name_of (move_item: FileTreeEntry) : string =
            if move_item.FullPath = item.FullPath then new_name else move_item.Name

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

                FileTreeEntry.File(
                    { move_file with Name = new_name_of(move); FullPath = new_full_path; Parent = parent }
                )
            | FileTreeEntry.Folder move_folder ->
                let new_full_path = get_new_full_path(FileTreeEntry.Folder(move_folder))

                let new_folder =
                    {
                        Name = new_name_of(move)
                        FullPath = new_full_path
                        Parent = parent
                        Children = ResizeArray()
                    }

                for child in move_folder.Children do
                    new_folder.Children.Add(transform_item(child, Parent.Folder(new_folder)))

                Folder new_folder

        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)
        let transformed = transform_item(item, item.Parent)
        siblings.RemoveAt(pos)
        siblings.Insert(pos, transformed)
        project.Save()
        Path.delete_empty_folders(project.Guts.BaseDirectory)
        Ok(merge_folders(transformed, siblings))

    [<Extension>]
    static member MoveIntoFolder
        (project: ProjectFileTree, item: FileTreeEntry, folder: string)
        : Result<FileTreeEntry, string> =
        if not(validate_name(folder)) then
            Error "Invalid name"
        else
            let siblings = item.Parent.Children
            let pos = siblings.IndexOf(item)
            let new_folder_path = item.Parent.FullFolderPath + "/" + folder

            let new_folder =
                {
                    Name = folder
                    FullPath = new_folder_path
                    Children = ResizeArray()
                    Parent = item.Parent
                }

            siblings.Insert(pos, Folder new_folder)
            Ok(project.MoveInside(item))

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
            project.Save()
            Path.delete_empty_folders(project.Guts.BaseDirectory)
            merge_folders(merge_folders(transformed, folder.Children), siblings)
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
                    siblings.[i].Parent <- Parent.Folder(after_folder)
                    after_folder.Children.Add(siblings.[i])

                new_siblings.Insert(new_pos, Folder after_folder)

            let transformed = transform_item(item, new_parent)
            new_siblings.Insert(new_pos, transformed)

            if pos > 0 then
                let before_folder = { containing_folder with Children = ResizeArray() }

                for i = 0 to pos - 1 do
                    siblings.[i].Parent <- Parent.Folder(before_folder)
                    before_folder.Children.Add(siblings.[i])

                new_siblings.Insert(new_pos, Folder before_folder)

            project.Save()
            Path.delete_empty_folders(project.Guts.BaseDirectory)
            merge_folders(transformed, new_siblings)

    [<Extension>]
    static member MoveUp(project: ProjectFileTree, item: FileTreeEntry) : FileTreeEntry =
        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)

        if pos > 0 then
            siblings.RemoveAt(pos)
            siblings.Insert(pos - 1, item)
            let swapped_with = siblings.[pos]
            swap_order(project, swapped_with, item)
            merge_folders(item, siblings)
        else
            item

    [<Extension>]
    static member MoveDown(project: ProjectFileTree, item: FileTreeEntry) : FileTreeEntry =
        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)

        if pos + 1 < siblings.Count then
            siblings.RemoveAt(pos)
            siblings.Insert(pos + 1, item)
            let swapped_with = siblings.[pos]
            swap_order(project, item, swapped_with)
            merge_folders(item, siblings)
        else
            item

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

    [<Extension>]
    static member Validate(project: ProjectFileTree) : unit =
        let rec walk (item: FileTreeEntry, parent: Parent) =
            if not(item.FullPath.EndsWith("/" + item.Name)) then
                failwithf "FullPath %s doesn't match Name %s" item.FullPath item.Name

            if item.FullPath.Contains(@"\") then
                failwithf "FullPath %s should be normalised to only contain forward slash" item.FullPath

            if item.Parent <> parent then
                failwithf
                    "Item %s has the wrong parent, has %s but was found under %s"
                    item.FullPath
                    item.Parent.FullFolderPath
                    parent.FullFolderPath

            match item with
            | File file ->
                let is_fsharp = project.Guts.IsFSharp

                match file.ProjectItemElement with
                | Some _ when not is_fsharp ->
                    failwithf "File %s has a ProjectItemElement in a FileSystem project" file.FullPath
                | Some element ->
                    if element.Include <> project.IncludePath(file.FullPath) then
                        failwithf
                            "File %s has incorrect include path for its location: %s"
                            item.FullPath
                            element.Include
                | None when is_fsharp -> failwithf "File %s has no ProjectItemElement in an F# project" file.FullPath
                | None -> ()
            | Folder folder ->
                for child in folder.Children do
                    walk(child, Parent.Folder(folder))

                if folder.Children.Count = 0 then
                    failwithf "Folder %s has 0 children" folder.FullPath

        for child in project.Children do
            walk(child, Parent.Project(project))

        if project.Children.Count = 0 then
            failwithf "Folder %s has 0 children" project.FullPath

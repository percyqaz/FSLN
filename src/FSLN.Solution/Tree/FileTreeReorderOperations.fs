namespace FSLN.Solution

open System.IO
open System.Runtime.CompilerServices

type FileTreeReorderOperations =

    static let merge_folders_if_needed
        (entry_one: FileTreeEntry, entry_two: FileTreeEntry, siblings: ResizeArray<FileTreeEntry>)
        : unit =
        match entry_one, entry_two with
        | Folder a, Folder b when a.FullPath = b.FullPath ->
            a.Children.AddRange(b.Children |> Seq.map _.WithParent(Parent.Folder(a)))
            siblings.Remove(entry_two) |> ignore
        | _ -> ()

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
    static member MoveInside(project: ProjectFileTree, item: FileTreeEntry) : unit =
        let siblings = item.Parent.Children
        let pos = siblings.IndexOf(item)

        if pos > 0 then
            match siblings.[pos - 1] with
            | FileTreeEntry.File _ -> ()
            | FileTreeEntry.Folder folder ->

            let get_new_full_path (move_file: FileTreeEntry) : string =
                let relative_to_root = move_file.FullPath.Substring(item.FullPath.Length)
                folder.FullPath + "/" + item.Name + relative_to_root

            let rec transform_item (move: FileTreeEntry, parent: Parent) : FileTreeEntry =
                match move with
                | FileTreeEntry.File move_file ->
                    let new_full_path = get_new_full_path(FileTreeEntry.File(move_file))

                    match project.Guts with
                    | FileSystem _ -> failwith "need to implement properly"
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
            folder.Children.Add(transform_item(item, Parent.Folder(folder)))

            if pos < siblings.Count then
                merge_folders_if_needed(siblings.[pos - 1], siblings.[pos], siblings)

            project.Save()

    // [<Extension>]
    // static member MoveOutside(project: ProjectFileTree, item: FileTreeEntry) : unit =
    //     match item.Parent with
    //     | Parent.Project _ -> ()
    //     | Parent.Folder containing_folder ->
    //         let siblings = containing_folder.Children
    //         let pos = siblings.IndexOf(item)
    //
    //         let before, after = ResizeArray(), ResizeArray()
    //         for i = 0 to pos - 1 do
    //             before.Add(siblings.[i])
    //         for i = pos + 1 to siblings.Count - 1 do
    //             after.Add(siblings.[i])
    //
    //         let new_parent = containing_folder.Parent
    //
    //         let move_in_project () : unit =
    //             let transform (containing_folder: string, name: string, element: ProjectItemElement) =
    //                 let prefix = element.Include.Substring(0, element.Include.Length - name.Length).TrimEnd('\\')
    //                 let upper_path = element.Include.Substring(0, prefix.Length - containing_folder.Length)
    //                 element.Include <- upper_path + name
    //
    //             match item with
    //             | FileTreeEntry.File move_file -> transform(containing_folder.Name, move_file.Name, move_file.ProjectItemElement.Value)
    //             | FileTreeEntry.Folder move_folder ->
    //                 for move_file in move_folder.EnumerateFiles() do
    //                     transform(containing_folder.Name, move_file.Name, move_file.ProjectItemElement.Value)
    //
    //         let move_in_filesystem () : unit =
    //             match item with
    //             | FileTreeEntry.File move_file -> File.Move(move_file.FullPath, folder.FullPath + "/" + move_file.Name)
    //             | FileTreeEntry.Folder move_folder ->
    //                 for move_file in move_folder.EnumerateFiles() do
    //                     File.Move(
    //                         move_file.FullPath,
    //                         move_file.FullPath.Replace(move_folder.FullPath, folder.FullPath + "/" + move_folder.Name)
    //                     )
    //
    //
    //     // collect before and make into folder if exists
    //     // collect after and make into folder if exists
    //     // if no before no after delete the folder instead
    //     // move to parent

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

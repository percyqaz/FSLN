namespace FSLN.Solution

open System.IO
open System.Runtime.CompilerServices
open Microsoft.Build.Construction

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

            let move_in_project () : unit =
                let transform (name: string, element: ProjectItemElement) =
                    let old_prefix = element.Include.Substring(0, element.Include.Length - name.Length)
                    element.Include <- element.Include.Replace(old_prefix, old_prefix + folder.Name + "\\")

                match item with
                | FileTreeEntry.File move_file -> transform(move_file.Name, move_file.ProjectItemElement.Value)
                | FileTreeEntry.Folder move_folder ->
                    for move_file in move_folder.EnumerateFiles() do
                        transform(move_file.Name, move_file.ProjectItemElement.Value)

            let move_in_filesystem () : unit =
                match item with
                | FileTreeEntry.File move_file -> File.Move(move_file.FullPath, folder.FullPath + "/" + move_file.Name)
                | FileTreeEntry.Folder move_folder ->
                    for move_file in move_folder.EnumerateFiles() do
                        File.Move(
                            move_file.FullPath,
                            move_file.FullPath.Replace(move_folder.FullPath, folder.FullPath + "/" + move_folder.Name)
                        )

            let move_in_tree () : unit =
                siblings.RemoveAt(pos)

                match item with
                | FileTreeEntry.File move_file ->
                    folder.Children.Add(
                        FileTreeEntry.File(
                            { move_file with
                                FullPath = folder.FullPath + "/" + move_file.Name
                                Parent = Parent.Folder(folder)
                            }
                        )
                    )
                | FileTreeEntry.Folder move_folder ->

                    let rec transform (entry: FileTreeEntry, parent: Parent) =
                        match entry with
                        | FileTreeEntry.File f ->
                            FileTreeEntry.File(
                                { f with
                                    FullPath =
                                        f.FullPath.Replace(
                                            move_folder.FullPath,
                                            folder.FullPath + "/" + move_folder.Name
                                        )
                                    Parent = parent
                                }
                            )
                        | FileTreeEntry.Folder f ->
                            let transformed_folder =
                                { f with
                                    FullPath =
                                        f.FullPath.Replace(
                                            move_folder.FullPath,
                                            folder.FullPath + "/" + move_folder.Name
                                        )
                                    Parent = parent
                                    Children = ResizeArray()
                                }

                            for child in f.Children do
                                transformed_folder.Children.Add(transform(child, Parent.Folder(transformed_folder)))

                            FileTreeEntry.Folder(transformed_folder)

                    folder.Children.Add(transform(FileTreeEntry.Folder(move_folder), Parent.Folder(folder)))


            match project.Guts with
            | FileSystem _ -> ()
            | FSharp _ -> move_in_project()

            move_in_filesystem()
            move_in_tree()

            if pos < siblings.Count then
                merge_folders_if_needed(siblings.[pos - 1], siblings.[pos], siblings)

            project.Save()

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

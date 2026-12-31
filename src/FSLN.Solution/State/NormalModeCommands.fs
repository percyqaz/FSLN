namespace FSLN.Solution

open System.Runtime.CompilerServices

type NormalModeCommands =

    static let previous (siblings: ResizeArray<'T>, child: 'T) : 'T option =
        let index = siblings.IndexOf(child)
        if index > 0 then Some siblings.[index - 1] else None

    static let next (siblings: ResizeArray<'T>, child: 'T) : 'T option =
        let index = siblings.IndexOf(child)
        if index + 1 < siblings.Count then Some siblings.[index + 1] else None

    static let rec bottom_child_tree (state: State, entry: FileTreeEntry) : Selection =
        match entry with
        | File file -> Selection.File(file)
        | Folder folder ->
            if state.IsExpanded(folder) then
                bottom_child_tree(state, folder.Children.[folder.Children.Count - 1])
            else
                Selection.Folder(folder)

    static let bottom_child_project (state: State, project: ProjectFileTree) : Selection =
        if state.IsExpanded(project) then
            bottom_child_tree(state, project.Children.[project.Children.Count - 1])
        else
            Selection.Project(project)

    [<TailCall>]
    static let rec find_next_in_tree (nm: NormalMode, current: FileTreeEntry) : Selection option =
        match next(current.Parent.Children, current) with
        | Some(File file_below) -> Some(Selection.File(file_below))
        | Some(Folder folder_below) -> Some(Selection.Folder(folder_below))
        | None ->
            match current.Parent with
            | Parent.Project project ->
                match next(nm.Solution.Projects, project) with
                | Some project_below -> Some(Selection.Project(project_below))
                | None -> None
            | Parent.Folder folder -> find_next_in_tree(nm, Folder folder)

    [<Extension>]
    static member NavigateUp(nm: NormalMode, state: State) : unit =
        nm.Selected <-
            match nm.Selected with
            | Selection.Solution _ -> nm.Selected
            | Selection.Project project ->
                match previous(nm.Solution.Projects, project) with
                | Some project_above -> bottom_child_project(state, project_above)
                | None -> Selection.Solution(nm.Solution)
            | Selection.Folder folder ->
                match previous(folder.Parent.Children, Folder folder) with
                | Some entry_above -> bottom_child_tree(state, entry_above)
                | None -> folder.Parent.ToSelection()
            | Selection.File file ->
                match previous(file.Parent.Children, File file) with
                | Some entry_above -> bottom_child_tree(state, entry_above)
                | None -> file.Parent.ToSelection()

    [<Extension>]
    static member NavigateDown(nm: NormalMode, state: State) : unit =
        nm.Selected <-
            match nm.Selected with
            | Selection.Solution solution -> Selection.Project(solution.Projects.[0])
            | Selection.Project project ->
                if state.IsExpanded(project) then
                    project.Children.[0].ToSelection()
                else
                    match next(nm.Solution.Projects, project) with
                    | Some project_below -> Selection.Project(project_below)
                    | None -> Selection.Project(project)
            | Selection.Folder folder ->
                if state.IsExpanded(folder) then
                    folder.Children.[0].ToSelection()
                else
                    find_next_in_tree(nm, Folder folder) |> Option.defaultValue nm.Selected
            | Selection.File file -> find_next_in_tree(nm, File file) |> Option.defaultValue nm.Selected

    [<Extension>]
    static member NavigateOut(nm: NormalMode) : unit =
        nm.Selected <-
            match nm.Selected with
            | Selection.Solution solution -> Selection.Solution(solution)
            | Selection.Project _ -> Selection.Solution(nm.Solution)
            | Selection.Folder folder -> folder.Parent.ToSelection()
            | Selection.File file -> file.Parent.ToSelection()

    [<Extension>]
    static member ExpandAll(nm: NormalMode, state: State) : unit =
        match nm.Selected with
        | Selection.Solution _ ->
            for project in nm.Solution.Projects do
                state.Expanded <- state.Expanded.Add(project.FullPath)

                for folder in project.EnumerateSubfolders() do
                    state.Expanded <- state.Expanded.Add(folder.FullPath)
        | Selection.Project project ->
            state.Expanded <- state.Expanded.Add(project.FullPath)

            for folder in project.EnumerateSubfolders() do
                state.Expanded <- state.Expanded.Add(folder.FullPath)
        | Selection.Folder folder ->
            state.Expanded <- state.Expanded.Add(folder.FullPath)

            for folder in folder.EnumerateSubfolders() do
                state.Expanded <- state.Expanded.Add(folder.FullPath)
        | Selection.File _ -> ()

    [<Extension>]
    static member ExpandSelection(nm: NormalMode, state: State) : unit =
        match nm.Selected with
        | Selection.Solution _ -> ()
        | Selection.Project project -> state.Expanded <- state.Expanded.Add(project.FullPath)
        | Selection.Folder folder -> state.Expanded <- state.Expanded.Add(folder.FullPath)
        | Selection.File _ -> ()

    [<Extension>]
    [<TailCall>]
    static member CollapseSelection(nm: NormalMode, state: State) : unit =
        let rec collapse_selected () : unit =
            match nm.Selected with
            | Selection.Solution _ -> ()
            | Selection.Project project ->
                state.Expanded <- state.Expanded.Remove(project.FullPath)

                for subfolder in project.EnumerateSubfolders() do
                    state.Expanded <- state.Expanded.Remove(subfolder.FullPath)
            | Selection.Folder folder ->
                if state.IsExpanded(folder) then
                    state.Expanded <- state.Expanded.Remove(folder.FullPath)

                    for subfolder in folder.EnumerateSubfolders() do
                        state.Expanded <- state.Expanded.Remove(subfolder.FullPath)
                else
                    nm.NavigateOut()
                    collapse_selected()
            | Selection.File _ ->
                nm.NavigateOut()
                collapse_selected()

        collapse_selected()

    [<Extension>]
    static member MoveSelectionUp(nm: NormalMode) : unit =
        match nm.Selected with
        | Selection.Solution _ -> ()
        | Selection.Project project -> nm.Solution.MoveUp(project)
        | Selection.Folder folder -> nm.Selected <- folder.ParentProject.MoveUp(Folder folder).ToSelection()
        | Selection.File file -> nm.Selected <- file.ParentProject.MoveUp(File file).ToSelection()

    [<Extension>]
    static member MoveSelectionDown(nm: NormalMode) : unit =
        match nm.Selected with
        | Selection.Solution _ -> ()
        | Selection.Project project -> nm.Solution.MoveDown(project)
        | Selection.Folder folder -> nm.Selected <- folder.ParentProject.MoveDown(Folder folder).ToSelection()
        | Selection.File file -> nm.Selected <- file.ParentProject.MoveDown(File file).ToSelection()

    [<Extension>]
    static member NewFile(nm: NormalMode, state: State, args: string) : unit =
        let inline after (result: Result<FileTreeFile, string>) =
            match result with
            | Ok new_file ->
                nm.SelectAfterMove(Selection.File(new_file), state)
                state.StatusLine <- "Created file!"
            | Error reason -> state.StatusLine <- reason

        match nm.Selected with
        | Selection.Solution _ -> ()
        | Selection.Project project -> project.NewFile(project.Children |> Seq.last, args) |> after
        | Selection.Folder folder -> folder.ParentProject.NewFile(Folder folder, args) |> after
        | Selection.File file -> file.ParentProject.NewFile(File file, args) |> after

    [<Extension>]
    static member SelectAfterMove(nm: NormalMode, selection: Selection, state: State) : unit =
        let rec ensure_parents_expanded (parent: Parent) =
            match parent with
            | Parent.Folder folder ->
                state.Expanded <- state.Expanded.Add(folder.FullPath)
                ensure_parents_expanded(folder.Parent)
            | Parent.Project project -> state.Expanded <- state.Expanded.Add(project.FullPath)

        let was_expanded = state.Expanded.Contains(nm.Selected.FullPath)

        match selection with
        | Selection.Solution _ -> ()
        | Selection.Project project ->
            if was_expanded then
                state.Expanded <- state.Expanded.Add(project.FullPath)
        | Selection.Folder folder ->
            ensure_parents_expanded(folder.Parent)

            if was_expanded then
                state.Expanded <- state.Expanded.Add(folder.FullPath)
        | Selection.File file -> ensure_parents_expanded(file.Parent)

        nm.Selected <- selection

    [<Extension>]
    static member NewFolder(nm: NormalMode, state: State, args: string) : unit =
        let inline after (result: Result<FileTreeEntry, string>) =
            match result with
            | Ok select_me ->
                nm.SelectAfterMove(select_me.ToSelection(), state)
                state.StatusLine <- "Created folder!"
            | Error reason -> state.StatusLine <- reason

        match nm.Selected with
        | Selection.Solution _
        | Selection.Project _ -> ()
        | Selection.Folder folder -> folder.ParentProject.MoveIntoFolder(Folder folder, args) |> after
        | Selection.File file -> file.ParentProject.MoveIntoFolder(File file, args) |> after

    [<Extension>]
    static member Delete(nm: NormalMode, state: State) : unit =
        let inline after (result: Result<FileTreeEntry, string>) =
            match result with
            | Ok select_me -> nm.Selected <- select_me.ToSelection()
            | Error reason -> state.StatusLine <- reason

        match nm.Selected with
        | Selection.Folder folder -> folder.ParentProject.Delete(Folder folder) |> after
        | Selection.File file -> file.ParentProject.Delete(File file) |> after
        | _ -> ()

    [<Extension>]
    static member Rename(nm: NormalMode, state: State, args: string) : unit =
        let rename (item: FileTreeEntry) =
            match item.ParentProject.Rename(item, args) with
            | Ok select_me -> nm.SelectAfterMove(select_me.ToSelection(), state)
            | Error reason -> state.StatusLine <- reason

        match nm.Selected with
        | Selection.File file -> rename(File file)
        | Selection.Folder folder -> rename(Folder folder)
        | _ -> ()

    [<Extension>]
    static member MoveInside(nm: NormalMode, state: State) : unit =
        let inline move (item: FileTreeEntry) =
            nm.SelectAfterMove(item.ParentProject.MoveInside(item).ToSelection(), state)

        match nm.Selected with
        | Selection.Solution _
        | Selection.Project _ -> ()
        | Selection.Folder folder -> move(Folder folder)
        | Selection.File file -> move(File file)

    [<Extension>]
    static member MoveOutside(nm: NormalMode, state: State) : unit =
        let inline move (item: FileTreeEntry) =
            nm.SelectAfterMove(item.ParentProject.MoveOutside(item).ToSelection(), state)

        match nm.Selected with
        | Selection.Solution _
        | Selection.Project _ -> ()
        | Selection.Folder folder -> move(Folder folder)
        | Selection.File file -> move(File file)

namespace FSLN.Solution.Tests

open System.Runtime.CompilerServices
open FSLN.Solution

type StateExtensions =

    [<Extension>]
    static member AssertFsprojState(state: State, fsproj_state: FsprojState) : unit =
        FsprojState.ReadFromDirectory(state.Workspace.RootPath + "/" + fsproj_state.Name).AssertEqual(fsproj_state)

        FileSystemState
            .ReadFromDirectory(state.Workspace.RootPath + "/" + fsproj_state.Name)
            .AssertEqual(fsproj_state.ToFileSystemState())

    [<Extension>]
    static member AssertFileSystemState(state: State, name: string, expected: FileSystemState) : unit =
        FileSystemState.ReadFromDirectory(state.Workspace.RootPath + "/" + name).AssertEqual(expected)

    [<Extension>]
    static member AssertView(state: State, view: StateView) : unit = state.ToView().AssertEqual(view)

    [<Extension>]
    static member Select(state: State, name: string) : unit =
        let rec ensure_expanded (parent: Parent) =
            match parent with
            | Parent.Folder folder ->
                state.Expanded <- state.Expanded.Add(folder.FullPath)
                ensure_expanded(folder.Parent)
            | Parent.Project project -> state.Expanded <- state.Expanded.Add(project.FullPath)

        match state.Mode with
        | Mode.Normal nm ->

            if name.EndsWith("/") then
                let name = name.TrimEnd('/')

                let matches =
                    nm.Solution.Projects
                    |> Seq.collect _.EnumerateSubfolders()
                    |> Seq.filter(fun f -> f.Name = name)
                    |> Array.ofSeq

                if matches.Length <> 1 then
                    failwithf "%i matches for folder: %s" matches.Length name
                else
                    nm.Selected <- Selection.Folder(matches.[0])
                    ensure_expanded(matches.[0].Parent)
            else
                let matches =
                    nm.Solution.Projects
                    |> Seq.collect _.EnumerateFiles()
                    |> Seq.filter(fun f -> f.Name = name)
                    |> Array.ofSeq

                if matches.Length <> 1 then
                    failwithf "%i matches for file: %s" matches.Length name
                else
                    nm.Selected <- Selection.File(matches.[0])
                    ensure_expanded(matches.[0].Parent)

        | _ -> failwith "State not in normal mode!"

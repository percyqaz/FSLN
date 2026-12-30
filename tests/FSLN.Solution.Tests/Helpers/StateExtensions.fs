namespace FSLN.Solution.Tests

open System.Runtime.CompilerServices
open FSLN.Solution

type StateExtensions =

    [<Extension>]
    static member AssertFsprojState(state: State, fsproj_state: FsprojState) : unit =
        FsprojState.ReadFromDirectory(state.Workspace.RootPath + "/" + fsproj_state.Name).AssertEqual(fsproj_state)

    [<Extension>]
    static member AssertFileSystemState(state: State, fsproj_state: FsprojState) : unit =
        FileSystemState
            .ReadFromDirectory(state.Workspace.RootPath + "/" + fsproj_state.Name)
            .AssertEqual(fsproj_state.ToFileSystemState())

    [<Extension>]
    static member AssertView(state: State, view: StateView) : unit = state.ToView().AssertEqual(view)

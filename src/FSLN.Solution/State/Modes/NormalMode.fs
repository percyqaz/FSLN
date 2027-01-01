namespace FSLN.Solution

type NormalMode =
    {
        Solution: Solution
        mutable Selected: Selection
    }

    member this.Reload(workspace: Workspace) : NormalMode =
        let solution = workspace.ReloadSolution()
        { Solution = solution; Selected = Selection.Find(this.Selected, solution) }

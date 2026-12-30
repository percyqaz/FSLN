namespace FSLN.Solution.Tests

open System.Runtime.CompilerServices
open FSLN.Solution
open NUnit.Framework

type StateView =
    private
        {
            Lines: ResizeArray<string>
            Selected: int
        }

    [<Extension>]
    static member ToView(state: State) : StateView =
        match state.Mode with
        | Mode.Normal nm ->
            let solution = nm.Solution
            let lines = ResizeArray()
            let mutable selected = 0

            let rec walk_entry (indent: string, item: FileTreeEntry) =
                match item with
                | FileTreeEntry.File file ->
                    lines.Add(indent + "  " + file.Name)

                    if nm.Selected = Selection.File(file) then
                        selected <- lines.Count
                | FileTreeEntry.Folder folder ->
                    if state.Expanded.Contains(folder.FullPath) then
                        lines.Add(indent + "v " + folder.Name + "/")

                        if nm.Selected = Selection.Folder(folder) then
                            selected <- lines.Count

                        for child in folder.Children do
                            walk_entry(indent + " ", child)
                    else
                        lines.Add(indent + "> " + folder.Name + "/")

                        if nm.Selected = Selection.Folder(folder) then
                            selected <- lines.Count

            lines.Add("S " + solution.Name)

            for project in solution.Projects do
                if state.Expanded.Contains(project.FullPath) then
                    lines.Add("v " + project.Name)

                    if nm.Selected = Selection.Project(project) then
                        selected <- lines.Count

                    for child in project.Children do
                        walk_entry(" ", child)
                else
                    lines.Add("> " + project.Name)

                    if nm.Selected = Selection.Project(project) then
                        selected <- lines.Count

            { Lines = lines; Selected = selected }

        | _ -> { Lines = ResizeArray(); Selected = -1 }

    member this.AssertEqual(other: StateView) : unit =
        let full_view =
            sprintf
                "\n---- ACTUAL ----\n%s\n---- EXPECTED ----\n%s\n"
                (String.concat "\n" this.Lines)
                (String.concat "\n" other.Lines)

        Assert.That(
            this.Lines,
            Is.EqualTo<string>(other.Lines),
            "Actual view contents don't match expected",
            full_view + "Checking all contents match"
        )

        Assert.That(
            this.Lines.[this.Selected],
            Is.EqualTo(other.Lines.[other.Selected]),
            "Selection doesn't match expected",
            full_view + "Checking selection matches"
        )

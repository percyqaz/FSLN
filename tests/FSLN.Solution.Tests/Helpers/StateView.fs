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
                    if nm.Selected = Selection.File(file) then
                        selected <- lines.Count

                    lines.Add(indent + "  " + file.Name)
                | FileTreeEntry.Folder folder ->
                    if state.Expanded.Contains(folder.FullPath) then
                        if nm.Selected = Selection.Folder(folder) then
                            selected <- lines.Count

                        lines.Add(indent + "v " + folder.Name + "/")

                        for child in folder.Children do
                            walk_entry(indent + " ", child)
                    else
                        if nm.Selected = Selection.Folder(folder) then
                            selected <- lines.Count

                        lines.Add(indent + "> " + folder.Name + "/")

            lines.Add("S " + solution.Name)

            for project in solution.Projects do
                project.Validate()

                if state.Expanded.Contains(project.FullPath) then
                    if nm.Selected = Selection.Project(project) then
                        selected <- lines.Count

                    lines.Add("v " + project.Name)

                    for child in project.Children do
                        walk_entry(" ", child)
                else
                    if nm.Selected = Selection.Project(project) then
                        selected <- lines.Count

                    lines.Add("> " + project.Name)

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

namespace FSLN.Solution.Tests

open System.Collections
open System.Collections.Generic
open System.Runtime.CompilerServices
open FSLN.Solution
open NUnit.Framework

type StateView =
    private
        {
            Lines: ResizeArray<string>
        }

    [<Extension>]
    static member ToView(state: State) : StateView =
        match state.Mode with
        | Mode.Normal nm ->
            let solution = nm.Solution
            let lines = ResizeArray()

            let rec walk_entry (indent: string, item: FileTreeEntry) =
                match item with
                | FileTreeEntry.File file -> lines.Add(indent + "  " + file.Name)
                | FileTreeEntry.Folder folder ->
                    if state.Expanded.Contains(folder.FullPath) then
                        lines.Add(indent + "v " + folder.Name + "/")

                        for child in folder.Children do
                            walk_entry(indent + " ", child)
                    else
                        lines.Add(indent + "> " + folder.Name + "/")

            lines.Add("S " + solution.Name)

            for project in solution.Projects do
                if state.Expanded.Contains(project.FullPath) then
                    lines.Add("v " + project.Name)

                    for child in project.Children do
                        walk_entry(" ", child)
                else
                    lines.Add("> " + project.Name)

            { Lines = lines }

        | _ -> { Lines = ResizeArray() }

    member this.AssertEqual(other: StateView) : unit =
        Assert.That(this :> string seq, Is.EqualTo<string>(other))

    interface IEnumerable<string> with
        override this.GetEnumerator() : IEnumerator<string> =
            this.Lines.GetEnumerator() :> IEnumerator<string>

    interface IEnumerable with
        override this.GetEnumerator() : IEnumerator = this.Lines.GetEnumerator()

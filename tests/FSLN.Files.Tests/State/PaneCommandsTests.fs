namespace FSLN.Files.Tests

open System.IO
open FSLN.Files
open NUnit.Framework

[<TestFixture>]
type PaneCommandsTests() =

    let mutable folder = ""

    [<SetUp>]
    member _.SetUp() : unit = folder <- TestFolder.create()

    [<TearDown>]
    member _.TearDown() : unit = TestFolder.delete(folder)

    [<Test>]
    member _.AddExistingFileKeepsItsContents() : unit =
        let path = Path.Combine(folder, "notes.md")
        File.WriteAllText(path, "contents")
        let pane = Pane.Create(folder, false)

        Assert.That(pane.Add("notes.md"), Is.EqualTo(Some "Already exists!"))
        Assert.That(File.ReadAllText(path), Is.EqualTo("contents"))

    [<Test>]
    member _.AddExistingFolderIsRejected() : unit =
        Directory.CreateDirectory(Path.Combine(folder, "docs")) |> ignore
        let pane = Pane.Create(folder, false)

        Assert.That(pane.Add("docs/"), Is.EqualTo(Some "Already exists!"))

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

    [<Test>]
    member _.CopyFileStaysInThePanesFolder() : unit =
        File.WriteAllText(Path.Combine(folder, "x.txt"), "contents")
        let pane = Pane.Create(folder, false)
        pane.TrySelectByName("x.txt")
        pane.Copy("y.txt") |> ignore

        Assert.That(File.Exists(Path.Combine(folder, "y.txt")), Is.True)

    [<Test>]
    member _.CopyFolderStaysInThePanesFolder() : unit =
        Directory.CreateDirectory(Path.Combine(folder, "x")) |> ignore
        let pane = Pane.Create(folder, false)
        pane.TrySelectByName("x/")
        pane.Copy("y") |> ignore

        Assert.That(Directory.Exists(Path.Combine(folder, "y")), Is.True)

    [<Test>]
    member _.GoToParentThenAscendReachesGrandparent() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(folder, "a", "b")).FullName
        let pane = Pane.Create(nested, false)

        Assert.That(pane.Go(".."), Is.EqualTo(None))
        Assert.That(pane.Directory, Is.EqualTo(Path.Combine(folder, "a")))
        pane.Ascend()
        Assert.That(pane.Directory, Is.EqualTo(folder))

    [<Test>]
    member _.GoIgnoresTrailingSeparator() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(folder, "a")).FullName
        let pane = Pane.Create(folder, false)

        Assert.That(pane.Go(nested + "/"), Is.EqualTo(None))
        Assert.That(pane.Directory, Is.EqualTo(nested))

namespace FSLN.Files.Tests

open System.IO
open FSLN.Files
open FSLN.Shared
open NUnit.Framework

[<TestFixture>]
type StateCommandsTests() =

    let mutable folder = ""
    let mutable previous_directory = ""

    [<SetUp>]
    member _.SetUp() : unit =
        previous_directory <- Directory.GetCurrentDirectory()
        folder <- TestFolder.create()

    [<TearDown>]
    member _.TearDown() : unit =
        Directory.SetCurrentDirectory(previous_directory)
        TestFolder.delete(folder)

    [<Test>]
    member _.CopyWithoutANameDoesNothing() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(folder, "docs")).FullName
        File.WriteAllText(Path.Combine(nested, "a.txt"), "contents")
        let state = State.Create(folder, Keymap())
        state.MainPane.TrySelectByName("docs/")
        state.DispatchCommand("copy")

        Assert.That(File.Exists(Path.Combine(folder, "a.txt")), Is.False)

namespace FSLN.Files.Tests

open System.IO
open FSLN.Files
open FSLN.Shared
open NUnit.Framework

[<TestFixture>]
type ShellExtensionsTests() =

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
    member _.GitPathIsRelativeToRepositoryRoot() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(folder, "src")).FullName
        File.WriteAllText(Path.Combine(nested, "a.txt"), "")
        let state = State.Create(nested, Keymap())
        state.MainPane.GitStatus <- Some(GitStatus.Parse("", folder.Replace('\\', '/')))
        state.MainPane.TrySelectByName("a.txt")
        state.Echo("$GITPATH")

        Assert.That(state.StatusLine, Is.EqualTo(Path.Combine("src", "a.txt")))

    [<Test>]
    member _.GitPathIsEmptyOutsideARepository() : unit =
        let state = State.Create(folder, Keymap())
        state.MainPane.GitStatus <- None
        state.Echo("[$GITPATH]")

        Assert.That(state.StatusLine, Is.EqualTo("[]"))

    [<Test>]
    member _.CreateStartInfo_UsesMainPaneFolder_When_MainPaneIsFocused() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(folder, "nested")).FullName
        let state = State.Create(folder, Keymap())
        state.SplitPane <- Some(Pane.Create(nested, false))

        Assert.That(state.CreateStartInfo("git status").WorkingDirectory, Is.EqualTo(folder))

    [<Test>]
    member _.CreateStartInfo_UsesSplitPaneFolder_When_SplitPaneIsFocused() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(folder, "nested")).FullName
        let state = State.Create(folder, Keymap())
        state.SplitPane <- Some(Pane.Create(nested, false))
        state.SplitPaneFocused <- true

        Assert.That(state.CreateStartInfo("git status").WorkingDirectory, Is.EqualTo(nested))

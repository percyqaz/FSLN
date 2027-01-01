namespace FSLN.Solution.Tests

open System.IO
open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type PathTests() =
    let mutable temp_dir = ""
    let mutable previous_directory = ""

    [<SetUp>]
    member _.SetUp() : unit =
        previous_directory <- Directory.GetCurrentDirectory()
        temp_dir <- create_temp_dir()

    [<TearDown>]
    member _.TearDown() : unit =
        Directory.SetCurrentDirectory(previous_directory)
        delete_temp_dir temp_dir

    [<Test>]
    member _.DeleteEmptyFolders_DeletesNestedEmptyFolders() : unit =
        Directory.CreateDirectory(Path.Combine(temp_dir, "a", "b", "c")) |> ignore
        Path.delete_empty_folders(temp_dir)

        Assert.That(Directory.Exists(Path.Combine(temp_dir, "a")), Is.False)
        Assert.That(Directory.Exists(temp_dir), Is.True)

    [<Test>]
    member _.DeleteEmptyFolders_KeepsFoldersWithFiles() : unit =
        let folder = Directory.CreateDirectory(Path.Combine(temp_dir, "a", "b")).FullName
        File.WriteAllText(Path.Combine(folder, "file.txt"), "")
        Path.delete_empty_folders(temp_dir)

        Assert.That(File.Exists(Path.Combine(folder, "file.txt")), Is.True)

    [<Test>]
    member _.DeleteEmptyFolders_KeepsGitFolders() : unit =
        let folder =
            Directory.CreateDirectory(Path.Combine(temp_dir, ".git", "refs")).FullName

        Path.delete_empty_folders(temp_dir)

        Assert.That(Directory.Exists(folder), Is.True)

    [<Test>]
    member _.Normalise_ResolvesParentFolders_When_PathUsesBackslashes() : unit =
        let result = Path.normalise(temp_dir + "/Project/..\\Outside.fs")

        Assert.That(result, Is.EqualTo(Path.normalise(temp_dir + "/Outside.fs")))
        Assert.That(result, Does.Not.Contain(".."))

    [<Test>]
    member _.WalkTreeSpecificFiletypes_PrefersEarlierFiletype_When_FolderContainsBoth() : unit =
        File.WriteAllText(Path.Combine(temp_dir, "App.sln"), "")
        File.WriteAllText(Path.Combine(temp_dir, "App.slnx"), "")
        Directory.SetCurrentDirectory(temp_dir)

        let slnx_first = Path.walk_tree_specific_filetypes [| ".slnx"; ".sln" |]
        let sln_first = Path.walk_tree_specific_filetypes [| ".sln"; ".slnx" |]

        Assert.That(slnx_first |> Option.map Path.GetFileName, Is.EqualTo(Some "App.slnx"))
        Assert.That(sln_first |> Option.map Path.GetFileName, Is.EqualTo(Some "App.sln"))

    [<Test>]
    member _.WalkTreeSpecificFiletypes_PrefersNearestFolder() : unit =
        let nested = Directory.CreateDirectory(Path.Combine(temp_dir, "nested")).FullName
        File.WriteAllText(Path.Combine(temp_dir, "Outer.slnx"), "")
        File.WriteAllText(Path.Combine(nested, "Inner.sln"), "")
        Directory.SetCurrentDirectory(nested)

        let result = Path.walk_tree_specific_filetypes [| ".slnx"; ".sln" |]

        Assert.That(result |> Option.map Path.GetFileName, Is.EqualTo(Some "Inner.sln"))

namespace FSLN.Solution.Tests

open System.IO
open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type PathTests() =
    let mutable temp_dir = ""

    [<SetUp>]
    member _.SetUp() : unit = temp_dir <- create_temp_dir()

    [<TearDown>]
    member _.TearDown() : unit = delete_temp_dir temp_dir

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

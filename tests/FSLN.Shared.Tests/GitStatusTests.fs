namespace FSLN.Shared.Tests

open System
open System.Diagnostics
open System.IO
open FSLN.Shared
open NUnit.Framework

[<TestFixture>]
type GitStatusTests() =

    [<Test>]
    member _.ParsesBranchHeaders() : unit =
        let raw =
            String.concat
                ""
                [
                    "# branch.oid abc\u0000"
                    "# branch.head main\u0000"
                    "# branch.upstream origin/main\u0000"
                    "# branch.ab +2 -1\u0000"
                ]

        let status = GitStatus.Parse(raw, "C:/repo")

        Assert.That(status.Branch, Is.EqualTo("main"))
        Assert.That(status.Upstream, Is.EqualTo(Some "origin/main"))
        Assert.That(status.AheadBehind, Is.EqualTo(Some(2, 1)))
        Assert.That(status.Files, Is.Empty)

    [<Test>]
    member _.ParsesOrdinaryChange() : unit =
        let raw = "1 .M N... 100644 100644 100644 h1 h2 src/a.fs\u0000"
        let status = GitStatus.Parse(raw, "C:/repo")

        Assert.That(status.Files.["C:/repo/src/a.fs"], Is.EqualTo({ Index = Unchanged; WorkingTree = Modified }))
        Assert.That(status.WorkingTreeDirty, Is.EqualTo(1))
        Assert.That(status.IndexDirty, Is.EqualTo(0))

    [<Test>]
    member _.ParsesPathWithSpaces() : unit =
        let raw = "1 M. N... 100644 100644 100644 h1 h2 my dir/my file.fs\u0000"
        let status = GitStatus.Parse(raw, "C:/repo")

        Assert.That(status.Files.ContainsKey("C:/repo/my dir/my file.fs"), Is.True)
        Assert.That(status.Files.["C:/repo/my dir/my file.fs"].Index, Is.EqualTo(Modified))

    [<Test>]
    member _.ParsesUntrackedFile() : unit =
        let raw = "? new file.fs\u0000"
        let status = GitStatus.Parse(raw, "C:/repo")

        Assert.That(status.Files.["C:/repo/new file.fs"], Is.EqualTo({ Index = Unchanged; WorkingTree = Untracked }))
        Assert.That(status.IndexDirty, Is.EqualTo(0))
        Assert.That(status.WorkingTreeDirty, Is.EqualTo(1))

    [<Test>]
    member _.ParsesUnmergedFile() : unit =
        let raw = "u UU N... 100644 100644 100644 100644 h1 h2 h3 conflict.fs\u0000"
        let status = GitStatus.Parse(raw, "C:/repo")

        Assert.That(status.Files.["C:/repo/conflict.fs"], Is.EqualTo({ Index = Unmerged; WorkingTree = Unmerged }))

    [<Test>]
    member _.IgnoresIgnoredAndEmptyRecords() : unit =
        let raw = "! bin/x.dll\u0000\u0000"
        let status = GitStatus.Parse(raw, "C:/repo")

        Assert.That(status.Files, Is.Empty)

    [<Test>]
    member _.EmptyInputParses() : unit =
        let status = GitStatus.Parse("", "C:/repo")

        Assert.That(status.Branch, Is.EqualTo(""))
        Assert.That(status.Files, Is.Empty)

    [<Test>]
    member _.FetchDoesNotWriteToTheIndex() : unit =
        let folder =
            Directory
                .CreateDirectory(Path.Combine(Path.GetTempPath(), "fsln-tests", Guid.NewGuid().ToString("N")))
                .FullName

        let git (arguments: string) : unit =
            use proc =
                Process.Start(ProcessStartInfo("git", arguments, WorkingDirectory = folder))

            proc.WaitForExit()
            Assert.That(proc.ExitCode, Is.EqualTo(0))

        let file = Path.Combine(folder, "a.txt")
        let index = Path.Combine(folder, ".git", "index")
        git "init -q"
        File.WriteAllText(file, "contents")
        git "add a.txt"
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-1.0))
        let before = File.ReadAllBytes(index)

        let fetched = GitStatus.Fetch(folder)
        let after = File.ReadAllBytes(index)

        for path in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories) do
            File.SetAttributes(path, FileAttributes.Normal)

        Directory.Delete(folder, true)
        Assert.That(fetched.IsSome, Is.True)
        Assert.That(after, Is.EqualTo(box before))

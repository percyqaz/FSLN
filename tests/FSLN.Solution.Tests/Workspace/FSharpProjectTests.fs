namespace FSLN.Solution.Tests

open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

module private Assertions =
    let assert_string_lists_equal (expected: string list) (actual: string list) =
        Assert.That(actual, Is.EqualTo(box expected))

[<TestFixture>]
type FSharpProjectTests() =
    let mutable temp_dir = ""
    let mutable fsproj_path = ""
    let mutable project: ProjectFileTree = Unchecked.defaultof<_>
    let original_includes = [ "A.fs"; "B.fs"; "Sub\\C.fs"; "Sub\\D.fs"; "E.fs" ]

    [<SetUp>]
    member _.SetUp() : unit =
        temp_dir <- create_temp_dir()
        fsproj_path <- write_fsproj temp_dir original_includes
        project <- load fsproj_path

    [<TearDown>]
    member _.TearDown() : unit = delete_temp_dir temp_dir

    [<Test>]
    member _.LoadBuildsTreeInFsprojOrder() : unit =
        Assertions.assert_string_lists_equal [ "A.fs"; "B.fs"; "Sub/"; "E.fs" ] (child_names project.Children)

        Assertions.assert_string_lists_equal
            [ "C.fs"; "D.fs" ]
            (child_names (find_folder project.Children "Sub").Children)

    [<Test>]
    member _.MoveDownFileSwapsWithNextSibling() : unit =
        FileTreeReorderOperations.MoveDown(project, find_file project.Children "A.fs")

        Assertions.assert_string_lists_equal
            [ "B.fs"; "A.fs"; "Sub\\C.fs"; "Sub\\D.fs"; "E.fs" ]
            (read_includes fsproj_path)

        Assertions.assert_string_lists_equal [ "B.fs"; "A.fs"; "Sub/"; "E.fs" ] (child_names project.Children)

    [<Test>]
    member _.MoveUpFileSwapsWithPreviousSibling() : unit =
        FileTreeReorderOperations.MoveUp(project, find_file project.Children "B.fs")

        Assertions.assert_string_lists_equal
            [ "B.fs"; "A.fs"; "Sub\\C.fs"; "Sub\\D.fs"; "E.fs" ]
            (read_includes fsproj_path)

    [<Test>]
    member _.MoveUpFirstFileIsNoOp() : unit =
        FileTreeReorderOperations.MoveUp(project, find_file project.Children "A.fs")
        Assertions.assert_string_lists_equal original_includes (read_includes fsproj_path)

    [<Test>]
    member _.MoveDownFolderMovesAllContainedFiles() : unit =
        FileTreeReorderOperations.MoveDown(project, find_folder project.Children "Sub")

        Assertions.assert_string_lists_equal
            [ "A.fs"; "B.fs"; "E.fs"; "Sub\\C.fs"; "Sub\\D.fs" ]
            (read_includes fsproj_path)

        Assertions.assert_string_lists_equal [ "A.fs"; "B.fs"; "E.fs"; "Sub/" ] (child_names project.Children)

    [<Test>]
    member _.MoveUpFileInsideFolder() : unit =
        let folder = find_folder project.Children "Sub"
        FileTreeReorderOperations.MoveUp(project, find_file folder.Children "D.fs")

        Assertions.assert_string_lists_equal
            [ "A.fs"; "B.fs"; "Sub\\D.fs"; "Sub\\C.fs"; "E.fs" ]
            (read_includes fsproj_path)

    [<Test>]
    member _.TryAddAtRootAppendsAfterLastFile() : unit =
        match FileTreeFileOperations.TryAdd(project, Parent.Project(project), "F.fs") with
        | Ok() -> ()
        | Error error -> Assert.Fail(error)

        let includes = read_includes fsproj_path
        Assertions.assert_string_lists_equal [ "E.fs"; "F.fs" ] (includes |> List.skip(includes.Length - 2))
        Assert.That(System.IO.File.Exists(System.IO.Path.Combine(temp_dir, "F.fs")), Is.True)

    [<Test>]
    member _.TryAddIntoFolderInsertsAfterFolderContents() : unit =
        let folder = find_folder project.Children "Sub"

        match FileTreeFileOperations.TryAdd(project, Parent.Folder(folder), "X.fs") with
        | Ok() -> ()
        | Error error -> Assert.Fail(error)

        Assertions.assert_string_lists_equal
            [ "A.fs"; "B.fs"; "Sub\\C.fs"; "Sub\\D.fs"; "Sub\\X.fs"; "E.fs" ]
            (read_includes fsproj_path)

    [<Test>]
    member _.TryAddExistingNameFails() : unit =
        match FileTreeFileOperations.TryAdd(project, Parent.Project(project), "A.fs") with
        | Error _ -> ()
        | Ok() -> Assert.Fail("Expected adding an existing file to fail")

        Assertions.assert_string_lists_equal original_includes (read_includes fsproj_path)

    [<Test>]
    member _.TryAddInvalidNameFails() : unit =
        match FileTreeFileOperations.TryAdd(project, Parent.Project(project), "bad-name.fs") with
        | Error _ -> ()
        | Ok() -> Assert.Fail("Expected an invalid file name to fail")

        Assertions.assert_string_lists_equal original_includes (read_includes fsproj_path)

    [<Test>]
    member _.TryMoveRenameKeepsPosition() : unit =
        match FileTreeFileOperations.TryMove(project, find_file project.Children "A.fs", "Z.fs") with
        | Ok() -> ()
        | Error error -> Assert.Fail(error)

        Assertions.assert_string_lists_equal
            [ "Z.fs"; "B.fs"; "Sub\\C.fs"; "Sub\\D.fs"; "E.fs" ]
            (read_includes fsproj_path)

        Assert.That(System.IO.File.Exists(System.IO.Path.Combine(temp_dir, "Z.fs")), Is.True)
        Assert.That(System.IO.File.Exists(System.IO.Path.Combine(temp_dir, "A.fs")), Is.False)

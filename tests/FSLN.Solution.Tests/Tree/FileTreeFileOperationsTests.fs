namespace FSLN.Solution.Tests

open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type FileTreeFileOperationsTests() =
    let mutable temp_dir = ""
    let mutable fsproj_path = ""

    let two_groups =
        """  <ItemGroup>
    <Compile Include="A.fs" />
    <Compile Include="B.fs" />
  </ItemGroup>
  <ItemGroup>
    <None Include="README.md" />
  </ItemGroup>"""

    [<SetUp>]
    member _.SetUp() : unit = temp_dir <- create_temp_dir()

    [<TearDown>]
    member _.TearDown() : unit = delete_temp_dir temp_dir

    [<Test>]
    member _.TryAddAfterNeighbourInOtherItemGroup() : unit =
        fsproj_path <- write_fsproj_raw temp_dir two_groups [ "A.fs"; "B.fs"; "README.md" ]
        let project = load fsproj_path

        match FileTreeFileOperations.TryAdd(project, Parent.Project(project), "C.fs") with
        | Ok() -> ()
        | Error reason -> Assert.Fail(reason)

        Assert.That(read_all_includes fsproj_path, Is.EqualTo(box [ "A.fs"; "B.fs"; "README.md"; "C.fs" ]))
        Assert.That(read_item_kind fsproj_path "C.fs", Is.EqualTo("Compile"))

    [<Test>]
    member _.TryAddToEmptyProject() : unit =
        fsproj_path <- write_fsproj_raw temp_dir "" []
        let project = load fsproj_path

        match FileTreeFileOperations.TryAdd(project, Parent.Project(project), "A.fs") with
        | Ok() -> ()
        | Error reason -> Assert.Fail(reason)

        Assert.That(read_all_includes fsproj_path, Is.EqualTo(box [ "A.fs" ]))
        Assert.That(child_names project.Children, Is.EqualTo(box [ "A.fs" ]))

    [<Test>]
    member _.TryMoveOnlyRootFileIntoSubfolder() : unit =
        fsproj_path <- write_fsproj temp_dir [ "A.fs" ]
        let project = load fsproj_path

        match FileTreeFileOperations.TryMove(project, find_file project.Children "A.fs", "Sub/A.fs") with
        | Ok() -> ()
        | Error reason -> Assert.Fail(reason)

        Assert.That(read_all_includes fsproj_path, Is.EqualTo(box [ "Sub\\A.fs" ]))
        Assert.That(System.IO.File.Exists(System.IO.Path.Combine(temp_dir, "Sub", "A.fs")), Is.True)

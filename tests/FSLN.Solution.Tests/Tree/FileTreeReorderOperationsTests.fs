namespace FSLN.Solution.Tests

open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type FileTreeReorderOperationsTests() =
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
    member _.MoveUpAcrossItemGroupsDoesNotThrow() : unit =
        fsproj_path <- write_fsproj_raw temp_dir two_groups [ "A.fs"; "B.fs"; "README.md" ]
        let project = load fsproj_path
        FileTreeReorderOperations.MoveUp(project, find_file project.Children "README.md")
        Assert.That(read_all_includes fsproj_path, Is.EqualTo(box [ "A.fs"; "README.md"; "B.fs" ]))
        Assert.That(child_names project.Children, Is.EqualTo(box [ "A.fs"; "README.md"; "B.fs" ]))

    [<Test>]
    member _.MoveDownAcrossItemGroupsDoesNotThrow() : unit =
        fsproj_path <- write_fsproj_raw temp_dir two_groups [ "A.fs"; "B.fs"; "README.md" ]
        let project = load fsproj_path
        FileTreeReorderOperations.MoveDown(project, find_file project.Children "B.fs")
        Assert.That(read_all_includes fsproj_path, Is.EqualTo(box [ "A.fs"; "README.md"; "B.fs" ]))

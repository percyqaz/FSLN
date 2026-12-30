namespace FSLN.Solution.Tests

open System
open System.IO
open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type FileTreeOperationsTests() =
    let mutable temp_dir = ""

    [<SetUp>]
    member _.SetUp() : unit =
        temp_dir <- Directory.CreateTempSubdirectory("fsln-tests-" + Guid.NewGuid().ToString("N")).FullName
        Directory.SetCurrentDirectory(temp_dir)

    [<TearDown>]
    member _.TearDown() : unit =
        try
            Directory.Delete(temp_dir, true)
        with _ ->
            ()

    [<Test(Description = "This test demonstrates how the framework works")>]
    member _.TestFramework_Example() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Foo", _.WithFile("A.fs").WithFolder("Bar", _.WithFile("B.fs")).WithFile("C.fs"))
                        .WithFile("D.fs")
                        .WithFile("E.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Foo", _.WithFile("A.fs").WithFolder("Bar", _.WithFile("B.fs")).WithFile("C.fs"))
                .WithFile("D.fs")
                .WithFile("E.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder(
                        "Foo",
                        _.WithFile("A.fs").WithExpandedFolder("Bar", _.WithFile("B.fs")).Selected().WithFile("C.fs")
                    )
                        .WithFile("D.fs")
                        .WithFile("E.fs")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("Bar/")

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.NewFileGoesBeneathSelectedFileInFsproj() : unit =
        let fsproj_path = write_fsproj temp_dir [ "A.fs"; "B.fs"; "C.fs" ]
        let project = load fsproj_path
        let selected = File(find_file project.Children "A.fs")

        Assert.That(project.NewFile(selected, "New.fs").IsOk, Is.True)
        Assert.That(child_names project.Children, Is.EqualTo(box [ "A.fs"; "New.fs"; "B.fs"; "C.fs" ]))
        Assert.That(read_includes fsproj_path, Is.EqualTo(box [ "A.fs"; "New.fs"; "B.fs"; "C.fs" ]))

    [<Test>]
    member _.NewFileGoesLastInFileSystemProjectAndStaysThere() : unit =
        for name in [ "a.cs"; "b.cs"; "c.cs" ] do
            File.WriteAllText(Path.Combine(temp_dir, name), "")

        let load_project () : ProjectFileTree =
            let ordering = OrderFile(Path.Combine(temp_dir, ".fslnorder"))
            let workspace = { Solution = Virtual; RootPath = temp_dir; Ordering = ordering }

            let guts =
                {
                    ProjectFilePath = Path.normalise(Path.Combine(temp_dir, ".fslnorder"))
                    BaseDirectory = Path.normalise(temp_dir)
                    Ordering = ordering
                }

            WorkspaceLoader.LoadFileSystemProject(workspace, "Test", guts)

        let project = load_project()
        let selected = File(find_file project.Children "a.cs")

        Assert.That(project.NewFile(selected, "0.cs").IsOk, Is.True)
        Assert.That(child_names project.Children, Is.EqualTo(box [ "a.cs"; "b.cs"; "c.cs"; "0.cs" ]))
        Assert.That(child_names (load_project()).Children, Is.EqualTo(box [ "a.cs"; "b.cs"; "c.cs"; "0.cs" ]))

    [<Test>]
    member _.RenamedFolderIsTheParentOfItsChildren() : unit =
        let project = load(write_fsproj temp_dir [ "A.fs"; "Sub\B.fs"; "Sub\Inner\C.fs" ])

        Assert.That(project.Rename(Folder(find_folder project.Children "Sub"), "Renamed").IsOk, Is.True)
        let renamed = find_folder project.Children "Renamed"

        for child in renamed.Children do
            Assert.That((child.Parent = Parent.Folder(renamed)), Is.True)

    [<TestCase("", "")>]
    [<TestCase("src", "src/")>]
    [<TestCase("src/", "src/")>]
    member _.VirtualProjectOperationsStayInItsFolder(project_folder: string, expected_prefix: string) : unit =
        let fsln_folder = Path.Combine(temp_dir, ".fsln")
        let base_folder = Path.Combine(temp_dir, project_folder)
        Directory.CreateDirectory(fsln_folder) |> ignore
        Directory.CreateDirectory(base_folder) |> ignore
        File.WriteAllText(Path.Combine(fsln_folder, "Test.fslnproj"), project_folder)
        File.WriteAllText(Path.Combine(base_folder, "a.txt"), "")
        File.WriteAllText(Path.Combine(base_folder, "b.txt"), "")

        let workspace = Workspace.CreateBasedOnFslnFolder(temp_dir)
        let project = workspace.ReloadSolution().Projects.[0]
        let expected_path = Path.normalise(temp_dir) + "/" + expected_prefix

        match project.NewFile(File(find_file project.Children "a.txt"), "new.txt") with
        | Ok file -> Assert.That(file.FullPath, Is.EqualTo(expected_path + "new.txt"))
        | Error reason -> Assert.Fail(reason)

        match project.MoveIntoFolder(File(find_file project.Children "a.txt"), "docs") with
        | Ok file -> Assert.That(file.FullPath, Is.EqualTo(expected_path + "docs/a.txt"))
        | Error reason -> Assert.Fail(reason)

        let reloaded = workspace.ReloadSolution().Projects.[0]
        Assert.That(child_names reloaded.Children, Is.EquivalentTo([ "docs/"; "b.txt"; "new.txt" ]))
        Assert.That(child_names (find_folder reloaded.Children "docs").Children, Is.EqualTo(box [ "a.txt" ]))

    [<Test>]
    member _.MergingFoldersKeepsNestedParentsCorrect() : unit =
        let project = load(write_fsproj temp_dir [ "Sub\One\A.fs"; "X.fs"; "Sub\Two\B.fs" ])

        project.MoveDown(File(find_file project.Children "X.fs")) |> ignore
        Assert.That(child_names project.Children, Is.EqualTo(box [ "Sub/"; "X.fs" ]))
        let merged = find_folder project.Children "Sub"
        let nested = find_folder merged.Children "Two"
        Assert.That((nested.Parent = Parent.Folder(merged)), Is.True)
        Assert.That(((find_file nested.Children "B.fs").Parent = Parent.Folder(nested)), Is.True)

    [<Test>]
    member _.NewFolder_MergesFolders() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs")).WithFile("B.fs").WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs"))
                .WithFile("C.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithFile("A.fs").WithFile("B.fs").Selected()).WithFile("C.fs")
                )
                .Build()

        // Act
        state.Select("B.fs")
        state.NewFolder("Sub")

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

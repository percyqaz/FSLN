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
    member _.NewFile_AddsFileLast_When_ProjectIsVirtual() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject("Project", _.WithFile("A.txt").WithFile("B.txt").WithFile("C.txt"))
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFile("0.txt").WithFile("A.txt").WithFile("B.txt").WithFile("C.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.txt").WithFile("B.txt").WithFile("C.txt").WithFile("0.txt").Selected()
                )
                .Build()

        // Act
        state.Select("A.txt")
        state.NewFile("0.txt")

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

    [<Test>]
    member _.NewFile_KeepsFileLast_When_ProjectIsVirtual_And_ProjectReloaded() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject("Project", _.WithFile("A.txt").WithFile("B.txt").WithFile("C.txt"))
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFile("0.txt").WithFile("A.txt").WithFile("B.txt").WithFile("C.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.txt").WithFile("B.txt").WithFile("C.txt").WithFile("0.txt").Selected()
                )
                .Build()

        // Act
        state.Select("A.txt")
        state.NewFile("0.txt")
        state.Reload()

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

    [<Test>]
    member _.RenamedFolderIsTheParentOfItsChildren() : unit =
        let project = load(write_fsproj temp_dir [ "A.fs"; "Sub\B.fs"; "Sub\Inner\C.fs" ])

        Assert.That(project.Rename(Folder(find_folder project.Children "Sub"), "Renamed").IsOk, Is.True)
        let renamed = find_folder project.Children "Renamed"

        for child in renamed.Children do
            Assert.That((child.Parent = Parent.Folder(renamed)), Is.True)

    [<Test>]
    member _.NewFolder_Works_When_ProjectIsVirtual() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject("Project", _.WithFile("A.txt").WithFile("B.txt"))
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFolder("Docs", _.WithFile("A.txt")).WithFile("B.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Docs", _.WithFile("A.txt").Selected()).WithFile("B.txt")
                )
                .Build()

        // Act
        state.Select("A.txt")
        state.NewFolder("Docs")

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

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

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
    member _.NewFile_AddsFileBeneathSelectedFile() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs").WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("New.fs").WithFile("B.fs").WithFile("C.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.fs").WithFile("New.fs").Selected().WithFile("B.fs").WithFile("C.fs")
                )
                .Build()

        // Act
        state.Select("A.fs")
        state.NewFile("New.fs")

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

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
    member _.Rename_Works_When_FolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFile("A.fs").WithFolder("Sub", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFile("A.fs")
                .WithFolder("Renamed", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithCollapsedFolder("Renamed").Selected())
                .Build()

        // Act
        state.Select("Sub/")
        state.Rename("Renamed")

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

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
    member _.MoveSelectionDown_MergesFolders() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Sub", _.WithFolder("One", _.WithFile("A.fs")))
                        .WithFile("X.fs")
                        .WithFolder("Sub", _.WithFolder("Two", _.WithFile("B.fs")))
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFolder("One", _.WithFile("A.fs")).WithFolder("Two", _.WithFile("B.fs")))
                .WithFile("X.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder(
                        "Sub",
                        _.WithExpandedFolder("One", _.WithFile("A.fs")).WithExpandedFolder("Two", _.WithFile("B.fs"))
                    )
                        .WithFile("X.fs")
                        .Selected()
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("X.fs")
        state.MoveSelectionDown()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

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

    [<Test>]
    member _.Rename_MergesNestedFolders() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Sub", _.WithFolder("Inner", _.WithFile("A.fs")))
                        .WithFolder("Old", _.WithFolder("Inner", _.WithFile("B.fs")))
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFolder("Inner", _.WithFile("A.fs").WithFile("B.fs")))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithExpandedFolder("Inner", _.WithFile("A.fs").WithFile("B.fs")))
                        .Selected()
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("Old/")
        state.Rename("Sub")

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveInside_MergesFolders() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Sub", _.WithFolder("Inner", _.WithFile("A.fs")))
                        .WithFolder("Inner", _.WithFile("B.fs"))
                        .WithFile("C.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFolder("Inner", _.WithFile("A.fs").WithFile("B.fs")))
                .WithFile("C.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder(
                        "Sub",
                        _.WithExpandedFolder("Inner", _.WithFile("A.fs").WithFile("B.fs")).Selected()
                    )
                        .WithFile("C.fs")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("B.fs")
        state.NavigateOut()
        state.MoveInside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_MergesFolders() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Sub", _.WithFolder("Inner", _.WithFile("A.fs")))
                        .WithFolder("Inner", _.WithFile("B.fs"))
                        .WithFile("C.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Inner", _.WithFile("A.fs").WithFile("B.fs"))
                .WithFile("C.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Inner", _.WithFile("A.fs").WithFile("B.fs")).Selected().WithFile("C.fs")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("A.fs")
        state.NavigateOut()
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

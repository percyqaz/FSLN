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

    [<Test>]
    member _.Delete_SelectsNextItem_When_FileIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs").WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("C.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithFile("C.fs").Selected())
                .Build()

        // Act
        state.Select("B.fs")
        state.Delete()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_SelectsFirstItem_When_LastItemIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs").WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("B.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").Selected().WithFile("B.fs"))
                .Build()

        // Act
        state.Select("C.fs")
        state.Delete()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_DeletesAllContents_When_FolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFile("A.fs")
                        .WithFolder("Sub", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                        .WithFile("D.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("D.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithFile("D.fs").Selected())
                .Build()

        // Act
        state.ExpandAll()
        state.Select("Sub/")
        state.Delete()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_DeletesParentFolders_When_OnlyFileInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFile("A.fs").WithFolder("Sub", _.WithFolder("Inner", _.WithFile("B.fs"))).WithFile("C.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("C.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithFile("C.fs").Selected())
                .Build()

        // Act
        state.ExpandAll()
        state.Select("B.fs")
        state.Delete()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_KeepsFile_When_OnlyFileInProjectIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace").WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs"))).Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFolder("Sub", _.WithFile("A.fs")).Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithExpandedFolder("Sub", _.WithFile("A.fs").Selected()))
                .Build()

        // Act
        state.ExpandAll()
        state.Select("A.fs")
        state.Delete()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_Works_When_ProjectIsVirtual() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject(
                    "Project",
                    _.WithFile("A.txt").WithFolder("Sub", _.WithFile("B.txt")).WithFile("Z.txt")
                )
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFile("A.txt").WithFile("Z.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.txt").WithFile("Z.txt").Selected())
                .Build()

        // Act
        state.ExpandAll()
        state.Select("Sub/")
        state.Delete()

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_Works_When_FileIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs").WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("C.fs").WithFile("B.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithFile("C.fs").Selected().WithFile("B.fs"))
                .Build()

        // Act
        state.Select("C.fs")
        state.MoveSelectionUp()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_MovesAllContents_When_FolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFile("A.fs")
                        .WithFolder("Sub", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                        .WithFile("D.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                .WithFile("A.fs")
                .WithFile("D.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithFile("B.fs").WithExpandedFolder("Inner", _.WithFile("C.fs")))
                        .Selected()
                        .WithFile("A.fs")
                        .WithFile("D.fs")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("Sub/")
        state.MoveSelectionUp()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_MovesAboveAllContents_When_ItemAboveIsFolder() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs")).WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFile("C.fs")
                .WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs"))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("C.fs").Selected().WithExpandedFolder("Sub", _.WithFile("A.fs").WithFile("B.fs"))
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("C.fs")
        state.MoveSelectionUp()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_KeepsOrder_When_FirstItemInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFolder("Sub", _.WithFile("B.fs").WithFile("C.fs")))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFile("A.fs")
                .WithFolder("Sub", _.WithFile("B.fs").WithFile("C.fs"))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.fs").WithExpandedFolder("Sub", _.WithFile("B.fs").Selected().WithFile("C.fs"))
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("B.fs")
        state.MoveSelectionUp()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_MergesFolders() : unit =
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
                .WithFile("X.fs")
                .WithFolder("Sub", _.WithFolder("One", _.WithFile("A.fs")).WithFolder("Two", _.WithFile("B.fs")))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("X.fs")
                        .Selected()
                        .WithExpandedFolder(
                            "Sub",
                            _.WithExpandedFolder("One", _.WithFile("A.fs"))
                                .WithExpandedFolder("Two", _.WithFile("B.fs"))
                        )
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("X.fs")
        state.MoveSelectionUp()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_KeepsNewOrder_When_ProjectIsVirtual_And_ProjectReloaded() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject("Project", _.WithFile("A.txt").WithFile("B.txt").WithFile("C.txt"))
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFile("A.txt").WithFile("C.txt").WithFile("B.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.txt").WithFile("C.txt").Selected().WithFile("B.txt"))
                .Build()

        // Act
        state.Select("C.txt")
        state.MoveSelectionUp()
        state.Reload()

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionDown_Works_When_FileIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs").WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("B.fs").WithFile("A.fs").WithFile("C.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("B.fs").WithFile("A.fs").Selected().WithFile("C.fs"))
                .Build()

        // Act
        state.Select("A.fs")
        state.MoveSelectionDown()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionDown_MovesAllContents_When_FolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Sub", _.WithFile("A.fs").WithFolder("Inner", _.WithFile("B.fs")))
                        .WithFolder("Other", _.WithFile("C.fs").WithFile("D.fs"))
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Other", _.WithFile("C.fs").WithFile("D.fs"))
                .WithFolder("Sub", _.WithFile("A.fs").WithFolder("Inner", _.WithFile("B.fs")))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Other", _.WithFile("C.fs").WithFile("D.fs"))
                        .WithExpandedFolder("Sub", _.WithFile("A.fs").WithExpandedFolder("Inner", _.WithFile("B.fs")))
                        .Selected()
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("Sub/")
        state.MoveSelectionDown()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionDown_KeepsOrder_When_LastItemInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs")).WithFile("C.fs"))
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
        state.ExpandAll()
        state.Select("B.fs")
        state.MoveSelectionDown()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionDown_KeepsNewOrder_When_ProjectIsVirtual_And_ProjectReloaded() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject("Project", _.WithFile("A.txt").WithFile("B.txt").WithFile("C.txt"))
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFile("B.txt").WithFile("A.txt").WithFile("C.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("B.txt").WithFile("A.txt").Selected().WithFile("C.txt"))
                .Build()

        // Act
        state.Select("A.txt")
        state.MoveSelectionDown()
        state.Reload()

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveInside_Works_When_FileIsSelected() : unit =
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
        state.ExpandAll()
        state.Select("B.fs")
        state.MoveInside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveInside_MovesAllContents_When_FolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Sub", _.WithFile("A.fs"))
                        .WithFolder("Other", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                        .WithFile("D.fs")
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder(
                    "Sub",
                    _.WithFile("A.fs").WithFolder("Other", _.WithFile("B.fs").WithFolder("Inner", _.WithFile("C.fs")))
                )
                .WithFile("D.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithFile("A.fs").WithCollapsedFolder("Other").Selected())
                        .WithFile("D.fs")
                )
                .Build()

        // Act
        state.Select("Other/")
        state.MoveInside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveInside_KeepsItemInPlace_When_ItemAboveIsFile() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace").WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs")).Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("B.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithFile("B.fs").Selected())
                .Build()

        // Act
        state.Select("B.fs")
        state.MoveInside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveInside_KeepsItemInPlace_When_FirstItemIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFolder("Sub", _.WithFile("B.fs")))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFolder("Sub", _.WithFile("B.fs")).Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.fs").Selected().WithExpandedFolder("Sub", _.WithFile("B.fs"))
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("A.fs")
        state.MoveInside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveInside_Works_When_ProjectIsVirtual() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithVirtualProject(
                    "Project",
                    _.WithFolder("Sub", _.WithFile("A.txt")).WithFile("T.txt").WithFile("Z.txt")
                )
                .Load(temp_dir)

        let expected_files =
            FileSystemStateBuilder().WithFolder("Sub", _.WithFile("A.txt").WithFile("T.txt")).WithFile("Z.txt").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithFile("A.txt").WithFile("T.txt").Selected()).WithFile("Z.txt")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("T.txt")
        state.MoveInside()

        // Assert
        state.AssertFileSystemState("Project", expected_files)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_PlacesItemAboveFolder_When_FirstItemInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs")).WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFile("A.fs")
                .WithFolder("Sub", _.WithFile("B.fs"))
                .WithFile("C.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.fs").Selected().WithExpandedFolder("Sub", _.WithFile("B.fs")).WithFile("C.fs")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("A.fs")
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_PlacesItemBelowFolder_When_LastItemInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs")).WithFile("C.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFile("A.fs"))
                .WithFile("B.fs")
                .WithFile("C.fs")
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithFile("A.fs")).WithFile("B.fs").Selected().WithFile("C.fs")
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("B.fs")
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_SplitsFolder_When_MiddleItemInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs").WithFile("B.fs").WithFile("C.fs")))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Sub", _.WithFile("A.fs"))
                .WithFile("B.fs")
                .WithFolder("Sub", _.WithFile("C.fs"))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Sub", _.WithFile("A.fs"))
                        .WithFile("B.fs")
                        .Selected()
                        .WithExpandedFolder("Sub", _.WithFile("C.fs"))
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("B.fs")
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_DeletesFolder_When_OnlyItemInFolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFolder("Sub", _.WithFile("A.fs")).WithFile("B.fs"))
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("B.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").Selected().WithFile("B.fs"))
                .Build()

        // Act
        state.ExpandAll()
        state.Select("A.fs")
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_MovesAllContents_When_FolderIsSelected() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder(
                        "Sub",
                        _.WithFolder("Inner", _.WithFile("A.fs").WithFolder("Deep", _.WithFile("B.fs")))
                            .WithFile("C.fs")
                    )
                )
                .Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project")
                .WithFolder("Inner", _.WithFile("A.fs").WithFolder("Deep", _.WithFile("B.fs")))
                .WithFolder("Sub", _.WithFile("C.fs"))
                .Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithCollapsedFolder("Inner").Selected().WithExpandedFolder("Sub", _.WithFile("C.fs"))
                )
                .Build()

        // Act
        state.Select("Inner/")
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveOutside_KeepsItemInPlace_When_ItemIsNotInFolder() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace").WithFsproj("Project", _.WithFile("A.fs").WithFile("B.fs")).Load(temp_dir)

        let expected_proj =
            FsprojStateBuilder("Project").WithFile("A.fs").WithFile("B.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Project", _.WithFile("A.fs").WithFile("B.fs").Selected())
                .Build()

        // Act
        state.Select("B.fs")
        state.MoveOutside()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionUp_KeepsNewOrder_When_ProjectIsSelected_And_ProjectReloaded() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("One", _.WithFile("A.fs"))
                .WithFsproj("Two", _.WithFile("B.fs"))
                .Load(temp_dir)

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Two", _.WithFile("B.fs"))
                .Selected()
                .WithExpandedProject("One", _.WithFile("A.fs"))
                .Build()

        // Act
        state.ExpandAll()
        state.Select("B.fs")
        state.NavigateOut()
        state.MoveSelectionUp()
        state.Reload()

        // Assert
        state.AssertView(expected_view)

    [<Test>]
    member _.MoveSelectionDown_KeepsNewOrder_When_ProjectIsSelected_And_ProjectReloaded() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("One", _.WithFile("A.fs"))
                .WithFsproj("Two", _.WithFile("B.fs"))
                .Load(temp_dir)

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject("Two", _.WithFile("B.fs"))
                .WithExpandedProject("One", _.WithFile("A.fs"))
                .Selected()
                .Build()

        // Act
        state.ExpandAll()
        state.Select("A.fs")
        state.NavigateOut()
        state.MoveSelectionDown()
        state.Reload()

        // Assert
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_Works_When_FolderIsMissingFromDisk() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFolder("Gone", _.WithFile("B.fs").WithFile("C.fs")))
                .Load(temp_dir)

        Directory.Delete(Path.Combine(temp_dir, "Project", "Gone"), true)

        let expected_proj = FsprojStateBuilder("Project").WithFile("A.fs").Build()

        let expected_view =
            StateViewBuilder("Workspace").WithExpandedProject("Project", _.WithFile("A.fs").Selected()).Build()

        // Act
        state.Select("Gone/")
        state.Delete()

        // Assert
        state.AssertFsprojState(expected_proj)
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_Works_When_FileIsInFolderMissingFromDisk_And_ProjectReloaded() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj("Project", _.WithFile("A.fs").WithFolder("Gone", _.WithFile("B.fs").WithFile("C.fs")))
                .Load(temp_dir)

        Directory.Delete(Path.Combine(temp_dir, "Project", "Gone"), true)

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithFile("A.fs").WithExpandedFolder("Gone", _.WithFile("C.fs").Selected())
                )
                .Build()

        // Act
        state.Select("B.fs")
        state.Delete()
        state.Reload()

        // Assert
        state.AssertView(expected_view)

    [<Test>]
    member _.Delete_MergesFolders() : unit =
        // Arrange
        let state =
            WorkspaceBuilder("Workspace")
                .WithFsproj(
                    "Project",
                    _.WithFolder("Foo", _.WithFile("A.fs")).WithFile("X.fs").WithFolder("Foo", _.WithFile("B.fs"))
                )
                .Load(temp_dir)

        let expected_view =
            StateViewBuilder("Workspace")
                .WithExpandedProject(
                    "Project",
                    _.WithExpandedFolder("Foo", _.WithFile("A.fs").WithFile("B.fs")).Selected()
                )
                .Build()

        // Act
        state.ExpandAll()
        state.Select("X.fs")
        state.Delete()

        // Assert
        state.AssertView(expected_view)

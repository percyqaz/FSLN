namespace FSLN.Solution.Tests

open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type FileTreeOperationsTests() =
    let mutable temp_dir = ""

    [<SetUp>]
    member _.SetUp() : unit = temp_dir <- create_temp_dir()

    [<TearDown>]
    member _.TearDown() : unit = delete_temp_dir temp_dir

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
            System.IO.File.WriteAllText(System.IO.Path.Combine(temp_dir, name), "")

        let load_project () : ProjectFileTree =
            let ordering = OrderFile(System.IO.Path.Combine(temp_dir, ".fslnorder"))
            let workspace = { Solution = Virtual; RootPath = temp_dir; Ordering = ordering }

            let guts =
                {
                    ProjectFilePath = Path.normalise(System.IO.Path.Combine(temp_dir, ".fslnorder"))
                    BaseDirectory = temp_dir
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

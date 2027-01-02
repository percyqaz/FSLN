namespace FSLN.Solution.Tests

open System
open System.IO
open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type WorkspaceLoaderTests() =
    let mutable temp_dir = ""

    let load_and_capture_output (item: string) : string list * string =
        let item_group =
            $"""  <ItemGroup>
    <Compile Include="A.fs" />
    {item}
  </ItemGroup>"""

        let fsproj_path = write_fsproj_raw temp_dir item_group [ "A.fs" ]
        let original_output = Console.Out
        use output = new StringWriter()
        Console.SetOut(output)

        try
            let project = load fsproj_path
            child_names project.Children, output.ToString()
        finally
            Console.SetOut(original_output)

    let reload_and_capture_output (solution_entry: string) : Solution * string =
        let solution_path = Path.Combine(temp_dir, "Workspace.sln")

        let contents =
            [
                ""
                "Microsoft Visual Studio Solution File, Format Version 12.00"
                "# Visual Studio Version 17"
                solution_entry
                "EndProject"
                "Global"
                "EndGlobal"
            ]

        File.WriteAllLines(solution_path, contents)
        let original_output = Console.Out
        use output = new StringWriter()
        Console.SetOut(output)

        try
            let solution = Workspace.CreateBasedOnSolution(solution_path).ReloadSolution()
            solution, output.ToString()
        finally
            Console.SetOut(original_output)

    [<SetUp>]
    member _.SetUp() : unit = temp_dir <- create_temp_dir()

    [<TearDown>]
    member _.TearDown() : unit = delete_temp_dir temp_dir

    [<TestCase("Update")>]
    [<TestCase("Remove")>]
    member _.ItemsWithoutIncludeAreSkippedSilently(attribute: string) : unit =
        let children, output =
            load_and_capture_output $"<None {attribute}=\"settings.json\" />"

        Assert.That(children, Is.EqualTo(box [ "A.fs" ]))
        Assert.That(output, Is.Empty)

    [<Test>]
    member _.FilesOutsideTheProjectFolderAreStillReported() : unit =
        let children, output =
            load_and_capture_output "<Compile Include=\"..\\Outside.fs\" />"

        Assert.That(children, Is.EqualTo(box [ "A.fs" ]))
        Assert.That(output, Does.Contain("is outside the project folder"))

    [<Test>]
    member _.ReloadSolution_SkipsSolutionFoldersSilently() : unit =
        let solution, output =
            reload_and_capture_output
                "Project(\"{2150E333-8FDC-42A3-9474-1A3956D46DE8}\") = \"Docs\", \"Docs\", \"{11111111-1111-1111-1111-111111111111}\""

        Assert.That(solution.Projects, Is.Empty)
        Assert.That(output, Is.Empty)

    [<Test>]
    member _.ReloadSolution_ReportsProject_When_ProjectIsMissing() : unit =
        let solution, output =
            reload_and_capture_output
                "Project(\"{F2A71F9B-5D33-465A-A702-920D77279786}\") = \"Gone\", \"Gone\\Gone.fsproj\", \"{22222222-2222-2222-2222-222222222222}\""

        Assert.That(solution.Projects, Is.Empty)
        Assert.That(output, Does.Contain("could not be found"))

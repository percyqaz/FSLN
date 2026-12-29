namespace FSLN.Solution.Tests

open System
open System.IO
open NUnit.Framework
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

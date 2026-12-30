namespace FSLN.Solution.Tests

open System
open FSLN.Solution

module TestProject =
    let create_temp_dir () : string =
        System.IO.Directory.CreateTempSubdirectory("fsln-tests-" + Guid.NewGuid().ToString("N")).FullName

    let delete_temp_dir (dir: string) : unit =
        try
            if System.IO.Directory.Exists(dir) then
                System.IO.Directory.Delete(dir, true)
        with _ ->
            ()

    let write_fsproj_raw (dir: string) (item_groups_xml: string) (files_to_create: string list) : string =
        let fsproj_path = System.IO.Path.Combine(dir, "Test.fsproj")

        let contents =
            $"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
{item_groups_xml}
</Project>
"""

        System.IO.File.WriteAllText(fsproj_path, contents)

        for include_path in files_to_create do
            let file_path =
                System.IO.Path.Combine(dir, include_path.Replace('\\', System.IO.Path.DirectorySeparatorChar))

            let parent_dir = System.IO.Path.GetDirectoryName(file_path)

            if not(String.IsNullOrEmpty(parent_dir)) then
                System.IO.Directory.CreateDirectory(parent_dir) |> ignore

            System.IO.File.WriteAllText(file_path, "")

        fsproj_path

    let child_names (children: ResizeArray<FileTreeEntry>) : string list =
        children
        |> Seq.map(
            function
            | File file -> file.Name
            | Folder folder -> folder.Name + "/"
        )
        |> List.ofSeq

    let load (fsproj_path: string) : ProjectFileTree =
        WorkspaceLoader.LoadFSharpProject("Test", fsproj_path)

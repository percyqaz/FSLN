namespace FSLN.Solution.Tests

open System
open System.Xml.Linq
open FSLN.Solution

module TestProject =
    let create_temp_dir () : string =
        let dir =
            System.IO.Path.Combine(System.IO.Path.GetTempPath(), "fsln-tests", Guid.NewGuid().ToString("N"))

        System.IO.Directory.CreateDirectory(dir) |> ignore
        dir

    let delete_temp_dir (dir: string) : unit =
        try
            if System.IO.Directory.Exists(dir) then
                System.IO.Directory.Delete(dir, true)
        with _ ->
            ()

    let write_fsproj (dir: string) (compile_includes: string list) : string =
        let fsproj_path = System.IO.Path.Combine(dir, "Test.fsproj")

        let compile_items =
            compile_includes
            |> List.map(fun include_path -> $"    <Compile Include=\"{include_path}\" />")
            |> String.concat Environment.NewLine

        let contents =
            $"""<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
  </PropertyGroup>
  <ItemGroup>
{compile_items}
  </ItemGroup>
</Project>
"""

        System.IO.File.WriteAllText(fsproj_path, contents)

        for include_path in compile_includes do
            let file_path =
                System.IO.Path.Combine(dir, include_path.Replace('\\', System.IO.Path.DirectorySeparatorChar))

            let parent_dir = System.IO.Path.GetDirectoryName(file_path)

            if not(String.IsNullOrEmpty(parent_dir)) then
                System.IO.Directory.CreateDirectory(parent_dir) |> ignore

            System.IO.File.WriteAllText(file_path, "")

        fsproj_path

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

    let read_includes (fsproj_path: string) : string list =
        XDocument.Load(fsproj_path).Descendants()
        |> Seq.filter(fun element ->
            element.Name.LocalName = "Compile"
            && not(isNull element.Parent)
            && element.Parent.Name.LocalName = "ItemGroup"
        )
        |> Seq.choose(fun element ->
            let attribute = element.Attribute(XName.Get("Include"))
            if isNull attribute then None else Some attribute.Value
        )
        |> List.ofSeq

    let read_all_includes (fsproj_path: string) : string list =
        XDocument.Load(fsproj_path).Descendants()
        |> Seq.filter(fun element -> not(isNull element.Parent) && element.Parent.Name.LocalName = "ItemGroup")
        |> Seq.choose(fun element ->
            let attribute = element.Attribute(XName.Get("Include"))
            if isNull attribute then None else Some attribute.Value
        )
        |> List.ofSeq

    let read_item_kind (fsproj_path: string) (include_value: string) : string =
        XDocument.Load(fsproj_path).Descendants()
        |> Seq.tryFind(fun element ->
            not(isNull element.Parent)
            && element.Parent.Name.LocalName = "ItemGroup"
            && let attribute = element.Attribute(XName.Get("Include")) in
               not(isNull attribute) && attribute.Value = include_value
        )
        |> Option.map(fun element -> element.Name.LocalName)
        |> Option.defaultWith(fun () -> failwith $"Item not found: {include_value}")

    let child_names (children: ResizeArray<FileTreeEntry>) : string list =
        children
        |> Seq.map(
            function
            | File file -> file.Name
            | Folder folder -> folder.Name + "/"
        )
        |> List.ofSeq

    let find_file (children: ResizeArray<FileTreeEntry>) (name: string) : FileTreeFile =
        children
        |> Seq.tryPick(
            function
            | File file when file.Name = name -> Some file
            | _ -> None
        )
        |> Option.defaultWith(fun () -> failwith $"File not found: {name}")

    let find_folder (children: ResizeArray<FileTreeEntry>) (name: string) : FileTreeFolder =
        children
        |> Seq.tryPick(
            function
            | Folder folder when folder.Name = name -> Some folder
            | _ -> None
        )
        |> Option.defaultWith(fun () -> failwith $"Folder not found: {name}")

    let load (fsproj_path: string) : ProjectFileTree =
        WorkspaceLoader.LoadFSharpProject("Test", fsproj_path)

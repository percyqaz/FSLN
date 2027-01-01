namespace FSLN.Solution

open System
open System.IO

module Path =

    let normalise (path: string) : string =
        Uri(Path.GetFullPath(path.Replace('\\', '/'))).LocalPath.Replace('\\', Path.AltDirectorySeparatorChar)

    let get_directory_name (path: string) : string =
        Path.GetDirectoryName(path).Replace('\\', Path.AltDirectorySeparatorChar)

    let inline walk_tree_specific_folder (target: string) : string option =
        let mutable current_path = Path.GetFullPath(".")

        while current_path <> null && not(Directory.Exists(Path.Combine(current_path, target))) do
            current_path <- Path.GetDirectoryName(current_path)

        if current_path = null then None else Some(current_path)

    let find_fsln_workspace_root () = walk_tree_specific_folder(".fsln")

    let walk_tree_specific_filetypes (targets: string array) : string option =
        let mutable current_path = Path.GetFullPath(".")
        let mutable result: string option = None

        while current_path <> null && result.IsNone do
            result <-
                Directory.EnumerateFiles(current_path)
                |> Seq.filter(fun file -> Array.contains (Path.GetExtension(file).ToLower()) targets)
                |> Seq.sortBy(fun file -> Array.IndexOf(targets, Path.GetExtension(file).ToLower()), file)
                |> Seq.tryHead

            current_path <- Path.GetDirectoryName(current_path)

        result

    let is_ignored_folder (name: string) : bool =
        name = "bin" || name = "obj" || name = ".git" || name = ".fsln"

    let rec delete_empty_folders (path: string) : unit =
        let options = EnumerationOptions(AttributesToSkip = FileAttributes.ReparsePoint)

        for folder in Directory.GetDirectories(path, "*", options) do
            if not(is_ignored_folder(Path.GetFileName(folder))) then
                delete_empty_folders(folder)

                try
                    if Seq.isEmpty(Directory.EnumerateFileSystemEntries(folder)) then
                        Directory.Delete(folder)
                with
                | :? IOException
                | :? UnauthorizedAccessException -> ()

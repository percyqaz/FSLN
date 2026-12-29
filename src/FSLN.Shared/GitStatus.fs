namespace FSLN.Shared

open System.IO
open System.Diagnostics

[<Struct>]
type GitStatusType =
    | Unchanged
    | Modified
    | TypeChanged
    | Added
    | Deleted
    | Renamed
    | Copied
    | Unmerged
    | Untracked

    override this.ToString() : string =
        match this with
        | Unchanged -> "."
        | Modified -> "M"
        | TypeChanged -> "T"
        | Added -> "A"
        | Deleted -> "D"
        | Renamed -> "R"
        | Copied -> "C"
        | Unmerged -> "U"
        | Untracked -> "?"

    static member FromChar(value: char) : GitStatusType =
        match value with
        | ' '
        | '.' -> Unchanged
        | 'M' -> Modified
        | 'T' -> TypeChanged
        | 'A' -> Added
        | 'D' -> Deleted
        | 'R' -> Renamed
        | 'C' -> Copied
        | 'U' -> Unmerged
        | '?' -> Untracked
        | other -> failwithf "Unrecognised GitStatusType '%c'" other

[<Struct>]
type GitFileStatus = { Index: GitStatusType; WorkingTree: GitStatusType }

type GitStatus =
    {
        RootPath: string
        Branch: string
        Upstream: string option
        AheadBehind: (int * int) option
        Files: Map<string, GitFileStatus>
        IndexDirty: int
        WorkingTreeDirty: int
    }

    member this.Ahead: int option =
        this.AheadBehind |> Option.map fst |> Option.filter((<>) 0)

    member this.Behind: int option =
        this.AheadBehind |> Option.map snd |> Option.filter((<>) 0)

    static member Parse(raw: string, root_path: string) : GitStatus =
        let mutable branch_head = ""
        let mutable branch_upstream: string option = None
        let mutable branch_ab: (int * int) option = None
        let mutable files: Map<string, GitFileStatus> = Map.empty

        let inline parse_header (line: string array) : unit =
            match line.[1] with
            | "branch.head" -> branch_head <- line.[2]
            | "branch.upstream" -> branch_upstream <- Some line.[2]
            | "branch.ab" -> branch_ab <- Some(int(line.[2].Substring(1)), int(line.[3].Substring(1)))
            | _ -> ()

        let add_file (path: string) (status: GitFileStatus) : unit =
            files <- files.Add(root_path + "/" + path, status)

        let lines = raw.Split('\u0000')

        for line in lines do
            if line.StartsWith("# ") then
                parse_header(line.Split(' '))
            elif line.StartsWith("1 ") then
                let parts = line.Split(' ', 9)

                if parts.Length = 9 then
                    let xy = parts.[1]

                    add_file
                        parts.[8]
                        { Index = GitStatusType.FromChar(xy.[0]); WorkingTree = GitStatusType.FromChar(xy.[1]) }
            elif line.StartsWith("u ") then
                let parts = line.Split(' ', 11)

                if parts.Length = 11 then
                    let xy = parts.[1]

                    add_file
                        parts.[10]
                        { Index = GitStatusType.FromChar(xy.[0]); WorkingTree = GitStatusType.FromChar(xy.[1]) }
            elif line.StartsWith("? ") then
                add_file (line.Substring(2)) { Index = Unchanged; WorkingTree = Untracked }

        {
            RootPath = root_path
            Branch = branch_head
            Upstream = branch_upstream
            AheadBehind = branch_ab
            Files = files
            IndexDirty = files.Values |> Seq.map _.Index |> Seq.filter((<>) Unchanged) |> Seq.length
            WorkingTreeDirty = files.Values |> Seq.map _.WorkingTree |> Seq.filter((<>) Unchanged) |> Seq.length
        }

    static member Fetch(current_directory: string) : GitStatus option =

        let inline walk_tree_specific_folder (target: string) : string option =
            let mutable current_path = Path.GetFullPath(current_directory)

            while current_path <> null && not(Directory.Exists(Path.Combine(current_path, target))) do
                current_path <- Path.GetDirectoryName(current_path)

            if current_path = null then None else Some(current_path)

        match walk_tree_specific_folder(".git") with
        | None -> None
        | Some path_to_repo ->
            try
                let start_info =
                    ProcessStartInfo(
                        "git",
                        "--no-optional-locks status --ignore-submodules --no-renames --untracked-files=all --porcelain=v2 -z -b",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        WorkingDirectory = current_directory
                    )

                use proc = Process.Start(start_info)
                proc.BeginErrorReadLine()
                let output = proc.StandardOutput.ReadToEnd()
                proc.WaitForExit()
                if proc.ExitCode = 0 then Some(GitStatus.Parse(output, path_to_repo.Replace('\\', '/'))) else None
            with _ ->
                None

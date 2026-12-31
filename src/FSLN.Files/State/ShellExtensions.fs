namespace FSLN.Files

open System
open System.IO
open System.Diagnostics
open System.Runtime.CompilerServices
open FSLN.Shared

type ShellExtensions =

    [<Extension>]
    static member ApplySubstitutions(state: State, command: string) : string =
        let full_path =
            match state.ActivePane.Selected with
            | Some(File f)
            | Some(Folder f) -> Path.Combine(state.ActivePane.Directory, f)
            | None -> state.ActivePane.Directory

        let name =
            match state.ActivePane.Selected with
            | Some(File f)
            | Some(Folder f) -> f
            | None -> ""

        let git_path =
            match state.ActivePane.GitStatus with
            | Some status -> Path.GetRelativePath(status.RootPath, full_path)
            | None -> ""

        command
            .Replace("$$", '\uFFFD'.ToString())
            .Replace("$GITPATH", git_path)
            .Replace("$NAME", name)
            .Replace("$", full_path)
            .Replace('\uFFFD', '$')

    [<Extension>]
    static member CreateStartInfo(state: State, command: string) : ProcessStartInfo =
        let start_info = ShellCommand.CreateStartInfo(state.ApplySubstitutions(command))
        start_info.WorkingDirectory <- state.ActivePane.Directory
        start_info

    [<Extension>]
    static member DispatchShell(state: State, command: string) : unit =
        let start_info = state.CreateStartInfo(command)

        Console.Write(
            AnsiCodes.LeaveSecondScreen + AnsiCodes.SaveScreen + AnsiCodes.ClearScreen + AnsiCodes.CursorToOrigin
        )

        let proc = Process.Start(start_info)

        let ctrl_c_handler =
            Console.CancelKeyPress.Subscribe(fun ev ->
                if not(command.StartsWith("vim")) then
                    ev.Cancel <- true
                    proc.Kill()
                    Console.WriteLine("Process force-killed!".ForeColor(0xFF8888))
            )

        proc.WaitForExit()
        ctrl_c_handler.Dispose()

        if proc.ExitCode <> 0 then
            Console.ReadKey(true) |> ignore
            state.StatusLine <- sprintf "(%i)" proc.ExitCode

        elif Console.GetCursorPosition() <> struct (0, 0) then
            Console.WriteLine("Press any key to return".ForeColor(0x666666))
            Console.ReadKey(true) |> ignore

        Console.Write(AnsiCodes.RestoreScreen + AnsiCodes.EnterSecondScreen)

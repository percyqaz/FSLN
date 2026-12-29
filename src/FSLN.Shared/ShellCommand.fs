namespace FSLN.Shared

open System
open System.Diagnostics

type ShellCommand =

    static member CreateStartInfo(command: string) : ProcessStartInfo =
        if OperatingSystem.IsWindows() then
            ProcessStartInfo("cmd.exe", "/s /c \"" + command + "\"")
        else
            let start_info = ProcessStartInfo("/bin/sh")
            start_info.ArgumentList.Add("-c")
            start_info.ArgumentList.Add(command)
            start_info

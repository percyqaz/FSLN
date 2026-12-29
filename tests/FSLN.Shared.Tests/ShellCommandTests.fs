namespace FSLN.Shared.Tests

open System
open FSLN.Shared
open NUnit.Framework

[<TestFixture>]
type ShellCommandTests() =

    [<Test>]
    member _.WindowsUsesSingleArgumentsString() : unit =
        if not(OperatingSystem.IsWindows()) then
            Assert.Ignore("Windows only")

        let start_info = ShellCommand.CreateStartInfo("echo \"a b\"")
        Assert.That(start_info.FileName, Is.EqualTo("cmd.exe"))
        Assert.That(start_info.Arguments, Is.EqualTo("/s /c \"echo \"a b\"\""))
        Assert.That(start_info.ArgumentList.Count, Is.EqualTo(0))

    [<Test>]
    member _.WindowsKeepsQuotesAroundProgramAndArgument() : unit =
        if not(OperatingSystem.IsWindows()) then
            Assert.Ignore("Windows only")

        let start_info = ShellCommand.CreateStartInfo("\"cmd.exe\" /c echo \"a b\"")
        start_info.RedirectStandardOutput <- true
        use child_process = System.Diagnostics.Process.Start(start_info)
        let output = child_process.StandardOutput.ReadToEnd().TrimEnd()
        child_process.WaitForExit()

        Assert.That(child_process.ExitCode, Is.EqualTo(0))
        Assert.That(output, Is.EqualTo("\"a b\""))

    [<Test>]
    member _.UnixPassesCommandAsOneArgument() : unit =
        if OperatingSystem.IsWindows() then
            Assert.Ignore("Unix only")

        let command = "printf '%s' \"a b\""
        let start_info = ShellCommand.CreateStartInfo(command)
        Assert.That(start_info.FileName, Is.EqualTo("/bin/sh"))
        Assert.That(box(List.ofSeq start_info.ArgumentList), Is.EqualTo(box [ "-c"; command ]))

    [<Test>]
    member _.RunsCommandWithDoubleQuotes() : unit =
        let command, expected_output =
            if OperatingSystem.IsWindows() then "echo hello", "hello" else "printf '%s' \"x \\\"y\\\" z\"", "x \"y\" z"

        let start_info = ShellCommand.CreateStartInfo(command)
        start_info.RedirectStandardOutput <- true

        use child_process = new System.Diagnostics.Process()
        child_process.StartInfo <- start_info
        child_process.Start() |> ignore
        let output = child_process.StandardOutput.ReadToEnd().TrimEnd()
        child_process.WaitForExit()

        Assert.That(child_process.ExitCode, Is.EqualTo(0))
        Assert.That(output, Is.EqualTo(expected_output))

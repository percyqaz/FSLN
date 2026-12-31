namespace FSLN.Shared.Tests

open FSLN.Shared
open NUnit.Framework

[<TestFixture>]
type ScreenBufferTests() =

    let render (buffer: ScreenBuffer, line_count: int, cursor_line: int option) : string array =
        for i in 0 .. line_count - 1 do
            buffer.Line(sprintf "line %i" i, (cursor_line = Some i))

        buffer.RenderToArray("")

    [<Test>]
    member _.ScrollToTop_ShowsFirstLine_When_NoLineHasCursor() : unit =
        let buffer = ScreenBuffer(20)
        render(buffer, 100, Some 80) |> ignore

        buffer.ScrollToTop()
        let result = render(buffer, 100, None)

        Assert.That(result.[0], Is.EqualTo("line 0"))

    [<Test>]
    member _.ScrollToTop_KeepsCursorVisible_When_LaterLineHasCursor() : unit =
        let buffer = ScreenBuffer(20)

        buffer.ScrollToTop()
        let result = render(buffer, 100, Some 80)

        Assert.That(result, Does.Contain("line 80"))

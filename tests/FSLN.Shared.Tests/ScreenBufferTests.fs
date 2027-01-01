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

    [<Test>]
    member _.RenderToArray_ShowsAllLines_When_ShorterListFits() : unit =
        let buffer = ScreenBuffer(30)
        render(buffer, 100, Some 99) |> ignore

        let result = render(buffer, 20, Some 19)

        Assert.That(result.[0], Is.EqualTo("line 0"))
        Assert.That(result.[19], Is.EqualTo("line 19"))

    [<Test>]
    member _.RenderToArray_FillsView_When_ShorterListDoesNotFit() : unit =
        let buffer = ScreenBuffer(30)
        render(buffer, 100, Some 99) |> ignore

        let result = render(buffer, 40, Some 39)

        Assert.That(result.[0], Is.EqualTo("line 11"))
        Assert.That(result.[28], Is.EqualTo("line 39"))
        Assert.That(result.[29], Is.EqualTo(""))

    [<Test>]
    member _.RenderToArray_LeavesOneLineBelow_When_LastLineHasCursor() : unit =
        let buffer = ScreenBuffer(30)

        let result = render(buffer, 100, Some 99)

        Assert.That(result.[0], Is.EqualTo("line 71"))
        Assert.That(result.[28], Is.EqualTo("line 99"))
        Assert.That(result.[29], Is.EqualTo(""))

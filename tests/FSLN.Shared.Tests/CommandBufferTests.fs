namespace FSLN.Shared.Tests

open System
open FSLN.Shared
open NUnit.Framework

[<TestFixture>]
type CommandBufferTests() =

    [<Test>]
    member _.BindingThatKeepsGrowingOverflows() : unit =
        let keymap = Keymap()
        keymap.Alias("x", "xx")
        let buffer = CommandBuffer()
        buffer.AddKey(ConsoleKeyInfo('x', ConsoleKey.X, false, false, false))

        let error =
            Assert.Throws<BufferTooLongException>(fun () -> buffer.Dispatch(ignore, keymap))

        Assert.That(error.Message, Does.Contain("xxxx"))

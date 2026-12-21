namespace FSLN.Solution.Tests

open NUnit.Framework
open FSLN.Solution
open FSLN.Solution.Tests.TestProject

[<TestFixture>]
type OrderFileTests() =
    let mutable temp_dir = ""

    [<SetUp>]
    member _.SetUp() : unit = temp_dir <- create_temp_dir()

    [<TearDown>]
    member _.TearDown() : unit = delete_temp_dir temp_dir

    [<Test>]
    member _.MissingFileLoadsEmpty() : unit =
        let order_file = OrderFile(System.IO.Path.Combine(temp_dir, ".fslnorder"))
        Assert.That(order_file.Contains("a"), Is.False)

    [<Test>]
    member _.SaveAndReloadRoundTrips() : unit =
        let order_path = System.IO.Path.Combine(temp_dir, ".fslnorder")
        let order_file = OrderFile(order_path)
        order_file.StorePreservingOrder([ "a"; "b" ])
        order_file.Save()
        Assert.That(System.IO.File.ReadAllLines(order_path), Is.EqualTo(box [| "a"; "b" |]))

    [<Test>]
    member _.StorePreservingOrderMovesExistingIdsToEnd() : unit =
        let order_path = System.IO.Path.Combine(temp_dir, ".fslnorder")
        let order_file = OrderFile(order_path)
        order_file.StorePreservingOrder([ "a"; "b"; "c" ])
        order_file.StorePreservingOrder([ "a" ])
        order_file.Save()
        Assert.That(System.IO.File.ReadAllLines(order_path), Is.EqualTo(box [| "b"; "c"; "a" |]))

    [<Test>]
    member _.PlaceAfterInsertsAfterReference() : unit =
        let order_path = System.IO.Path.Combine(temp_dir, ".fslnorder")
        let order_file = OrderFile(order_path)
        order_file.StorePreservingOrder([ "a"; "b"; "c" ])
        order_file.PlaceAfter([ "a" ], "b")
        order_file.Save()
        Assert.That(System.IO.File.ReadAllLines(order_path), Is.EqualTo(box [| "b"; "c"; "a" |]))

    [<Test>]
    member _.SortPutsUnknownIdsFirstAndRecordsThem() : unit =
        let order_path = System.IO.Path.Combine(temp_dir, ".fslnorder")
        let order_file = OrderFile(order_path)
        order_file.StorePreservingOrder([ "c"; "a" ])
        let items = ResizeArray [ "a"; "b"; "c" ]
        order_file.Sort(items, id)
        Assert.That(List.ofSeq items, Is.EqualTo(box [ "b"; "c"; "a" ]))
        Assert.That(order_file.Contains("b"), Is.True)

    [<Test>]
    member _.SortWithAllIdsKnownLeavesFileUnchanged() : unit =
        let order_path = System.IO.Path.Combine(temp_dir, ".fslnorder")
        let order_file = OrderFile(order_path)
        order_file.StorePreservingOrder([ "b"; "a" ])
        order_file.Save()
        let items = ResizeArray [ "a"; "b" ]
        order_file.Sort(items, id)
        Assert.That(List.ofSeq items, Is.EqualTo(box [ "b"; "a" ]))
        Assert.That(System.IO.File.ReadAllLines(order_path), Is.EqualTo(box [| "b"; "a" |]))

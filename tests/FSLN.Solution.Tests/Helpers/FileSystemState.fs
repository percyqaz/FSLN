namespace FSLN.Solution.Tests

open System.IO
open System.Collections
open System.Collections.Generic
open System.Runtime.CompilerServices
open NUnit.Framework

type FileSystemState =
    private
        {
            Files: ResizeArray<string>
        }

    member this.WriteToDirectory(path: string) : unit =
        for file in this.Files do
            let is_folder = file.EndsWith("/")
            let absolute_path = Path.Combine(path, file.TrimEnd('/'))

            if is_folder then
                Directory.CreateDirectory(absolute_path) |> ignore
            else
                Directory.CreateDirectory(Path.GetDirectoryName(absolute_path)) |> ignore
                File.Create(absolute_path).Dispose()

    static member ReadFromDirectory(path: string) : FileSystemState =
        let files = ResizeArray<string>()
        let directories = HashSet<string>()

        for file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories) do
            let normalised_path = Path.GetRelativePath(path, file).Replace(@"\", @"/")

            let normalised_folder =
                Path.GetRelativePath(path, Path.GetDirectoryName(file)).Replace(@"\", @"/")

            files.Add(normalised_path)
            directories.Add(normalised_folder) |> ignore

        // Empty folders are added as their path plus a trailing slash

        for dir in Directory.EnumerateDirectories(path, "*", SearchOption.AllDirectories) do
            let normalised_path = Path.GetRelativePath(path, dir).Replace(@"\", @"/")

            if not(directories.Contains(normalised_path)) then
                files.Add(normalised_path + "/")

        files.Sort()

        { Files = files }

    [<Extension>]
    static member ToFileSystemState(state: FsprojState) : FileSystemState =
        { Files = ResizeArray(Seq.sort(Seq.append [ state.Name + ".fsproj" ] state.Files)) }

    [<Extension>]
    static member GetFileSystemState(path: string) : FileSystemState = FileSystemState.ReadFromDirectory(path)

    [<Extension>]
    static member AssertEqual(this: FileSystemState, other: FileSystemState) : unit =
        Assert.That(this, Is.EquivalentTo(other))

    interface IEnumerable<string> with
        override this.GetEnumerator() : IEnumerator<string> =
            this.Files.GetEnumerator() :> IEnumerator<string>

    interface IEnumerable with
        override this.GetEnumerator() : IEnumerator = this.Files.GetEnumerator()

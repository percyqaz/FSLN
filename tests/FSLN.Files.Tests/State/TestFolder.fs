namespace FSLN.Files.Tests

open System
open System.IO

module TestFolder =

    let create () : string =
        let path =
            Path.Combine(Path.GetTempPath(), "fsln-tests", Guid.NewGuid().ToString("N"))

        Directory.CreateDirectory(path).FullName

    let delete (path: string) : unit = Directory.Delete(path, true)

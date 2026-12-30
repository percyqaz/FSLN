namespace FSLN.Solution.Tests

open System

type IFileSystemStateBuilder =
    abstract member WithFile: string -> IFileSystemStateBuilder
    abstract member WithFolder: string * (IFileSystemStateBuilder -> 'T) -> IFileSystemStateBuilder

type FileSystemStateBuilder() =

    let files = ResizeArray<string>()

    let validate_name (name: string) : unit =
        if not(name |> String.forall(fun c -> Char.IsAsciiLetterOrDigit(c) || c = '.')) then
            failwithf "Invalid name '%s'" name

    let rec relative_builder (prefix: string) : IFileSystemStateBuilder =
        { new IFileSystemStateBuilder with
            override this.WithFile(name: string) : IFileSystemStateBuilder =
                validate_name(name)
                files.Add(prefix + name)
                this

            override this.WithFolder(name: string, f: IFileSystemStateBuilder -> 'T) : IFileSystemStateBuilder =
                validate_name(name)
                let inner = relative_builder(prefix + name + "/")
                let _ = f(inner)
                this
        }

    member this.WithFile(name: string) : FileSystemStateBuilder =
        validate_name(name)
        files.Add(name)
        this

    member this.WithFolder(name: string, f: IFileSystemStateBuilder -> 'T) : FileSystemStateBuilder =
        validate_name(name)
        let inner = relative_builder(name + "/")
        let _ = f(inner)
        this

    member this.Build() : FileSystemState = { Files = files }

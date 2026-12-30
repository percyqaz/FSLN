namespace FSLN.Solution.Tests

open System

type IFileBuilder =
    abstract member WithFile: string -> IFileBuilder
    abstract member WithFolder: string * (IFileBuilder -> 'T) -> IFileBuilder

type FsprojStateBuilder(name: string) =

    let files = ResizeArray<string>()

    let validate_name (name: string) : unit =
        if not(name |> String.forall(fun c -> Char.IsAsciiLetterOrDigit(c) || c = '.')) then
            failwithf "Invalid name '%s'" name

    do validate_name(name)

    let rec relative_builder (prefix: string) : IFileBuilder =
        { new IFileBuilder with
            override this.WithFile(name: string) : IFileBuilder =
                validate_name(name)
                files.Add(prefix + name)
                this

            override this.WithFolder(name: string, f: IFileBuilder -> 'T) : IFileBuilder =
                validate_name(name)
                let inner = relative_builder(prefix + name + "/")
                let _ = f(inner)
                this
        }

    member this.WithFile(name: string) : FsprojStateBuilder =
        validate_name(name)
        files.Add(name)
        this

    member this.WithFolder(name: string, f: IFileBuilder -> 'T) : FsprojStateBuilder =
        validate_name(name)
        let inner = relative_builder(name + "/")
        let _ = f(inner)
        this

    member this.Build() : FsprojState = { Name = name; Files = files }

    interface IFileBuilder with
        override this.WithFile(name: string) : IFileBuilder = this.WithFile(name)
        override this.WithFolder<'T>(name: string, f: IFileBuilder -> 'T) : IFileBuilder = this.WithFolder(name, f)

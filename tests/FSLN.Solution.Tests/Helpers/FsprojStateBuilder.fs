namespace FSLN.Solution.Tests

open System

type IFsprojStateBuilder =
    abstract member WithFile: string -> IFsprojStateBuilder
    abstract member WithFolder: string * (IFsprojStateBuilder -> 'T) -> IFsprojStateBuilder

type FsprojStateBuilder(name: string) =

    let files = ResizeArray<string>()

    let validate_name (name: string) : unit =
        if not(name |> String.forall(fun c -> Char.IsAsciiLetterOrDigit(c) || c = '.')) then
            failwithf "Invalid name '%s'" name

    do validate_name(name)

    let rec relative_builder (prefix: string) : IFsprojStateBuilder =
        { new IFsprojStateBuilder with
            override this.WithFile(name: string) : IFsprojStateBuilder =
                validate_name(name)
                files.Add(prefix + name)
                this

            override this.WithFolder(name: string, f: IFsprojStateBuilder -> 'T) : IFsprojStateBuilder =
                validate_name(name)
                let inner = relative_builder(prefix + name + "/")
                let _ = f(inner)
                this
        }

    member this.WithFile(name: string) : FsprojStateBuilder =
        validate_name(name)
        files.Add(name)
        this

    member this.WithFolder(name: string, f: IFsprojStateBuilder -> 'T) : FsprojStateBuilder =
        validate_name(name)
        let inner = relative_builder(name + "/")
        let _ = f(inner)
        this

    member this.Build() : FsprojState = { Name = name; Files = files }

    interface IFsprojStateBuilder with
        override this.WithFile(name: string) : IFsprojStateBuilder = this.WithFile(name)

        override this.WithFolder<'T>(name: string, f: IFsprojStateBuilder -> 'T) : IFsprojStateBuilder =
            this.WithFolder(name, f)

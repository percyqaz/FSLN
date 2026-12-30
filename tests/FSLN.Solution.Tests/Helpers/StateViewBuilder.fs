namespace FSLN.Solution.Tests

type IFileTreeBuilder =
    abstract member WithFile: string -> IFileTreeBuilder
    abstract member WithExpandedFolder: string * (IFileTreeBuilder -> 'T) -> IFileTreeBuilder
    abstract member WithCollapsedFolder: string -> IFileTreeBuilder
    abstract member Selected: unit -> IFileTreeBuilder

type StateViewBuilder(name: string) =

    let lines = ResizeArray<string>()
    let mutable selected = 0

    let mutable latest_project = 0

    do lines.Add("S " + name)

    let rec file_tree_builder (indent: string) : IFileTreeBuilder =
        let mutable latest_entry = 0

        { new IFileTreeBuilder with
            override this.WithFile(name: string) : IFileTreeBuilder =
                latest_entry <- lines.Count
                lines.Add(indent + "  " + name)
                this

            override this.WithExpandedFolder(name: string, f: IFileTreeBuilder -> 'T) : IFileTreeBuilder =
                latest_entry <- lines.Count
                lines.Add(indent + "v " + name + "/")
                let inner = file_tree_builder(indent + " ")
                let _ = f(inner)
                this

            override this.WithCollapsedFolder(name: string) : IFileTreeBuilder =
                latest_entry <- lines.Count
                lines.Add(indent + "> " + name + "/")
                this

            override this.Selected() : IFileTreeBuilder =
                if latest_entry = 0 then
                    failwith "Chain .Selected() after .WithFile, .WithExpandedFolder, or .WithCollapsedFolder"

                if selected <> 0 then
                    failwithf "Already selected: %s" lines.[selected]

                selected <- latest_project
                this
        }

    member this.WithCollapsedProject(name: string) : StateViewBuilder =
        latest_project <- lines.Count
        lines.Add("> " + name)
        this

    member this.WithExpandedProject(name: string, f: IFileTreeBuilder -> 'T) : StateViewBuilder =
        latest_project <- lines.Count
        lines.Add("v " + name)
        let inner = file_tree_builder(" ")
        let _ = f(inner)
        this

    member this.Selected() : StateViewBuilder =
        if latest_project = 0 then
            failwith "Chain .Selected() after .WithCollapsedProject or .WithExpandedProject"

        if selected <> 0 then
            failwithf "Already selected: %s" lines.[selected]

        selected <- latest_project
        this

    member this.Build() : StateView = { Lines = lines; Selected = selected }

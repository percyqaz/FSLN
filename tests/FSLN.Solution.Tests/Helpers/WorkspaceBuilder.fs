namespace FSLN.Solution.Tests

open System.IO
open FSLN.Solution

type WorkspaceBuilder(name: string) =

    let fs_projects = ResizeArray<FsprojState>()
    let virtual_projects = ResizeArray<string * FileSystemState>()

    member this.WithFsproj(name: string, f: FsprojStateBuilder -> 'T) : WorkspaceBuilder =
        let inner = FsprojStateBuilder(name)
        let _ = f(inner)
        let resulting_project = inner.Build()
        fs_projects.Add(resulting_project)
        this

    member this.WithVirtualProject(name: string, f: FileSystemStateBuilder -> 'T) : WorkspaceBuilder =
        let inner = FileSystemStateBuilder()
        let _ = f(inner)
        virtual_projects.Add(name, inner.Build())
        this

    member this.Build(path: string) : Workspace =
        let sln_file = Path.Combine(path, name + ".slnx")

        use fs = File.Create(sln_file)
        use sw = new StreamWriter(fs)
        sw.WriteLine("""<Solution>""")

        for proj in fs_projects do
            let _ = proj.WriteToDirectory(path + "/" + proj.Name)
            sw.WriteLine($"""  <Project Path="{proj.Name}/{proj.Name}.fsproj"/>""")

        sw.WriteLine("""</Solution>""")

        for name, files in virtual_projects do
            Directory.CreateDirectory(Path.Combine(path, ".fsln")) |> ignore
            File.WriteAllText(Path.Combine(path, ".fsln", name + ".fslnproj"), name)
            files.WriteToDirectory(Path.Combine(path, name))

        Workspace.CreateBasedOnSolution(sln_file)

    member this.Load(path: string) : State = State.Create(this.Build(path))

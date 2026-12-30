namespace FSLN.Solution.Tests

open System.IO
open FSLN.Solution

type WorkspaceBuilder(name: string) =

    let fs_projects = ResizeArray<FsprojState>()

    member this.WithFsproj(name: string, f: FsprojStateBuilder -> 'T) : WorkspaceBuilder =
        let inner = FsprojStateBuilder(name)
        let _ = f(inner)
        let resulting_project = inner.Build()
        fs_projects.Add(resulting_project)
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
        Workspace.CreateBasedOnSolution(sln_file)

    member this.Load(path: string) : State = State.Create(this.Build(path))

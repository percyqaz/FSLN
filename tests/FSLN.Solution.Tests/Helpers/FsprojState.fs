namespace FSLN.Solution.Tests

open System.Collections
open System.Collections.Generic
open System.IO
open NUnit.Framework

type FsprojState =
    private
        {
            Name: string
            Files: ResizeArray<string>
        }

    member this.WriteToDirectory(path: string) : FsprojState =
        for file in this.Files do
            let absolute_path = Path.Combine(path, file)
            Directory.CreateDirectory(Path.GetDirectoryName(absolute_path)) |> ignore
            File.Create(absolute_path).Dispose()

        use fs = File.Create(Path.Combine(path, this.Name + ".fsproj"))
        use sw = new StreamWriter(fs)
        sw.WriteLine("""<Project Sdk="Microsoft.Net.Sdk">""")
        sw.WriteLine("""  <PropertyGroup>""")
        sw.WriteLine("""    <TargetFramework>net10.0</TargetFramework>""")
        sw.WriteLine("""  </PropertyGroup>""")
        sw.WriteLine("""  <ItemGroup>""")

        for file in this.Files do
            let include_path = file.Replace(@"/", @"\")
            sw.WriteLine($"""  <Compile Include="{include_path}" />""")

        sw.WriteLine("""  </ItemGroup>""")
        sw.WriteLine("""</Project>""")

        this

    static member ReadFromDirectory(path: string) : FsprojState =
        let fsproj =
            let candidates = Directory.GetFiles(path, "*.fsproj")

            if candidates.Length <> 1 then
                failwithf "%i fsproj files found: %s" candidates.Length path

            candidates.[0]

        let name = Path.GetFileNameWithoutExtension(fsproj)
        let files = ResizeArray<string>()

        let prefix = "<Compile Include=\""
        let suffix = "\" />"

        for line in File.ReadAllLines(fsproj) do
            let trimmed = line.Trim()

            if trimmed.StartsWith(prefix) && trimmed.EndsWith(suffix) then
                let include_path =
                    trimmed.Substring(prefix.Length, trimmed.Length - suffix.Length - prefix.Length)

                files.Add(include_path.Replace(@"\", @"/"))
            elif trimmed.StartsWith("<Compile") then
                failwithf "Couldn't parse .fsproj source file line: %s" trimmed

        { Name = name; Files = files }

    member this.AssertEqual(other: FsprojState) : unit =
        Assert.That(this, Is.EqualTo<string>(other), "Actual fsproj contents differ from expected")
        Assert.That(this.Name, Is.EqualTo<string>(other.Name), "Actual fsproj name differs from expected")

    interface IEnumerable<string> with
        override this.GetEnumerator() : IEnumerator<string> =
            this.Files.GetEnumerator() :> IEnumerator<string>

    interface IEnumerable with
        override this.GetEnumerator() : IEnumerator = this.Files.GetEnumerator()

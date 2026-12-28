# FSLN

Is a terminal-based suite of tools (not quite a full IDE) that I use for development

It consists of:
- FSLN.Solution: A solution explorer that can manipulate F# (and C#) project files and their layout
- FSLN.Files: A file browser that can do typical file operations and searches
- FSLN.Controller: A terminal multiplexer/emulator that displays processes as panes
  The processes communicate with the controller to open other managed processes, etc, otherwise one could use tmux
  
### Original motivation
- Hardly any IDEs have good built-in support for reordering F# files or folders up or down  
- No IDE I've ever used has built-in support for reordering of C# projects, files, folders

File order matters in F# projects so I wanted a fast tool for reordering them (regular annoyance: manually editing .fsproj files)  
File order doesn't matter to C# programmers or IDEs but I like organising topologically as if I'm writing F#, to navigate the structure better

### Features
- Run in a folder, it detects a .sln or .slnx and opens all projects
- Search and Git integration for both solution and file browser
- Every action is a command e.g `:open` `:up` `:delete`
- Shell integration with ! prefix like vim e.g. `:!code $` opens selected file in vscode
- Extremely high configuration and vim-like bindings e.g. `h` is bound to `:left`
  
It it made specifically for me, your mileage may vary

I basically just live in this tool now for everything including:
- Opening projects/workspaces
- Managing my todo lists (tightly integrated with [Tedium](https://github.com/percyqaz/Tedium))
- All git actions
- Agent orchestration
- \<Enter\> drops me into files with JetBrains Rider for normal code writing, debugging, complicated git merges

### Installing

1. Clone the repo

2. Run `./update.sh` to install as a dotnet tool  
   Needs dotnet 10 installed and googling skills for when your dotnet tools are inevitably not found in your path

3. Run with `fsln`

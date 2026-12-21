# Tools
- Run `dotnet build` to build everything
- Run `dotnet test` to run all tests
- Run `defacto format` to auto-format all code before submitting for review

# Style
- Do not write XML-style comments describing functions or members. Comments of intent are never necessary, and comments in code may only be used in rare situations where it clarifies what something is doing because the code itself is unintuitive.
- F# local variables and non-member functions should be `snake_case`
- F# members should be PascalCase
- F# members must not **ever** use curried arguments and must have type annotations on arguments and return value
- F# tests should be public non-static members
- F# tests for a file named <File> should be in an object named <File>Tests
- Test folder structure should match the code folder structure, so tests for Folder/Feature under a project should be under Folder/FeatureTests in the test project
- Test helpers/setup code that don't correspond to a code file should not have Tests as a suffix in their name
- Test helpers/setup code that don't correspond to a code file should be placed to indicate the scope they are used in
  e.g. a helper used only by tests in the folder Example/Foo should be placed in that folder too
  e.g. a helper used by more both Example/Foo and Example/Bar should be placed in Example
  e.g. a helper used by more than one top level folder like should be placed in Helpers
- Other formatting, especially whitespace, only needs to compile as running the auto-format will resolve all other style issuess
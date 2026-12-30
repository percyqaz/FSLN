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
- F# tests for a file/type named <File> should be in an object named <File>Tests
- Test folder structure should match the code folder structure, so tests for Folder/Feature under a project should be under Folder/FeatureTests in the test project
- Test helpers/setup code that don't correspond to a code file should not have Tests as a suffix in their name
- Test helpers/setup code that don't correspond to a code file should be placed to indicate the scope they are used in
  e.g. a helper used only by tests in the folder Example/Foo should be placed in that folder too
  e.g. a helper used by more both Example/Foo and Example/Bar should be placed in Example
  e.g. a helper used by more than one top level folder like should be placed in Helpers
- Test naming convention is: <Name of method being tested>_<Expected result in present tense>[_When_<AdditionalConditions>]
  e.g. MyMethod_FormatsAllText()
  e.g. MyMethod_FormatsAllText_When_TextIsLowercase()
  If there are multiple conditions, use "When" first and then "And" for subsequent conditions
  e.g. NewFile_KeepsFileLast_When_ProjectIsVirtual_And_ProjectReloaded()
  If the expected result is obvious/given by the name of the method, expected result should just be "Works"
  e.g. FormatAllText_FormatsAllText() -> FormatAllText_Works()
  e.g. FormatAllText_FormatsAllText_When_TextIsLowercase() -> FormatAllText_Works_When_TextIsLowercase()
  If the method under test is a constructor of the type under test, use 'Constructor' as the method name
  e.g. Constructor_Works()
- FileTreeOperationsTests: Each test should follow the template of TestFramework_Example()
  They should be divided into arrange-act-assert sections, including the comments
  Arrange: build state using WorkspaceBuilder, expected fsproj structure using FsprojStateBuilder and expected view using StateViewBuilder
  Act: run extension methods on state, the last one is normally the method under test, one exception to this is .Reload() after the final call
  Assert: should simply be assert extension methods on state, like TestFramework_Example()
  If writing a test in this file can't be done using the existing framework, the framework should only be extended after discussion with a human in the loop so pause your work and ask
- Other formatting, especially whitespace, only needs to compile as running the auto-format will resolve all other style issues
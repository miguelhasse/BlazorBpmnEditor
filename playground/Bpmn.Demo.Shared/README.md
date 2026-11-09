# Bpmn.Demo.Shared

Non-packable, browser-compatible infrastructure used by both playground pairs.

Contains DMN document hosting, revision-aware workspace/save behavior, the decision catalog,
gallery document factories, extension/template configuration and shared localization resources.
No editor chrome, Fluent UI or server-only transports belong here.

Both clients call `AddDemoBpmnConfiguration()` to load the same Zeebe/Camunda schemas and
embedded element templates. Template sources remain in
`Bpmn.Demo.Client\wwwroot\templates`; this library embeds linked files, not a second copy.
Sample documents remain in `Bpmn.Demo\wwwroot\samples` and are linked by the Fluent host.
Playground props import the shared `TrimmerRoots.xml` into both WebAssembly clients and retain
constructor parameter names for reflection-based DMN icon and canvas interop contracts under full trimming.

Resource markers use `Bpmn.Demo.Shared.Resources`. Update translations from the repository root:

```powershell
dotnet build playground\Bpmn.Demo.Shared\Bpmn.Demo.Shared.csproj /t:UpdateXlf
```

# AGENTS.md

## Project
.NET library that adds a typed workflow registration & lifecycle model on top of Aspire.Hosting.
Package: Amiasea.Aspire.Workflow.Contract (net11.0).

See README.md only if you are actively developing within this repo and be selective about which files you ingest into context.

## Commands
- Restore: `dotnet restore`
- Build: `dotnet build`
- Test: `dotnet test`   (add path if you have a test project)
- Pack: `dotnet pack -c Release`

## Key concepts (do not break these)
- Workflows inherit from `WorkflowResource` / `WorkflowResource<TOptions>`.
- Registration goes through `WorkflowEngine.AddWorkflow` / `AddKeyedWorkflow`.
- `Configure()` is structural (no DI). `ConfigureResources` / `AttachServices` run later with real IServiceProvider.
- Resource names must be unique; set `WorkflowOptions.Name` if the default kebab-case collides.
- Prefer constructor injection of other workflows or registered contexts; circular dependencies are detected and throw.

## Code style
- C# modern features, nullable enabled, ImplicitUsings.
- Follow existing patterns in WorkflowEngine / WorkflowResource.

## Boundaries
- Do not change the public surface of WorkflowEngine / WorkflowResource without discussion.
- Do not add new package references without reason.
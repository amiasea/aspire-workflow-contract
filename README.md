# Amiasea.Aspire.Workflow.Contract

A typed workflow registration and lifecycle model for [.NET Aspire](https://learn.microsoft.com/dotnet/aspire/).

This library lets you model complex, multi-step orchestration units (workflows) as first-class Aspire resources. Workflows can depend on each other, expose Start/Stop commands in the Aspire dashboard, accept interactive inputs, and participate in the normal resource graph (wait-for, parent relationships, state tracking).

**Package:** `Amiasea.Aspire.Workflow.Contract`  
**Target framework:** `net11.0`  
**License:** MIT  
**Repository:** https://github.com/amiasea/aspire-workflow-contract

---

## Why this exists

Aspire already gives you excellent building blocks for containers, projects, and resources. What it does not give you out of the box is a clean way to:

- Group related resources into higher-level, reusable “workflows”
- Declare explicit dependencies between those workflows
- Control when a workflow starts (auto-start vs on-demand)
- Surface Start/Stop actions (with optional interactive parameters) in the dashboard
- Keep structural configuration separate from DI-dependent configuration

This contract fills that gap with a small, opinionated engine.

---

## Core concepts

| Type | Role |
|------|------|
| `WorkflowEngine` | Central registrar. Owns the dependency graph and drives initialization. |
| `WorkflowResource` / `WorkflowResource<TOptions>` | Abstract base for your workflows. Becomes an Aspire resource. |
| `WorkflowOptions` | Per-workflow settings (name, display name, auto-start, hidden, interactive). |
| `WorkflowRegistrationBuilder` | Fluent API returned by `AddWorkflow` / `AddKeyedWorkflow` for declaring dependencies and children. |
| `CapabilityCatalog` | Optional helper that discovers capability projects (API / Client / UI / Worker / Migration / Seed) from solution files or a lock file. |

### Lifecycle

1. **Registration** – You call `engine.AddWorkflow<T>(…)` (or the keyed variant).
2. **Instantiation** – `engine.Initialize(services)` walks the dependency graph, creates instances in topological order, and detects cycles.
3. **Structural configuration** – Each workflow’s `Configure()` method runs (no DI available yet).
4. **DI attachment** – After the application is built, `ConfigureResources(IServiceProvider)` is called so you can resolve services, loggers, options, etc.
5. **Start / Stop** – Workflows that have `AutoStart = true` start automatically after resources are created. Others are started on demand via dashboard commands or code.

---

## Quick start

### 1. Add the package

```bash
dotnet add package Amiasea.Aspire.Workflow.Contract(or reference the project directly while developing)2. Create a workflowC#public sealed class DatabaseWorkflow : WorkflowResource
{
    public override void Configure()
    {
        // Structural setup only – no IServiceProvider yet.
        // You can still add child resources, set annotations, etc.
    }

    protected override void ConfigureResources(IServiceProvider services)
    {
        // Safe place to resolve ILogger, IOptions, CapabilityCatalog, etc.
        var logger = services.GetRequiredService<ILogger<DatabaseWorkflow>>();
        logger.LogInformation("Database workflow resources configured");
    }

    // Optional: override StartAsync / StopAsync for custom logic
}3. Register it in your AppHostC#var builder = DistributedApplication.CreateBuilder(args);

var engine = new WorkflowEngine(builder);

// Optional: register shared contexts that workflows can take via constructor
engine.RegisterContext(someSharedObject);

engine.AddWorkflow<DatabaseWorkflow>(opts =>
{
    opts.DisplayName = "Database";
    opts.AutoStart = true;
});

engine.AddWorkflow<ApiWorkflow>(opts =>
{
    opts.DisplayName = "API";
    opts.AutoStart = true;
})
.WaitForWorkflow<DatabaseWorkflow>();   // explicit dependency

engine.Initialize(builder.Services);

builder.Build().Run();4. Keyed workflowsWhen you need multiple instances of the same workflow type:C#engine.AddKeyedWorkflow<TenantWorkflow>("tenant-a", opts =>
{
    opts.DisplayName = "Tenant A";
});

engine.AddKeyedWorkflow<TenantWorkflow>("tenant-b", opts =>
{
    opts.DisplayName = "Tenant B";
});Constructor parameters can be marked with [FromKeyedServices("tenant-a")] and the engine will resolve the matching keyed workflow.WorkflowOptions


































PropertyDefaultDescriptionNamederived from type name (kebab-case)Aspire resource name. Must be unique.DisplayNametype name (or type + key)Shown in the dashboard.IsHiddenfalseHides the resource from the dashboard.AutoStartfalseIf true, the workflow starts automatically after resources are created.IsInteractivetrueIf true, Start/Stop commands are registered.Declaring relationshipsC#engine.AddWorkflow<ApiWorkflow>(…)
    .WaitForWorkflow<DatabaseWorkflow>()           // this workflow waits for DatabaseWorkflow
    .WithChildWorkflow<MigrationWorkflow>();       // MigrationWorkflow becomes a child (parent relationship)
WaitForWorkflow adds an explicit dependency that participates in topological ordering and cycle detection.
WithChildWorkflow establishes a parent/child relationship in the Aspire resource graph (useful for grouping in the dashboard).
Interactive Start / Stop commandsWhen IsInteractive = true (the default), the base class registers Start and Stop commands.You can customize them with strongly-typed inputs:C#protected override void RegisterCommands()
{
    RegisterStartCommand<MyStartInput, MyStartOutput>(
        displayName: "Start with options",
        handler: async (input, ct) =>
        {
            // use input.Foo, input.Bar …
            return new MyStartOutput { … };
        },
        defaultInput: () => new MyStartInput { Foo = "default" });
}The engine automatically maps public properties of the input type to Aspire interaction inputs (text, number, boolean, choice for enums) using kebab-case argument names.CapabilityCatalog (optional)CapabilityCatalog discovers projects that belong to different capability roles from either:
One or more .slnx solution files (CapabilitySourceKind.SolutionFile), or
A JSON lock file (CapabilitySourceKind.LockFile).
Configuration (via IOptions<CapabilityCatalogOptions>):JSON{
  "Amiasea:Capabilities": {
    "SourceKind": "SolutionFile",
    "FilePath": "path/to/capabilities.slnx",
    "CapabilityFilterPattern": "^(Billing|identity)$"
  }
}The catalog exposes ready-to-use lists:
ApiReferences, ClientReferences, UiReferences, WorkerReferences, MigrationReferences, SeedReferences
Convenience semicolon-joined strings (ApiReferenceList, etc.)
ClientProjectDirectoriesByCapability for host-side paths
Typical use is inside ConfigureResources when you need to mount or reference capability projects inside containers.Helper extensionsC#// Bind a NuGet.Config into a container at the conventional path
container.WithNuGetConfig("/path/on/host/NuGet.Config");Project layoutTextsrc/
└── Amiasea.Aspire.Workflow.Contract/
    ├── Amiasea.Aspire.Workflow.Contract.csproj
    ├── WorkflowEngine.cs
    ├── WorkflowResource.cs
    ├── WorkflowOptions.cs
    ├── WorkflowRegistration.cs
    ├── WorkflowRegistrationBuilder.cs
    ├── WorkflowInitializationScope.cs
    ├── WorkflowCommandMapper.cs
    ├── CapabilityCatalog.cs
    ├── CapabilityCatalogOptions.cs
    ├── CapabilitySourceKind.cs
    ├── StringNamingExtensions.cs
    └── NugetContainerExtensions.csBuilding & packingBashdotnet restore
dotnet build
dotnet pack -c ReleaseDesign notes & constraints
Workflow constructors must have at most one public constructor.
Constructor parameters are resolved from:
Explicitly registered contexts (RegisterContext<T>)
Other registered workflows (keyed or unkeyed)
Default parameter values

Circular dependencies are detected and throw at initialization time.
Resource names must be unique across the whole engine; set WorkflowOptions.Name when the default kebab-case name would collide.
Configure() runs before any DI container exists — keep it purely structural.
ConfigureResources(IServiceProvider) is the place for anything that needs services.
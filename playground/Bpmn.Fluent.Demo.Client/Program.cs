using Bpmn.Demo.Shared;
using Hasseware.AspNetCore.Components.Bpmn.FeelSharp;
using Hasseware.AspNetCore.Components.Bpmn.Simulation;
using Hasseware.AspNetCore.Components.Bpmn.Storage;
using Hasseware.AspNetCore.Components.Bpmn.WebMcp;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.FeelSharp;
using Hasseware.FluentUI.AspNetCore.Components.Dmn;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.FluentUI.AspNetCore.Components;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddFluentUIComponents();
builder.Services.AddFluentBpmnDecisionIntegration();
builder.Services.AddFluentDmnEditor();
builder.Services.AddFluentBpmnEditor().AddFluentBpmnFeelSharpEditor(options =>
{
    options.ExpandedEditor = true;
    options.SignatureHelp = true;
    options.Snippets = true;
    options.LocalVariables = true;
    options.RankCompletions = true;
    options.DiagnosticsDelay = TimeSpan.FromMilliseconds(200);
    options.DeferInitialDiagnostics = true;
});
builder.Services.AddBpmnFeelSharpEvaluation();

// Offers an open editor to browser agents through WebMCP, read-only, where the browser has it.
builder.Services.AddBpmnWebMcp();

// Simulation mode: each editor that renders a simulation panel gets its own headless engine session.
builder.Services.AddBpmnSimulation();

// Documents load and save through the document store, and editors hear about writes by anyone else.
// In memory here; a real host registers its own store (blob, database, file share) the same way.
builder.Services.AddBpmnInMemoryDocumentStore().AddBpmnDocumentChanges();
builder.Services.AddDemoBpmnConfiguration();

// The demo fetches its .bpmn fixtures from the host's wwwroot.
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

await builder.Build().RunAsync();

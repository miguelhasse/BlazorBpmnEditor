using Hasseware.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn;
using Hasseware.FluentUI.AspNetCore.Components.Bpmn.Dmn.Browser.Host;
using Microsoft.FluentUI.AspNetCore.Components;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
builder.Services.AddFluentUIComponents();
builder.Services.AddFluentBpmnEditor(options => options.UseDecisionProfile(new ZeebeDecisionBindingAdapter()));
builder.Services.AddFluentBpmnDecisionIntegration();
builder.Services.AddSingleton<DecisionHost>();
builder.Services.AddSingleton<IBpmnDecisionCatalog>(services => services.GetRequiredService<DecisionHost>());
builder.Services.AddSingleton<IBpmnDecisionResolver>(services => services.GetRequiredService<DecisionHost>());
builder.Services.AddSingleton<IBpmnDecisionNavigator>(services => services.GetRequiredService<DecisionHost>());

var app = builder.Build();
app.UseAntiforgery();
app.MapStaticAssets();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();
app.Run();

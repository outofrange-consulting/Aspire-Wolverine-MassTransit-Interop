using PocWolverine.Dashboard.Components;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddHttpClient("wolverine-host", client =>
    client.BaseAddress = new Uri("https+http://wolverine-host"))
    .AddServiceDiscovery()
    .AddStandardResilienceHandler();

builder.Services.AddHttpClient("masstransit-host", client =>
    client.BaseAddress = new Uri("https+http://masstransit-host"))
    .AddServiceDiscovery()
    .AddStandardResilienceHandler();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapDefaultEndpoints();
app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

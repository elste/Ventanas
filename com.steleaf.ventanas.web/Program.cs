using System;
using System.Linq;
using com.steleaf.ventanas.web;
using com.steleaf.ventanas.web.Models;
using System.Text.Json.Serialization; // Add for source generation context

WebApplicationBuilder builder = WebApplication.CreateSlimBuilder(args);

// Use System.Text.Json source generation for AOT and trimming safety.
// 1. Create a JsonSerializerContext for your models (see VentanasJsonContext.cs).
// 2. Use it as the TypeInfoResolver.

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolver = VentanasJsonContext.Default;
});

// --- URL / port handling ---
// Priority:
// 1) explicit --urls=<url(s)>
// 2) explicit --port=<port>
// 3) environment variable PORT
// 4) environment variable ASPNETCORE_URLS (left to host defaults)
string? urlsArg = args.FirstOrDefault(a => a.StartsWith("--urls=", StringComparison.OrdinalIgnoreCase));
if (!string.IsNullOrEmpty(urlsArg))
{
    var urls = urlsArg.Substring("--urls=".Length);
    builder.WebHost.UseUrls(urls);
}
else
{
    string? portArg = args.FirstOrDefault(a => a.StartsWith("--port=", StringComparison.OrdinalIgnoreCase));
    if (!string.IsNullOrEmpty(portArg))
    {
        if (int.TryParse(portArg.Substring("--port=".Length), out int p))
        {
            builder.WebHost.UseUrls($"http://*:{p}");
        }
    }
    else
    {
        var envPort = Environment.GetEnvironmentVariable("PORT");
        if (!string.IsNullOrEmpty(envPort) && int.TryParse(envPort, out int ep))
        {
            builder.WebHost.UseUrls($"http://*:{ep}");
        }
        // else leave host defaults or ASPNETCORE_URLS env var to be honored automatically
    }
}
// ----------------------------

WebApplication app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/windows", () =>
{
    List<WindowInfo> windows = WindowManager.GetOpenWindows(onlyUserApplications: true).ToList();
    return Results.Ok(windows);
});

app.MapPost("/focus/{handle}", (long handle) =>
{
    bool ok = WindowManager.FocusWindow(handle);
    return ok ? Results.Ok() : Results.NotFound();
});

// New endpoint: move to specific monitor
app.MapPost("/move-to-monitor/{handle}/{monitorIndex}", (long handle, int monitorIndex) =>
{
    IntPtr h = new(handle);
    if (h == IntPtr.Zero) return Results.NotFound();

    bool ok = WindowManager.MoveWindowToMonitor(h, monitorIndex);
    return ok ? Results.Ok() : Results.NotFound();

});

// New endpoint: return monitor count
app.MapGet("/monitor-count", () =>
{
    int c = WindowManager.GetMonitorCount();
    return Results.Ok(c);
});

app.Run();







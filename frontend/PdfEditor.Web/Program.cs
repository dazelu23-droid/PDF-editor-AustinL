using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PdfEditor.UI.Pages;
using PdfEditor.UI.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.RootComponents.Add<Home>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Matches the backend's /api/documents route group. Kept as a plain constant
// since this is a single-target SPA, same as the previous frontend/src/api.ts.
builder.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri("http://localhost:5080/api/documents/") });
builder.Services.AddScoped<ApiClient>();

await builder.Build().RunAsync();

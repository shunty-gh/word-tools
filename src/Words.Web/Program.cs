using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Words.Core;
using Words.Web;
using Words.Web.Search;
using Words.Web.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// The composition root, as in the CLI and the app: the engine never decides where its
// entries come from.
builder.Services.AddSingleton(EmbeddedLexicon.Source);
builder.Services.AddSingleton<IBrowserStorage, LocalStorage>();
builder.Services.AddSingleton<StoredPersonalWords>();
builder.Services.AddSingleton<IPersonalWordStore>(services => services.GetRequiredService<StoredPersonalWords>());
builder.Services.AddSingleton<LookupSettings>();
builder.Services.AddSingleton<BrowserModule>();
builder.Services.AddSingleton<IBrowserPacing>(services => services.GetRequiredService<BrowserModule>());
builder.Services.AddSingleton<LexiconService>();

// One for the life of the tab, so going to About and back keeps the query and its answers.
builder.Services.AddSingleton<SearchSession>();

await builder.Build().RunAsync();

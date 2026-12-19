using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Words.Web.Services;

// The rule guards against a server-side circuit dropping mid-call. Here the script and this
// code are the same page, so the only failure is the module not loading, which callers see.
#pragma warning disable BL0016

/// <summary>The few things the browser only offers to script.</summary>
public sealed class BrowserModule(IJSRuntime js) : IBrowserPacing
{
    private readonly Lazy<Task<IJSObjectReference>> _module =
        new(() => js.InvokeAsync<IJSObjectReference>("import", "./js/browser.js").AsTask());

    public async Task PaintAsync() => await (await _module.Value).InvokeVoidAsync("painted");

    public async Task YieldAsync() => await (await _module.Value).InvokeVoidAsync("yielded");

    /// <summary>Adds a line to a <c>localStorage</c> item.</summary>
    public async Task AppendLineAsync(string key, string line) =>
        await (await _module.Value).InvokeVoidAsync("appendLine", key, line);

    public async Task OpenDialogAsync(ElementReference dialog) =>
        await (await _module.Value).InvokeVoidAsync("openDialog", dialog);

    public async Task CloseDialogAsync(ElementReference dialog) =>
        await (await _module.Value).InvokeVoidAsync("closeDialog", dialog);
}

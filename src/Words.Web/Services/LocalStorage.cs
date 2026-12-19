using Microsoft.JSInterop;

namespace Words.Web.Services;

/// <summary>The browser's <c>localStorage</c>.</summary>
public sealed class LocalStorage(IJSRuntime js, BrowserModule browser) : IBrowserStorage
{
    private readonly IJSInProcessRuntime _js = (IJSInProcessRuntime)js;

    public string? Read(string key)
    {
        try
        {
            return _js.Invoke<string?>("localStorage.getItem", key);
        }
        catch (JSException error)
        {
            throw new StorageException("The browser's storage could not be read.", error);
        }
    }

    public void Write(string key, string value)
    {
        try
        {
            _js.InvokeVoid("localStorage.setItem", key, value);
        }
        catch (JSException error)
        {
            throw new StorageException("The browser's storage could not be written.", error);
        }
    }

    public async Task AppendLineAsync(string key, string line)
    {
        try
        {
            await browser.AppendLineAsync(key, line);
        }
        catch (JSException error)
        {
            throw new StorageException("The browser's storage could not be written.", error);
        }
    }
}

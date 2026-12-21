using Microsoft.JSInterop;
using Soenneker.Blazor.Extensions.IJSObjectReferences;
using System.Threading.Tasks;
using Soenneker.Asyncs.Initializers;
using Soenneker.Blazor.Turnstile.Abstract;
using Soenneker.Blazor.Turnstile.Options;
using Soenneker.Blazor.Utils.ModuleImport.Abstract;
using Soenneker.Blazor.Utils.ResourceLoader.Abstract;
using Soenneker.Extensions.CancellationTokens;
using Soenneker.Utils.CancellationScopes;
using Soenneker.Utils.Json;
using System.Threading;

namespace Soenneker.Blazor.Turnstile;

/// <inheritdoc cref="ITurnstileInterop"/>
public sealed class TurnstileInterop : ITurnstileInterop
{


    private static readonly string?[] _callbackSettings = new string?[8];

    private static string SerializeCallbacks(InternalTurnstileOptions options)
    {
        if (options?.CallbackEventEnabled is not bool callback || options.OnErrorEventEnabled is not bool error ||
            options.OnExpiredEventEnabled is not bool expired)
            return JsonUtil.Serialize(options, LibraryJsonContext.Default.InternalTurnstileOptions)!;

        int index = (callback ? 1 : 0) | (error ? 2 : 0) | (expired ? 4 : 0);
        return _callbackSettings[index] ??= JsonUtil.Serialize(new InternalTurnstileOptions
        {
            CallbackEventEnabled = callback,
            OnErrorEventEnabled = error,
            OnExpiredEventEnabled = expired
        }, LibraryJsonContext.Default.InternalTurnstileOptions)!;
    }

    private readonly IResourceLoader _resourceLoader;
    private readonly IModuleImportUtil _moduleImportUtil;

    private readonly AsyncInitializer _scriptInitializer;

    private const string _wrapperModulePath = "./_content/Soenneker.Blazor.Turnstile/js/turnstileinterop.min.js";

    private readonly CancellationScope _cancellationScope = new();

    public TurnstileInterop(IResourceLoader resourceLoader, IModuleImportUtil moduleImportUtil)
    {
        _resourceLoader = resourceLoader;
        _moduleImportUtil = moduleImportUtil;
        _scriptInitializer = new AsyncInitializer(InitializeScript);
    }

    private async ValueTask InitializeScript(CancellationToken token)
    {
        await _resourceLoader.LoadScriptAndWaitForVariable("https://challenges.cloudflare.com/turnstile/v0/api.js?render=explicit", "turnstile",
            cancellationToken: token);
        _ = await _moduleImportUtil.GetContentModuleReference(_wrapperModulePath, token);
    }

    public async ValueTask Initialize(CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
            await _scriptInitializer.Init(linked);
    }

    public async ValueTask<string> Create(DotNetObjectReference<Turnstile> dotnetObj, string elementId, TurnstileOptions options,
        InternalTurnstileOptions internalOptions, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            await _scriptInitializer.Init(linked);

            string optionsJson = JsonUtil.Serialize(options, LibraryJsonContext.Default.TurnstileOptions)!;
            string internalOptionsJson = SerializeCallbacks(internalOptions);

            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_wrapperModulePath, linked);
            return await module.InvokeWithContextAsync<string>("create", linked, elementId, optionsJson, internalOptionsJson, dotnetObj);
        }
    }

    public async ValueTask CreateObserver(string elementId, string widgetId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_wrapperModulePath, linked);
            await module.InvokeVoidWithContextAsync("createObserver", linked, elementId, widgetId);
        }
    }

    public async ValueTask Reset(string widgetId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_wrapperModulePath, linked);
            await module.InvokeVoidWithContextAsync("reset", linked, widgetId);
        }
    }

    public async ValueTask Remove(string widgetId, CancellationToken cancellationToken = default)
    {
        CancellationToken linked = _cancellationScope.CancellationToken.Link(cancellationToken, out CancellationTokenSource? source);

        using (source)
        {
            IJSObjectReference module = await _moduleImportUtil.GetContentModuleReference(_wrapperModulePath, linked);
            await module.InvokeVoidWithContextAsync("remove", linked, widgetId);
        }
    }

    /// <summary>
    /// Asynchronously releases resources used by the current instance.
    /// </summary>
    /// <returns>A task that represents the asynchronous operation.</returns>
    public async ValueTask DisposeAsync()
    {
        await _moduleImportUtil.DisposeContentModule(_wrapperModulePath);

        await _scriptInitializer.DisposeAsync();
        await _cancellationScope.DisposeAsync();
    }
}
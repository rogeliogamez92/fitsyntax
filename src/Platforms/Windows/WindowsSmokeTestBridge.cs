#if WINDOWS && DEBUG
using System.IO.Pipes;
using System.Reflection;
using System.Text;
using System.Text.Json;
using FitSyntax.Services;

namespace FitSyntax.WinUI;

/// <summary>
/// Local Named Pipe bridge (Windows DEBUG only) enabling background smoke tests
/// without moving the mouse cursor or stealing window focus.
/// </summary>
internal static class WindowsSmokeTestBridge
{
    public const string PipeName = "FitSyntaxSmokePipe";
    private static int _started;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static void Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
            return;

        if (Microsoft.UI.Xaml.Application.Current is { } winApp)
        {
            winApp.UnhandledException += (_, e) =>
            {
                try
                {
                    var path = Path.Combine(Path.GetTempPath(), "fitsyntax-crash.log");
                    File.WriteAllText(path, $"{DateTime.Now:O}\n{e.Message}\n{e.Exception}\n");
                }
                catch { }
            };
        }

        _ = Task.Run(ListenLoopAsync);
    }

    private static async Task ListenLoopAsync()
    {
        while (true)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    PipeName,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

                await server.WaitForConnectionAsync().ConfigureAwait(false);

                using var reader = new StreamReader(server, Encoding.UTF8, leaveOpen: true);
                using var writer = new StreamWriter(server, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(line))
                {
                    var response = await HandleRequestAsync(line).ConfigureAwait(false);
                    await writer.WriteLineAsync(response).ConfigureAwait(false);
                }
            }
            catch
            {
                await Task.Delay(200).ConfigureAwait(false);
            }
        }
    }

    private static async Task<string> HandleRequestAsync(string json)
    {
        try
        {
            var req = JsonSerializer.Deserialize<BridgeRequest>(json, JsonOptions);
            if (req is null || string.IsNullOrWhiteSpace(req.Cmd))
                return SerializeError("Missing 'cmd'.");

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null)
                return SerializeError("Application dispatcher unavailable.");

            return await dispatcher.DispatchAsync(() => ExecuteOnUiThreadAsync(req)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return SerializeError(ex.Message);
        }
    }

    private static async Task<string> ExecuteOnUiThreadAsync(BridgeRequest req)
    {
        var shell = Shell.Current;
        var page = shell?.CurrentPage;
        var route = shell?.CurrentState?.Location?.OriginalString ?? string.Empty;

        switch ((req.Cmd ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "ping":
            case "state":
                var store = IPlatformApplication.Current?.Services.GetService<IWorkoutStore>();
                return JsonSerializer.Serialize(new
                {
                    ok = true,
                    route,
                    page = page?.GetType().Name ?? string.Empty,
                    title = page?.Title ?? string.Empty,
                    activeRoutine = store?.ActiveRoutineTitle ?? string.Empty,
                    activeExercises = store?.ActiveExercises.Count ?? 0,
                    historyCount = store?.HistoryItems.Count ?? 0,
                    libraryRoutines = store?.LibraryRoutines.Count ?? 0,
                    libraryExercises = store?.LibraryExercises.Count ?? 0
                });

            case "nav":
                if (shell is null)
                    return SerializeError("Shell.Current is null.");
                if (string.IsNullOrWhiteSpace(req.Route))
                    return SerializeError("Missing 'route'.");
                await shell.GoToAsync(req.Route);
                await Task.Delay(180);
                return JsonSerializer.Serialize(new
                {
                    ok = true,
                    route = shell.CurrentState?.Location?.OriginalString ?? string.Empty,
                    page = shell.CurrentPage?.GetType().Name ?? string.Empty
                });

            case "tree":
                if (page is null)
                    return SerializeError("CurrentPage is null.");
                var items = CollectVisibleElements(page);
                return JsonSerializer.Serialize(new
                {
                    ok = true,
                    route,
                    page = page.GetType().Name,
                    elements = items.Select(i => new
                    {
                        type = i.Element.GetType().Name,
                        text = i.Text,
                        tappable = i.Tappable,
                        editable = i.Element is Entry
                    })
                });

            case "tap":
                if (page is null)
                    return SerializeError("CurrentPage is null.");
                if (string.IsNullOrWhiteSpace(req.Text))
                    return SerializeError("Missing 'text'.");
                return await TapByTextAsync(page, req.Text, req.Index ?? 0, req.Exact ?? false);

            case "type":
                if (page is null)
                    return SerializeError("CurrentPage is null.");
                return TypeIntoEntry(page, req.Text ?? string.Empty, req.Placeholder);

            case "scroll":
                if (page is null)
                    return SerializeError("CurrentPage is null.");
                return await ScrollPageAsync(page, req.Y ?? 300);

            default:
                return SerializeError($"Unknown command '{req.Cmd}'.");
        }
    }

    private static async Task<string> TapByTextAsync(Page page, string text, int index, bool exactOnly)
    {
        var candidates = CollectVisibleElements(page)
            .Where(c => c.Tappable && !string.IsNullOrWhiteSpace(c.Text))
            .ToList();

        var exact = candidates
            .Where(c => c.Text.Trim().Equals(text.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();

        var matches = (exactOnly || exact.Count > 0)
            ? exact
            : candidates.Where(c => c.Text.Contains(text, StringComparison.OrdinalIgnoreCase)).ToList();

        if (matches.Count == 0)
            return SerializeError($"No visible tappable element matching '{text}'.");

        if (index < 0 || index >= matches.Count)
            return SerializeError($"Index {index} out of range (found {matches.Count} matches for '{text}').");

        var target = matches[index];
        var invoked = InvokeElement(target.TapTarget ?? target.Element);
        if (!invoked)
            return SerializeError($"Found '{target.Text}' ({target.Element.GetType().Name}) but could not invoke it.");

        await Task.Delay(220);
        return JsonSerializer.Serialize(new
        {
            ok = true,
            tapped = target.Text,
            type = (target.TapTarget ?? target.Element).GetType().Name,
            route = Shell.Current?.CurrentState?.Location?.OriginalString ?? string.Empty,
            page = Shell.Current?.CurrentPage?.GetType().Name ?? string.Empty
        });
    }

    private static string TypeIntoEntry(Page page, string text, string? placeholder)
    {
        var entries = CollectVisibleElements(page)
            .Select(c => c.Element)
            .OfType<Entry>()
            .ToList();

        Entry? target = null;
        if (!string.IsNullOrWhiteSpace(placeholder))
        {
            target = entries.FirstOrDefault(e =>
                !string.IsNullOrWhiteSpace(e.Placeholder) &&
                e.Placeholder.Contains(placeholder, StringComparison.OrdinalIgnoreCase));
        }

        target ??= entries.FirstOrDefault();
        if (target is null)
            return SerializeError("No visible Entry found on current page.");

        target.Text = text;
        return JsonSerializer.Serialize(new
        {
            ok = true,
            placeholder = target.Placeholder ?? string.Empty,
            text = target.Text ?? string.Empty
        });
    }

    private static async Task<string> ScrollPageAsync(Page page, double y)
    {
        var scrollView = FindFirstVisible<ScrollView>(page);
        if (scrollView is null)
            return SerializeError("No visible ScrollView found on current page.");

        await scrollView.ScrollToAsync(0, Math.Max(0, y), animated: false);
        return JsonSerializer.Serialize(new { ok = true, scrollY = scrollView.ScrollY });
    }

    private static bool InvokeElement(Element element)
    {
        if (element is Button btn)
        {
            ((IButtonController)btn).SendClicked();
            return true;
        }

        if (element is View view)
        {
            var tap = view.GestureRecognizers.OfType<TapGestureRecognizer>().FirstOrDefault();
            if (tap is not null)
            {
                if (tap.Command is not null && tap.Command.CanExecute(tap.CommandParameter))
                {
                    tap.Command.Execute(tap.CommandParameter);
                    return true;
                }

                // Invoke TapGestureRecognizer.SendTapped for event-based handlers (e.g. Windows bottom tab bar, AppHeaderBar menu)
                var sendTapped = typeof(TapGestureRecognizer)
                    .GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(m => m.Name == "SendTapped" && m.GetParameters().Length is >= 1 and <= 2);
                if (sendTapped is not null)
                {
                    var paramCount = sendTapped.GetParameters().Length;
                    var args = paramCount == 1 ? new object?[] { view } : new object?[] { view, null };
                    sendTapped.Invoke(tap, args);
                    return true;
                }
            }
        }

        return false;
    }

    private static List<VisualNodeInfo> CollectVisibleElements(IVisualTreeElement root)
    {
        var list = new List<VisualNodeInfo>();
        Walk(root, null, list);
        return list;
    }

    private static void Walk(IVisualTreeElement node, View? nearestTappableAncestor, List<VisualNodeInfo> list)
    {
        if (node is VisualElement ve && (!ve.IsVisible || ve.Opacity <= 0.01))
            return;

        View? currentTappable = nearestTappableAncestor;
        if (node is View v && v.GestureRecognizers.OfType<TapGestureRecognizer>().Any())
            currentTappable = v;

        if (node is Button btn)
        {
            list.Add(new VisualNodeInfo(btn, btn.Text ?? string.Empty, true, btn));
            return;
        }

        if (node is Entry entry)
        {
            list.Add(new VisualNodeInfo(entry, entry.Placeholder ?? entry.Text ?? string.Empty, false, null));
            return;
        }

        if (node is Label lbl && !string.IsNullOrWhiteSpace(lbl.Text))
        {
            // Skip single-char private-use icon glyphs unless they have no other label
            var isPrivateUseOnly = lbl.Text.Length == 1 && lbl.Text[0] >= '\uE000' && lbl.Text[0] <= '\uF8FF';
            if (!isPrivateUseOnly)
            {
                list.Add(new VisualNodeInfo(lbl, lbl.Text, currentTappable is not null, currentTappable));
            }
        }

        foreach (var child in node.GetVisualChildren())
        {
            Walk(child, currentTappable, list);
        }
    }

    private static T? FindFirstVisible<T>(IVisualTreeElement node) where T : VisualElement
    {
        if (node is VisualElement ve && !ve.IsVisible)
            return null;
        if (node is T match)
            return match;
        foreach (var child in node.GetVisualChildren())
        {
            var found = FindFirstVisible<T>(child);
            if (found is not null)
                return found;
        }
        return null;
    }

    private static string SerializeError(string message) =>
        JsonSerializer.Serialize(new { ok = false, error = message });

    private sealed record VisualNodeInfo(Element Element, string Text, bool Tappable, Element? TapTarget);

    private sealed class BridgeRequest
    {
        public string? Cmd { get; set; }
        public string? Route { get; set; }
        public string? Text { get; set; }
        public string? Placeholder { get; set; }
        public int? Index { get; set; }
        public bool? Exact { get; set; }
        public double? Y { get; set; }
    }
}
#endif

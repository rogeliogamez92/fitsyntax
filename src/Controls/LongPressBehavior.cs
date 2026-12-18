using System.Windows.Input;

namespace FitSyntax.Controls;

public class LongPressBehavior : Behavior<View>
{
    public static readonly BindableProperty CommandProperty =
        BindableProperty.Create(nameof(Command), typeof(ICommand), typeof(LongPressBehavior));

    public static readonly BindableProperty CommandParameterProperty =
        BindableProperty.Create(nameof(CommandParameter), typeof(object), typeof(LongPressBehavior));

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    private View? _associatedView;

#if ANDROID
    private Android.Views.View? _androidView;
#elif WINDOWS
    private Microsoft.UI.Xaml.UIElement? _windowsView;
    private CancellationTokenSource? _holdCts;
#endif

    protected override void OnAttachedTo(View bindable)
    {
        base.OnAttachedTo(bindable);
        _associatedView = bindable;
        BindingContext = bindable.BindingContext;
        bindable.BindingContextChanged += OnBindingContextChanged;
        bindable.HandlerChanged += OnHandlerChanged;
        bindable.HandlerChanging += OnHandlerChanging;
        AttachPlatformHandlers(bindable);
    }

    protected override void OnDetachingFrom(View bindable)
    {
        DetachPlatformHandlers();
        bindable.BindingContextChanged -= OnBindingContextChanged;
        bindable.HandlerChanged -= OnHandlerChanged;
        bindable.HandlerChanging -= OnHandlerChanging;
        _associatedView = null;
        BindingContext = null;
        base.OnDetachingFrom(bindable);
    }

    private void OnBindingContextChanged(object? sender, EventArgs e)
    {
        if (sender is BindableObject bindable)
            BindingContext = bindable.BindingContext;
    }

    private void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
    {
        DetachPlatformHandlers();
    }

    private void OnHandlerChanged(object? sender, EventArgs e)
    {
        if (sender is View view)
            AttachPlatformHandlers(view);
    }

    private void AttachPlatformHandlers(View view)
    {
        DetachPlatformHandlers();

#if ANDROID
        if (view.Handler?.PlatformView is Android.Views.View androidView)
        {
            _androidView = androidView;
            _androidView.LongClickable = true;
            _androidView.LongClick += OnAndroidLongClick;
        }
#elif WINDOWS
        if (view.Handler?.PlatformView is Microsoft.UI.Xaml.UIElement uiElement)
        {
            _windowsView = uiElement;
            _windowsView.PointerPressed += OnWindowsPointerPressed;
            _windowsView.PointerReleased += OnWindowsPointerEnded;
            _windowsView.PointerCanceled += OnWindowsPointerEnded;
            _windowsView.PointerExited += OnWindowsPointerEnded;
        }
#endif
    }

    private void DetachPlatformHandlers()
    {
#if ANDROID
        if (_androidView != null)
        {
            _androidView.LongClick -= OnAndroidLongClick;
            _androidView = null;
        }
#elif WINDOWS
        CancelWindowsHold();
        if (_windowsView != null)
        {
            _windowsView.PointerPressed -= OnWindowsPointerPressed;
            _windowsView.PointerReleased -= OnWindowsPointerEnded;
            _windowsView.PointerCanceled -= OnWindowsPointerEnded;
            _windowsView.PointerExited -= OnWindowsPointerEnded;
            _windowsView = null;
        }
#endif
    }

#if ANDROID
    private void OnAndroidLongClick(object? sender, Android.Views.View.LongClickEventArgs e)
    {
        ExecuteCommand();
        e.Handled = true;
    }
#elif WINDOWS
    private void OnWindowsPointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        CancelWindowsHold();
        _holdCts = new CancellationTokenSource();
        var token = _holdCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(500, token);
                if (!token.IsCancellationRequested)
                {
                    MainThread.BeginInvokeOnMainThread(ExecuteCommand);
                }
            }
            catch (TaskCanceledException)
            {
            }
        }, token);
    }

    private void OnWindowsPointerEnded(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        CancelWindowsHold();
    }

    private void CancelWindowsHold()
    {
        _holdCts?.Cancel();
        _holdCts?.Dispose();
        _holdCts = null;
    }
#endif

    private void ExecuteCommand()
    {
        if (Command?.CanExecute(CommandParameter) == true)
        {
            Command.Execute(CommandParameter);
        }
    }
}

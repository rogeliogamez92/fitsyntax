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
    private Android.Views.GestureDetector? _gestureDetector;
    private bool _longPressTriggered;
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
            _gestureDetector = new Android.Views.GestureDetector(
                androidView.Context,
                new LongPressGestureListener(this));
            _androidView.Touch += OnAndroidTouch;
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
        _longPressTriggered = false;
        if (_androidView != null)
        {
            _androidView.Touch -= OnAndroidTouch;
            _androidView = null;
        }
        if (_gestureDetector != null)
        {
            _gestureDetector.Dispose();
            _gestureDetector = null;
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
    private void OnAndroidTouch(object? sender, Android.Views.View.TouchEventArgs e)
    {
        if (_gestureDetector == null || e.Event == null)
            return;

        var action = e.Event.ActionMasked;
        if (action == Android.Views.MotionEventActions.Down)
        {
            _longPressTriggered = false;
        }

        if (_longPressTriggered)
        {
            _gestureDetector.OnTouchEvent(e.Event);
            e.Handled = true;
            if (action is Android.Views.MotionEventActions.Up or Android.Views.MotionEventActions.Cancel)
            {
                _longPressTriggered = false;
            }
            return;
        }

        e.Handled = _gestureDetector.OnTouchEvent(e.Event) || _longPressTriggered;

        if (action is Android.Views.MotionEventActions.Up or Android.Views.MotionEventActions.Cancel)
        {
            _longPressTriggered = false;
        }
    }

    private sealed class LongPressGestureListener(LongPressBehavior owner)
        : Android.Views.GestureDetector.SimpleOnGestureListener
    {
        public override bool OnDown(Android.Views.MotionEvent e) => true;

        public override bool OnSingleTapUp(Android.Views.MotionEvent e)
        {
            if (owner._longPressTriggered)
                return true;

            var handled = false;
            if (owner._associatedView?.GestureRecognizers != null)
            {
                foreach (var tap in owner._associatedView.GestureRecognizers.OfType<TapGestureRecognizer>())
                {
                    if (tap.Command?.CanExecute(tap.CommandParameter) == true)
                    {
                        tap.Command.Execute(tap.CommandParameter);
                        handled = true;
                    }
                }
            }

            return handled;
        }

        public override void OnLongPress(Android.Views.MotionEvent e)
        {
            owner._longPressTriggered = true;
            owner._androidView?.Parent?.RequestDisallowInterceptTouchEvent(true);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                try
                {
                    HapticFeedback.Default.Perform(HapticFeedbackType.LongPress);
                }
                catch
                {
                }

                owner.ExecuteCommand();
            });
        }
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

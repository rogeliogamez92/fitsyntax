using System.Globalization;
using System.Windows.Input;

namespace FitSyntax.Controls;

public partial class NumericStepperCard : ContentView
{
    private bool _isUpdatingEntry;
    private bool _isUpdatingFromEntry;
    public static readonly BindableProperty LabelProperty =
        BindableProperty.Create(nameof(Label), typeof(string), typeof(NumericStepperCard), string.Empty);

    public static readonly BindableProperty UnitProperty =
        BindableProperty.Create(nameof(Unit), typeof(string), typeof(NumericStepperCard), string.Empty);

    public static readonly BindableProperty ValueProperty =
        BindableProperty.Create(nameof(Value), typeof(double), typeof(NumericStepperCard), 0d, BindingMode.TwoWay,
            propertyChanged: OnValueChanged);

    public static readonly BindableProperty StepProperty =
        BindableProperty.Create(nameof(Step), typeof(double), typeof(NumericStepperCard), 1d);

    public static readonly BindableProperty MinValueProperty =
        BindableProperty.Create(nameof(MinValue), typeof(double), typeof(NumericStepperCard), 0d);

    public static readonly BindableProperty ValueChangedCommandProperty =
        BindableProperty.Create(nameof(ValueChangedCommand), typeof(ICommand), typeof(NumericStepperCard));

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Unit
    {
        get => (string)GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Step
    {
        get => (double)GetValue(StepProperty);
        set => SetValue(StepProperty, value);
    }

    public double MinValue
    {
        get => (double)GetValue(MinValueProperty);
        set => SetValue(MinValueProperty, value);
    }

    public ICommand? ValueChangedCommand
    {
        get => (ICommand?)GetValue(ValueChangedCommandProperty);
        set => SetValue(ValueChangedCommandProperty, value);
    }

    public string DisplayValue => Value % 1 == 0
        ? ((int)Value).ToString(CultureInfo.InvariantCulture)
        : Value.ToString("0.##", CultureInfo.InvariantCulture);

    public NumericStepperCard()
    {
        InitializeComponent();
        SyncEntryText();
    }

    private static void OnValueChanged(BindableObject bindable, object oldValue, object newValue)
    {
        if (bindable is NumericStepperCard stepper)
        {
            stepper.OnPropertyChanged(nameof(DisplayValue));
            if (!stepper._isUpdatingFromEntry)
                stepper.SyncEntryText();
        }
    }

    private void SyncEntryText()
    {
        _isUpdatingEntry = true;
        ValueEntry.Text = DisplayValue;
        _isUpdatingEntry = false;
    }

    private static bool TryParseValue(string? text, out double result)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            result = 0;
            return false;
        }

        return double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out result)
               || double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out result);
    }

    private void OnEntryTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isUpdatingEntry) return;

        if (TryParseValue(e.NewTextValue, out var parsed))
        {
            var clamped = Math.Max(MinValue, parsed);
            if (Math.Abs(Value - clamped) > 0.0001)
            {
                _isUpdatingFromEntry = true;
                try
                {
                    Value = clamped;
                    ValueChangedCommand?.Execute(clamped);
                }
                finally
                {
                    _isUpdatingFromEntry = false;
                }
            }
        }
    }

    private void OnEntryCommitted(object? sender, EventArgs e)
    {
        if (_isUpdatingEntry) return;

        if (TryParseValue(ValueEntry.Text, out var parsed))
        {
            var clamped = Math.Max(MinValue, parsed);
            if (Math.Abs(Value - clamped) > 0.0001)
            {
                _isUpdatingFromEntry = true;
                try
                {
                    Value = clamped;
                    ValueChangedCommand?.Execute(clamped);
                }
                finally
                {
                    _isUpdatingFromEntry = false;
                }
            }
        }

        SyncEntryText();
    }

    public void UnfocusInput()
    {
        ValueEntry.Unfocus();
#if ANDROID
        if (ValueEntry.Handler?.PlatformView is Android.Views.View androidView)
        {
            androidView.ClearFocus();
            var imm = androidView.Context?.GetSystemService(Android.Content.Context.InputMethodService)
                as Android.Views.InputMethods.InputMethodManager;
            imm?.HideSoftInputFromWindow(androidView.WindowToken, Android.Views.InputMethods.HideSoftInputFlags.None);
        }
#endif
    }

    private void OnDecreaseClicked(object? sender, EventArgs e)
    {
        UnfocusInput();
        var next = Math.Max(MinValue, Math.Round((Value - Step) * 100, MidpointRounding.AwayFromZero) / 100);
        Value = next;
        SyncEntryText();
        ValueChangedCommand?.Execute(next);
    }

    private void OnIncreaseClicked(object? sender, EventArgs e)
    {
        UnfocusInput();
        var next = Math.Round((Value + Step) * 100, MidpointRounding.AwayFromZero) / 100;
        Value = next;
        SyncEntryText();
        ValueChangedCommand?.Execute(next);
    }
}

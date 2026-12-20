using System.Windows.Input;

namespace FitSyntax.Controls;

public partial class ExerciseSettingsSheet : ContentView
{
    public static readonly BindableProperty IsOpenProperty =
        BindableProperty.Create(nameof(IsOpen), typeof(bool), typeof(ExerciseSettingsSheet), false);

    public static readonly BindableProperty ExerciseNameProperty =
        BindableProperty.Create(nameof(ExerciseName), typeof(string), typeof(ExerciseSettingsSheet), string.Empty);

    public static readonly BindableProperty CategoryTextProperty =
        BindableProperty.Create(nameof(CategoryText), typeof(string), typeof(ExerciseSettingsSheet), string.Empty);

    public static readonly BindableProperty DismissCommandProperty =
        BindableProperty.Create(nameof(DismissCommand), typeof(ICommand), typeof(ExerciseSettingsSheet));

    public static readonly BindableProperty RenameCommandProperty =
        BindableProperty.Create(nameof(RenameCommand), typeof(ICommand), typeof(ExerciseSettingsSheet));

    public static readonly BindableProperty ChangeCategoryCommandProperty =
        BindableProperty.Create(nameof(ChangeCategoryCommand), typeof(ICommand), typeof(ExerciseSettingsSheet));

    public static readonly BindableProperty DeleteCommandProperty =
        BindableProperty.Create(nameof(DeleteCommand), typeof(ICommand), typeof(ExerciseSettingsSheet));

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public string ExerciseName
    {
        get => (string)GetValue(ExerciseNameProperty);
        set => SetValue(ExerciseNameProperty, value);
    }

    public string CategoryText
    {
        get => (string)GetValue(CategoryTextProperty);
        set => SetValue(CategoryTextProperty, value);
    }

    public ICommand? DismissCommand
    {
        get => (ICommand?)GetValue(DismissCommandProperty);
        set => SetValue(DismissCommandProperty, value);
    }

    public ICommand? RenameCommand
    {
        get => (ICommand?)GetValue(RenameCommandProperty);
        set => SetValue(RenameCommandProperty, value);
    }

    public ICommand? ChangeCategoryCommand
    {
        get => (ICommand?)GetValue(ChangeCategoryCommandProperty);
        set => SetValue(ChangeCategoryCommandProperty, value);
    }

    public ICommand? DeleteCommand
    {
        get => (ICommand?)GetValue(DeleteCommandProperty);
        set => SetValue(DeleteCommandProperty, value);
    }

    public ExerciseSettingsSheet()
    {
        InitializeComponent();
    }
}

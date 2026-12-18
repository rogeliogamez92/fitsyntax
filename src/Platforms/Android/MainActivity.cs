using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;
using AndroidGraphics = Android.Graphics;
using CoreInsets = AndroidX.Core.Graphics.Insets;

namespace FitSyntax;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop, ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);

        if (Window is { } window)
        {
            var surfaceBase = AndroidGraphics.Color.ParseColor("#12121C");
            window.DecorView.SetBackgroundColor(surfaceBase);

            var controller = WindowCompat.GetInsetsController(window, window.DecorView);
            if (controller is not null)
            {
                controller.AppearanceLightStatusBars = false;
                controller.AppearanceLightNavigationBars = false;
            }
        }

        // Apply system-bar & cutout insets once on the persistent Activity root container
        // instead of letting each Shell Fragment wait for OnApplyWindowInsets on tab switch
        // (which causes a 1-frame upward jump behind the status bar on Android 15+).
        if (FindViewById(Android.Resource.Id.Content) is { } contentView)
        {
            ViewCompat.SetOnApplyWindowInsetsListener(contentView, new PersistentSystemBarInsetsListener());
            ViewCompat.RequestApplyInsets(contentView);
        }
    }

    private sealed class PersistentSystemBarInsetsListener : Java.Lang.Object, IOnApplyWindowInsetsListener
    {
        public WindowInsetsCompat OnApplyWindowInsets(Android.Views.View? v, WindowInsetsCompat? insets)
        {
            if (v is null || insets is null)
                return WindowInsetsCompat.Consumed!;

            var barMask = WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout();
            var bars = insets.GetInsets(barMask);
            if (bars is not null)
            {
                v.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
            }

            // Strip only system-bar/cutout insets so child Shell fragments don't double-pad
            // or re-jump, while keeping IME (keyboard) insets intact.
            return new WindowInsetsCompat.Builder(insets)
                .SetInsets(WindowInsetsCompat.Type.SystemBars(), CoreInsets.None)!
                .SetInsets(WindowInsetsCompat.Type.DisplayCutout(), CoreInsets.None)!
                .Build()!;
        }
    }
}

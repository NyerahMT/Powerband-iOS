using UIKit;
using Foundation;
using AVFoundation;

namespace Powerband;
public static class Program {
    public static void Main(string[] args) => UIApplication.Main(args, null, typeof(AppDelegate));
}
[Register("AppDelegate")]
public sealed class AppDelegate : UIApplicationDelegate {
    public override UIWindow Window { get; set; }
    private Dashboard dashboard;
    public override bool FinishedLaunching(UIApplication application, NSDictionary options) {
        Window = new UIWindow(UIScreen.MainScreen.Bounds);
        dashboard = new Dashboard();
        Window.RootViewController = dashboard;
        Window.MakeKeyAndVisible();
        return true;
    }
    public override void OnActivated(UIApplication application) => dashboard?.Resume();
    public override void OnResignActivation(UIApplication application) => dashboard?.Suspend();
}

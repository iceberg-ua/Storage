using System.Runtime.Versioning;
using Android.Animation;
using Android.Window;

namespace Storage.App;

// Lets the splash animation (drawable/splash_animated.xml) finish. Android takes the splash
// down as soon as the app has drawn its first page, which on a fast phone is halfway through.
// With this set, Android hands the splash over instead, still running and on top of the page,
// and it is ours to remove: after what is left of the animation, with a short fade. A start
// slower than the animation waits for nothing extra. With animations turned off in the
// phone's settings, the wait and the fade are skipped as well.
[SupportedOSPlatform("android31.0")]
internal sealed class SplashExit : Java.Lang.Object, ISplashScreenOnExitAnimationListener
{
	private const long FadeMilliseconds = 150;

	public void OnSplashScreenExit(SplashScreenView view)
	{
		// Not view.Animate(): that changes the alpha without calling setAlpha, and the moving
		// icon is a surface of its own that the splash view fades only from there.
		if (ObjectAnimator.OfFloat(view, "alpha", 1f, 0f) is not { } fade)
		{
			view.Remove();
			return;
		}

		fade.StartDelay = MillisecondsLeft(view);
		fade.SetDuration(FadeMilliseconds);
		fade.AddListener(new RemoveAtEnd(view));
		fade.Start();
	}

	// Android calls this when the fade ends and when it is cancelled. It holds a running
	// animator, and so this listener, until then.
	private sealed class RemoveAtEnd(SplashScreenView view) : AnimatorListenerAdapter
	{
		public override void OnAnimationEnd(Animator? animation) => view.Remove();
	}

	private static long MillisecondsLeft(SplashScreenView view)
	{
		// Neither is there when Android showed the splash without its icon, as it can when
		// the app is started from somewhere other than the launcher.
		if (view.IconAnimationStart is not { } start || view.IconAnimationDuration is not { } duration)
			return 0;

		var total = duration.ToMillis();
		var elapsed = Java.Lang.JavaSystem.CurrentTimeMillis() - start.ToEpochMilli();
		return Math.Clamp(total - elapsed, 0, total);
	}
}

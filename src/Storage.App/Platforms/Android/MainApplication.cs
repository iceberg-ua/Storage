using Android.App;
using Android.Runtime;
using AndroidX.Camera.Lifecycle;

namespace Storage.App;

[Application]
public class MainApplication : MauiApplication
{
	public MainApplication(IntPtr handle, JniHandleOwnership ownership)
		: base(handle, ownership)
	{
	}

	protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

	public override void OnCreate()
	{
		base.OnCreate();

		// CameraX sets itself up once per process, the first time it is asked for: it lists
		// the cameras and checks them against what the device says it has. Left to the
		// camera page, that set-up was part of the wait for the first preview (about 6 s on
		// the emulator, which declares a front camera it does not have, so CameraX retries
		// for a while before giving up). Asked for here, it runs in the background while
		// Home loads. The camera page's CameraView gets this same instance. This opens no
		// camera and needs no permission.
		ProcessCameraProvider.GetInstance(this);
	}
}

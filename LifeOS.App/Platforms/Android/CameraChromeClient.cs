using Android.Webkit;

namespace LifeOS.App;

/// <summary>Lets the page use the camera (for scanning the sync QR code). The Android camera permission is asked in the app first.</summary>
public class CameraChromeClient : WebChromeClient
{
    public override void OnPermissionRequest(PermissionRequest? request)
    {
        if (request == null) return;
        request.Grant(request.GetResources());
    }
}

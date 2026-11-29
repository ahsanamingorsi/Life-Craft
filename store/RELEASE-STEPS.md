# Release steps for Life OS 2.0.0

Do them in this order. Run the commands in PowerShell, inside the repository folder.

## 1. Install counter (do this before building the release files)

Follow `counter/README.md`. Then put your address in `LifeOS.App/Services/AppLinks.cs`:

```csharp
public static readonly string Counter = "https://lifeos-counter.YOUR-NAME.workers.dev";
```

While it is empty, no install is counted.

## 2. Microsoft Store account and name

1. Sign up as an individual at https://storedeveloper.microsoft.com (free, ID check).
2. Reserve the app name.
3. Open **Product identity** and copy `Name`, `Publisher` and `PublisherDisplayName` into
   `LifeOS.App/Platforms/Windows/Package.appxmanifest`.

## 3. Privacy page

Push the code to GitHub, then in the repository: **Settings → Pages → Deploy from a branch → main, /docs**.
Check that https://ahsanamingorsi.github.io/Life-OS/privacy.html opens.

## 4. Windows package

```powershell
powershell -ExecutionPolicy Bypass -File tools\Build-StorePackage.ps1
```

## 5. Android key (only once) and APK

```powershell
powershell -ExecutionPolicy Bypass -File tools\New-AndroidKey.ps1
```

Back up the key file and its password. Then:

```powershell
powershell -ExecutionPolicy Bypass -File tools\Build-Android.ps1
```

## 6. Test on your phone

1. **First sync the old app with your PC** (Settings → Sync).
2. Uninstall the old app, install `publish\release\LifeOS-Android.apk`, sync again.
3. Check: name screen, sync, a reminder with the app closed, a reminder after restarting the phone, the timer notification.

If reminders are late on a Samsung phone, set **Settings → Apps → Life OS → Battery → Unrestricted**.

## 7. Publish

1. **Store:** new submission, upload the `.msix` from `publish\store`, fill the listing from `store/listing.md`, submit.
2. **GitHub:** create a release with the tag `v2.0.0`, attach `LifeOS-Android.apk` (keep this exact file name),
   paste `store/release-notes-2.0.0.md`.
3. After the Store approves the app, add its link in `README.md`.

## Every later update

1. Raise `ApplicationDisplayVersion` (for example 2.1.0) and `ApplicationVersion` (20100) in `LifeOS.App.csproj`.
2. Build both packages, upload the new `.msix` to the Store, and create a GitHub release `v2.1.0` with the APK.

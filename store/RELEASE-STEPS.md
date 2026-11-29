# Release steps for Life Craft 2.0.0

Do them in this order. Run the commands in PowerShell, inside the repository folder.

## 1. Rename the GitHub repository

On GitHub open the repository, then **Settings → General → Repository name**, and rename it to `Life-Craft`.
The links in the app and README already use that name.

## 2. Microsoft Store account and name

1. Sign up as an individual at https://storedeveloper.microsoft.com (free, ID check).
2. Reserve the app name.
3. Open **Product identity** and copy `Name`, `Publisher` and `PublisherDisplayName` into
   `LifeOS.App/Platforms/Windows/Package.appxmanifest`.

## 3. Privacy page

Push the code to GitHub, then in the repository: **Settings → Pages → Deploy from a branch → main, /docs**.
Check that https://ahsanamingorsi.github.io/Life-Craft/privacy.html opens.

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

1. **First sync the old Life OS app with your PC** (Settings → Sync).
2. Install `publish\release\LifeCraft-Android.apk`. It appears next to the old app. Restore your backup in Life Craft on the PC, then pair the phone.
3. Check: welcome and name screen, sync (scan the QR code), a reminder with the app closed, a reminder after restarting the phone,
   the timer notification, the theme following the phone, and an app colour from Settings.
4. Uninstall the old app when your data is there.

If reminders are late on a Samsung phone, set **Settings → Apps → Life Craft → Battery → Unrestricted**.

## 7. Publish

1. **Store:** new submission, upload the `.msix` from `publish\store`, fill the listing from `store/listing.md`, submit.
2. **GitHub:** create a release with the tag `v2.0.0`, attach `LifeCraft-Android.apk` (keep this exact file name),
   paste `store/release-notes-2.0.0.md`.
3. After the Store approves the app, add its link in `README.md`.

## Every later update

1. Raise `ApplicationDisplayVersion` (for example 2.1.0) and `ApplicationVersion` (20100) in `LifeOS.App.csproj`.
2. Build both packages, upload the new `.msix` to the Store, and create a GitHub release `v2.1.0` with the APK.

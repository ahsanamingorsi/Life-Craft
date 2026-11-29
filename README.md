<div align="center">

# Life OS

**A free, offline planner for students and working people: university timetable, travel, tasks, projects, studies, goals and habits on one timeline.**

[![Android APK](https://img.shields.io/github/v/release/ahsanamingorsi/Life-OS?label=Android%20APK&style=for-the-badge&color=2563EB)](https://github.com/ahsanamingorsi/Life-OS/releases/latest/download/LifeOS-Android.apk)
[![License: MIT](https://img.shields.io/badge/license-MIT-2563EB?style=for-the-badge)](LICENSE)
<!-- After the counter is online, remove this comment and put your address in:
![Installs](https://img.shields.io/endpoint?url=https%3A%2F%2Flifeos-counter.YOUR-NAME.workers.dev%2Fv1%2Fbadge&style=for-the-badge)
-->

No account. No login. No cloud. Your data stays on your own device.

</div>

---

## Screenshots

![Life OS dashboard](docs/screenshot.png)

| Day timeline | University timetable |
| --- | --- |
| ![Classes, travel and tasks on one timeline](docs/timeline.png) | ![Weekly classes](docs/university.png) |

![Light theme](docs/screenshot-light.png)

## Features

- **Day timeline:** classes, travel, timed tasks and plan blocks in order, with free time and a warning when two things clash.
- **University:** semesters, weekly classes with room and teacher, cancelled classes and holidays, linked to your study subjects.
- **Travel:** your daily trips, and a separate list of tasks to do on the way.
- **Reminders:** for classes, travel and tasks, even when the app is closed.
- **Tasks:** one-time and repeated tasks with optional start and end times.
- **Projects, studies, skills and jobs:** boards, hours, targets and progress.
- **Habits, goals and reviews**, a focus timer, points and insights.
- **Daily prayers** (optional): can be switched off in Settings.
- **Phone and PC sync** over your own Wi-Fi, encrypted. No server.
- Dark and light themes.

## Install

### Windows (10 version 2004 or newer)

Life OS for Windows is published through the **Microsoft Store**. Updates arrive automatically.
<!-- Add the Store link here after the app is approved. -->

Uninstalling the Store app deletes its data. Use **Settings → Export** first; backups are saved in your Documents folder and stay.

### Android (7.0 or newer)

1. On the phone, download [**LifeOS-Android.apk**](https://github.com/ahsanamingorsi/Life-OS/releases/latest/download/LifeOS-Android.apk).
2. Open the file. If Android asks, allow your browser to install apps, then tap **Install**.
3. When a newer version exists, the app shows an **Update available** button.

Google is introducing developer verification for Android apps. In places where it applies, installing an app from outside Google Play may need extra confirmation steps.

### Moving from version 1.x

Version 2 uses a new Windows package and a new Android signing key, so move your data first:

- **Windows:** in the old app use **Settings → Export**. Install the Store version, open **Settings** and restore that backup. Then uninstall the old app.
- **Android:** sync the phone with your PC first (**Settings → Sync**). Then uninstall the old app, install the new one and sync again. Uninstalling without syncing loses the phone's data.

## Privacy

Your name, tasks, classes and everything else stay on your device. If you allow it on the first screen, your install is counted **one time**: a one-way scrambled device code, the platform and the app version. See the [privacy policy](https://ahsanamingorsi.github.io/Life-OS/privacy.html).

## Build from source

Requirements: Windows 10/11, [.NET 10 SDK](https://dotnet.microsoft.com/download) (or newer) with the **.NET MAUI** workload. Android builds also need a JDK and the Android SDK.

```powershell
git clone https://github.com/ahsanamingorsi/Life-OS.git
cd Life-OS
dotnet build LifeOS.App/LifeOS.App.csproj -f net10.0-windows10.0.19041.0
```

Or open `Life OS.slnx` in Visual Studio, set **LifeOS.App** as the startup project and choose **Windows Machine**.

| Script | What it does |
| --- | --- |
| `tools\Build-StorePackage.ps1` | Builds the Microsoft Store package |
| `tools\New-AndroidKey.ps1` | Creates your own Android signing key (once) |
| `tools\Build-Android.ps1` | Builds a signed APK |

## Project structure

| Folder | What it contains |
| --- | --- |
| `LifeOS.App` | The Windows and Android app (.NET MAUI Blazor Hybrid) |
| `LifeOS.Core` | Data models, database context, shared logic and sync |
| `LifeOS.Data.Sqlite` | The local SQLite database and its migrations |
| `LifeOS.MVC` | The earlier website version |
| `counter` | The small one-time install counter (Cloudflare Worker) |
| `docs` | Screenshots and the privacy policy |
| `store` | Microsoft Store listing text and release steps |

Database changes: add a migration with

```powershell
cd LifeOS.Data.Sqlite
dotnet tool restore
dotnet tool run dotnet-ef migrations add <Name> --output-dir Migrations
```

The app applies new migrations when it starts.

## Developer

Built by **Ahsan Amin Gorsi**.

[![Website](https://img.shields.io/badge/Website-ahsanamingorsi.com-2563EB?style=flat-square)](https://ahsanamingorsi.com)
[![GitHub](https://img.shields.io/badge/GitHub-%40ahsanamingorsi-1D4ED8?style=flat-square&logo=github&logoColor=white)](https://github.com/ahsanamingorsi)
[![LinkedIn](https://img.shields.io/badge/LinkedIn-%40ahsanamingorsi-1D4ED8?style=flat-square&logo=linkedin&logoColor=white)](https://linkedin.com/in/ahsanamingorsi)
[![Instagram](https://img.shields.io/badge/Instagram-%40ahsanamingorsi-1D4ED8?style=flat-square&logo=instagram&logoColor=white)](https://instagram.com/ahsanamingorsi)
[![X](https://img.shields.io/badge/X-%40ahsanamingorsi-1D4ED8?style=flat-square&logo=x&logoColor=white)](https://x.com/ahsanamingorsi)

## License

[MIT](LICENSE)

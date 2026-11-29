# Life Craft install counter

A very small service that counts how many devices installed Life Craft. One row per device:
a hashed device code, the platform, the app version and the date. No names, content or IP addresses.

| Address | What it does |
| --- | --- |
| `POST /v1/install` | The app calls this one time. The same device is never counted twice. |
| `GET /v1/stats` | Public totals: `{ "total": 0, "windows": 0, "android": 0 }` |
| `GET /v1/badge` | Totals in the format of a shields.io badge |

> **Switched off.** The app asks nothing and sends nothing while `AppLinks.Counter` is empty.
> Windows installs are counted by the Microsoft Store (Partner Center). Before you ever switch this on,
> describe the count again in `docs/privacy.html`, `README.md` and `store/listing.md`.

## Test (nothing is downloaded)

```powershell
node test.mjs
```

## Put it online (free Cloudflare account)

Run these inside the `counter` folder. `npx` downloads Cloudflare's `wrangler` tool the first time.

```powershell
npx wrangler login
```

```powershell
npx wrangler d1 create lifeos-installs
```

Copy the `database_id` it prints into `wrangler.toml`, then:

```powershell
npx wrangler d1 execute lifeos-installs --remote --file=schema.sql
```

```powershell
npx wrangler deploy
```

The last command prints your address, like `https://lifeos-counter.YOUR-NAME.workers.dev`.
Put it in `LifeOS.App/Services/AppLinks.cs` (`Counter`) and build the app again.
While that value is empty, the app sends nothing.

## README badge

```markdown
![Installs](https://img.shields.io/endpoint?url=https%3A%2F%2Flifeos-counter.YOUR-NAME.workers.dev%2Fv1%2Fbadge)
```

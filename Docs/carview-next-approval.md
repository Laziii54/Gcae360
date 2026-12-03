# CarView Next — approval pack and switch runbook

Preview: **https://obd360.ge/carview-next/** (noindex, the live `/carview/` is untouched)

## 1. What it does

Open `?code=P0171` and the page answers three questions in one screen:

1. **Where** — the three most relevant parts, each with a confidence level
   (დადასტურებული / სავარაუდო / შესაძლო), a marker that is never hidden by the body,
   a label and a camera angle that keeps the whole car in frame.
2. **What it relates to** — dashed connection lines between the selected parts and a
   "+N დაკავშირებული" list; clicking a part flies to it.
3. **What to check** — "რა შევამოწმოთ": three practical steps for the primary part
   (curated for 40 parts, a per-system fallback for the rest).

Vehicle aware: petrol / diesel / hybrid / PHEV / EV / CNG / LPG (`?fuel=`), and
sedan / SUV / hatchback / wagon (`?body=`). EV hides the exhaust, tank and ignition;
diesel adds DPF/SCR/AdBlue; hybrid/EV add the HV battery, inverter and orange HV cables.
When the fuel is not specified the page says so instead of pretending.

## 2. Evidence

| What | How | Result |
|---|---|---|
| Every catalog code resolves | generator run over 16 enriched YAML files | 13,629 codes, **0 empty**, 0 bad part/system references |
| C-codes are not guessed | no components → `chassis` system only | 4,135 codes, honest "სისტემა: შასი" |
| Petrol | `?code=P0171` | intake manifold + MAF + fuel pump, checks shown |
| Diesel | `?code=P2002&fuel=diesel` | DPF highlighted |
| EV | `?code=P0A0A&fuel=ev` | HV battery pack; exhaust/tank absent |
| EV + petrol-only code | `?code=P0420&fuel=ev` | "ნაწილები ელექტრო ტიპისთვის არ ვრცელდება" |
| Chassis | `?code=C0039` | system only, no invented part |
| Performance | `?perf=1` | 41 draw calls, ~3.1k triangles, 58 parts (SwiftShader fps is not representative) |
| App link | `CarViewLink` tests | 20 tests, MAUI Android compile green |

Screenshots: `Docs/carview-preview/` (petrol, diesel, EV, EV-not-applicable).

## 3. Known limits (do not overpromise)

- The sedan is the licensed Sloyd/TopoSphere model (CC BY 4.0); SUV/hatchback/wagon are
  CC0 Quaternius low-poly models — correct body type, less realism.
- Part positions are a **band**, not a survey: `variesByModel` parts (battery, DPF, fuse
  boxes) can sit elsewhere per brand. The text never claims a part has failed.
- The 5.8 MB sedan loads in a few seconds on mobile; add Draco/KTX2 before a marketing push.
- The app still sends only `?code=` until the `feat/carview-vehicle-context` branch ships
  (1.1.4): until then the page asks the user to pick the fuel type.

## 4. Switch / rollback

Switching is an App Service setting, no file move and no app release:

1. App Service → Configuration → new setting `GCS_CARVIEW_NEXT` = `1` → Save (restart).
2. Every `/carview` and `/carview/?code=…` now redirects to `/carview-next/?code=…`.
3. Rollback: delete the setting (or set `0`) and restart. `/carview/` never changed.

The redirect preserves the query string, so old app versions and old QR links keep working.

## 5. After approval

- Switch `CarViewLink.BaseUrl` to `https://obd360.ge/carview/` in the app branch.
- Ship 1.1.4 with `feat/carview-vehicle-context` so the fuel type arrives automatically.
- Move `/carview-next/data` build into CI (the generator is `tools/build-dtc-map.js`).

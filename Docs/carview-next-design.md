# CarView Next — design (the "ideal" 3D diagnostic viewer)

Status: design frozen · Phase A (data pipeline) **done** · 2026-11-23
Target: `/carview-next/` (preview) → approval → `/carview/`

Phase A result (generated, reproducible with `node …/carview-next/tools/build-dtc-map.js`):
13,629 catalog codes → **12,908 with 3D parts**, 721 system-only, **0 empty**;
66 of 113 declared part nodes are reached by the catalog (the rest are EV/diesel-specific
nodes that will be used by the vehicle-type layer, not by generic codes).

## 1. Goal and the one rule that matters

The user scans a car, gets a DTC, taps the code and lands on a 3D page. In one screen they must
see **where the problem can be** and **what it is connected to**, for *their* car type.

The rule: **never a false precision.** We show a *likely location band* and the parts that the
code actually names, each with a confidence and a "varies by model" note. The page never says
"this exact part is broken".

## 2. What the data actually gives us (measured, not assumed)

- DTC catalog: 16 enriched YAML files (en + ka), **19,063 code records**, each with
  `affected_components`, `common_causes` (with likelihood), `repair`, `flags`.
- **3,550 unique component ids**, 39,227 component references.
- Coverage curve: top 50 ids = 40.6% of references, top 200 = 51.9%, top 500 = 63.4%,
  top 1000 = 76.4%. The long tail cannot be hand-modelled; it needs rules.
- The most frequent components are electrical: `wiring_harness` (4,972), `bms` (1,682),
  `ecm` (1,268), `sensor_wiring` (822), `tcm` (820), `hybrid_control_module` (721).
  **The 3D page must show modules and harnesses well — that is what most codes point at.**

## 3. Model

### 3.1 Vehicle context

```
VehicleContext {
  fuel: petrol | diesel | hybrid | phev | ev | cng | lpg
  body: sedan | hatchback | wagon | suv | van | pickup
  layout: transverse | longitudinal      // engine orientation
  drive: fwd | rwd | awd
  year?: number   brand?: string   model?: string
}
```

Sources, in order: URL params (`?code=P0171&fuel=diesel&body=suv&layout=longitudinal`),
then the app (a future build passes the saved vehicle profile), then the **generic sedan**
with a visible "vehicle not specified — showing the generic layout" banner.

### 3.2 Part taxonomy

`system` (15) → `part` (~80 nodes). Every part node:

```
PartNode {
  id, system, nameKa, nameEn,
  anchor: [x,y,z]            // normalized car space, 0..430 long, +x front
  zone: engine_bay | underbody | cabin | rear | wheel_fl |
  appliesTo: [fuel...]       // empty = all
  variants: { diesel: anchor2, ev: null, ... }
  related: [partId...]
  labelImportance: 1..3
}
```

Systems: engine, fuel, air/intake, ignition, emissions-exhaust, cooling, transmission,
drivetrain, brakes, suspension-steering, electrical, hvac, body, hybrid/EV, safety (SRS).

Fuel-specific parts (the point the user made):

| fuel | parts that exist / move |
|---|---|
| petrol | fuel tank (rear), in-tank pump, EVAP canister, cat, O2 sensors |
| diesel | DPF + SCR/AdBlue tank, EGR cooler, high-pressure pump, glow plugs, turbo VGT |
| hybrid | HV battery (under rear seat), inverter, HV cables (orange), both engine + motor |
| phev/ev | battery pack (under floor), charge port, DC-DC, motor, no exhaust/tank |
| cng/lpg | pressure tank (rear), regulator, injector rail |

### 3.3 DTC → parts pipeline

1. Code → catalog entry (`affected_components` + `common_causes`).
2. Component id → part node:
   - **curated map** for the top ~200 ids (exact part(s), zone, note);
   - **rules** for the rest: `*_wiring`/`*_connector` → that system's harness/connector node;
     `*_sensor` → sensor node of the system; `*_module`/`*_control_module` → module node;
     `*_solenoid`/`*_valve`/`*_actuator` → actuator node; else → system-level zone highlight.
3. Merge into at most 3 "primary" parts + up to 4 "related" ones, ordered by:
   code family weight → component frequency → cause likelihood.
4. Confidence per part: `confirmed` (the code text names it), `likely` (same subsystem),
   `possible` (generic rule). UI colours differ, and the legend says what they mean.

### 3.4 Honesty layer

- A code card always shows the *reference* definition (as today) and a note that the code does
  not prove which part failed.
- Location band instead of a pinpoint when the part position is layout-dependent.
- `variesByModel` flag on parts whose position differs across brands (battery, DPF, fuse box).

## 4. UX flow

1. Open with `?code=` → the code card, vehicle banner, and 3 highlighted parts.
2. Camera flies to the primary part; other parts dim; a leader line + label.
3. "What it connects to" list: related parts, wiring path, module.
4. Vehicle selector (fuel/body/layout) re-renders anchors and the parts list **without reload**.
5. Modes kept: normal / x-ray / cutaway / exploded; DTC search; part click → info card.

## 5. Rendering plan (offline-safe — no CDN, no new binary assets)

Available: three r1xx + OrbitControls, RoomEnvironment, GLTFLoader, RoundedBox. No
EffectComposer/SSAO/HDR files in the repo and the build machine has no network, so:

1. **Custom studio environment**: build a small scene of emissive softboxes + floor and run it
   through `PMREMGenerator` → believable reflections, generated at runtime (0 bytes).
2. **Lighting**: key (directional, 2048 shadow), fill (hemisphere), rim (spot) + contact
   shadow plane with a procedural radial-gradient texture.
3. **Materials**: keep `MeshPhysicalMaterial` clearcoat paint; add procedural canvas textures
   (paint flake, tire tread, brushed metal) instead of external maps.
4. **Floor**: large plane with roughness gradient + environment reflection; blurred vignette
   overlay via CSS.
5. **Camera**: 35mm, cinematic framed presets (existing presets kept), smooth fly-to.
6. **Performance budget**: < 1.5 MB JS+data gzipped, < 60k triangles visible, 30+ fps on a
   mid-range phone, no post-processing pass.

True photorealism still needs a licensed, panel-separated car model (phase D) — the code side
above is the maximum we can do with what ships today.

## 6. Phases

| phase | deliverable | done when |
|---|---|---|
| **A** | data pipeline: components.tsv → curated map + rules → `data/parts.json`, `data/dtc-map.json` | every catalog code resolves to ≥1 part; unknown → system fallback; no code without a part |
| **B** | part taxonomy + anchors for 15 systems / ~80 parts across 6 fuel types | screenshot review of each fuel type |
| **C** | page at `/carview-next/` with vehicle selector, DTC → parts, fly-to, confidence legend | manual QA on phone + desktop |
| **D** | model upgrade (licensed, separated panels) | optional, budget approval |

## 7. Acceptance tests

- `?code=P0171` on petrol sedan → intake/vacuum area + O2/MAF, confidence shown.
- `?code=P2002` (DPF) on diesel → DPF + SCR highlighted; on petrol → "not applicable to this
  fuel type" with a link to the generic explanation.
- `?code=P0A00` (hybrid) on hybrid → HV battery/inverter; on petrol → "hybrid-only code".
- EV: no exhaust/fuel parts in the parts list at all.
- Any code from the catalog never renders an empty page.
- Page works with no `fuel` param (generic + banner).
- 30 fps on a mid-range Android, no console errors.

## 8. Open questions

1. Which vehicle fields can the app pass today (`DiagnosticsViewModel.OpenInCarView` sends only
   `code`)? Needs a small app change in the next build (1.1.4).
2. Battery/DPF/fuse-box positions vary by brand — keep them as *bands* (recommended) or add a
   brand map later?
3. Is a licensed car model in budget (phase D)? Otherwise the procedural body stays.

# Cierre Visual y Técnico — Barrio de los Ricos (`zone_ricos_01` y `zone_ricos_02`)

- **Fecha:** 2026-12-27
- **Rama:** `feat/pulido-barrio-ricos`
- **Escena:** `Assets/_Project/Scenes/Neighborhood_01.unity` (YAML `ForceText`, atmósfera inicial mañana `10:30`, `sunRot = (48.00, 328.00, 0.00)`)
- **Materiales de distrito:** `Assets/_Project/Art/Materials/DistrictPolish/Ricos/` (`31` materiales propios sin modificar prefabs globales)

---

## 1. Extensiones Compartidas en Toolkit e Inspector

1. **`Assets/_Project/Editor/CityPolishToolkit.cs`:**
   - **Primitivas orientadas (N/S/E/O):** `CreateOrientedBox`, `BuildOrientedPlinth`, `BuildOrientedCornice`, `BuildOrientedWindowFrame`, `BuildOrientedDoorFrame` y `BuildOrientedFacadeSign` para resolver fachadas con cualquier rotación cardinal (`yawOutward`).
   - **Cercos y pilares señoriales:** `BuildEstateFenceSegmentAlongX`, `BuildEstateFenceSegmentAlongZ` y `BuildEstatePillar` (zócalo oscuro, muro revocado claro, cornisa y reja de hierro con remate de bronce satinado).
   - **Mobiliario noble:** `PlaceOrnateBollard` y `PlaceLuxuryPlanterWithShrub` para accesos, esquinas y patios interiores.
   - **Árboles escalables y reubicables:** extensión de `ReplaceSphericalTreeWithFaceted` y `BuildFacetedUrbanTree` con soporte de `scale` y `positionOverride`.
   - **Encaje exacto de luminarias (`AlignLampLightAndBulb`):** cálculo del centro real del submesh `GlassLit` en coordenadas mundo para alinear foco emisivo y `PointLight` con `0-gap` respecto a la carcasa del poste.
   - **Nitidez tipográfica en carteles (`TextMesh`):** `fontSize = 84` escalado proporcionalmente con `characterSize = charSize * (52f / 84f)` tanto en `BuildFacadeSign` como en `BuildOrientedFacadeSign`, manteniendo `Cuidacoches/WorldTextDepthTested`.
2. **`Assets/_Project/Editor/CityPolishInspector.cs`:**
   - Specs estandarizadas `GetZoneRicos01Spec()` y `GetZoneRicos02Spec()` (7 vistas por cuadra + `audit.txt`).
   - Menús y helpers `CaptureBarrioRicosBeforeMenu`, `CaptureBarrioRicosAfterMenu`, `CaptureRicosLandmarksPerspectivesMenu`, `BatchCaptureBarrioRicosBefore` y `CaptureRicosLandmarksPerspectives` para vistas de hitos (`landmarks`: Dársena VIP, perímetros `R_SC` / `R_NE` y tótem `Sign_Ricos`).
   - Diagnóstico `FormatStaticBatchingBaseline` y `WriteRicosSceneDump` (`Assets/Screenshots/pulido-ricos/ricos_scene_dump.txt`).

---

## 2. Cierre de Barrio de los Ricos (`BarrioRicos_Polish_Root`)

Implementado de forma 100% idempotente en `Assets/_Project/Editor/BarrioRicosPolishApplier.cs` (`Cuidacoches/Aplicar Pulido Barrio Ricos`), sin tocar `Cuadra1_Polish_Root`, `BarrioUrbano_Polish_Root`, `cuadra_1`, `cuadra_2`, `cuadra_3` ni prefabs bajo `Assets/_Project/Prefabs/Buildings/**`:

- **`zone_ricos_01` (`ZoneRicos01_Root`, `Road_Ricos_NS_West` `x = 34.0`, `z = 6..45`):**
  - `Bld_R_SW_CafeCheto` (**`BISTRO BELGRANO`**) con overrides de mármol marfil, bronce satinado, toldo verde británico/champán, sendero de piedra, 2 mesitas y 2 macetones.
  - `Bld_R_SW_Garita` (**`SEGURIDAD PRIVADA`**) con caliza perla, hierro forjado, toldo azul noche, base de piedra y bolardos ornamentales.
  - Mansiones `Bld_R_SC_MansionN` y `Bld_R_SC_MansionS` diferenciadas por instancia (`0` clones) con **perímetro cerrado de 4 lados en `R_SC`** (`RESIDENCIA BELGRANO`), portón principal de hierro en el frente Oeste (`z = 23.30..27.70`), patio y senderos de piedra elevados sobre el césped (`GardenLawnTopY = 0.190f`), setos prolijos y macetón central.
  - Vegetación facetada: `Ricos_Tree_4` y `Ricos_Tree_5` reubicados fuera del porche dentro del jardín/patio interior, `Tree_AvN_4` facetado y 2 árboles facetados en canteros de piedra en vereda Oeste.
  - Tótem monumental para **`Sign_Ricos`** (`BARRIO DE LOS RICOS`) reubicado fuera de `BusStop_Ricos` (`x = 43.20, y = 2.02, z = 8.05`) con zócalo oscuro, columnas de caliza, panel de mármol gris, tapa de bronce y `WorldTextDepthTested`.
  - 4 faroles LED blanco cálido `(1.0, 0.94, 0.84)` sin sombras (`Ricos01_StreetLampLight_0..3`, `maxIntensity = 15.0`, `range = 19.0`, `cull = 88m`), calzada limpia con 2 parches orgánicos y 3 alcantarillas, bolardos en las 4 esquinas y **sin volantes ni basura**.

- **`zone_ricos_02` (`ZoneRicos02_Root`, `Road_Ricos_NS_East` `x = 66.5`, `z = 54..93`):**
  - Mansiones `Bld_R_NE_MansionN` y `Bld_R_NE_MansionS` diferenciadas por instancia (`0` clones) con **perímetro cerrado de 4 lados en `R_NE`**, portón central Oeste (`z = 70.90..75.10`), patio/senderos de piedra sobre césped (`GardenLawnTopY = 0.190f`) y placas identificatorias **`RESIDENCIA LAS HERAS`** y **`PALACIO ALVEAR`** con parantes verticales anclados al muro bajo.
  - `Bld_R_NC_CafeCheto` (**`LOUNGE DARSENA`**) y `Bld_R_NC_Garita` (**`CONTROL VIP`**) diferenciados e integrados con el cierre Sur de la dársena.
  - **Dársena VIP (`Ricos02_VipBayLandmark_Root`):** perímetro cercado respetando `CafeCheto`, `Garita`, `Sign_VIP_Ricos_Darsena` y punto Broker; **accesos vehiculares `z ∈ [75.8..84.2]` 100% despejados** (0 colliders en el vano) y **pórtico monumental Este** de doble faz **`DARSENA VIP`** (`Sign_DarsenaVIP_East` y `Sign_DarsenaVIP_West`, dintel a `y = 4.62m`).
  - **Placita cuidada Sur de `R_NC`:** cruz de senderos de piedra elevados sobre `Sidewalk_R_NC_Garden`, plaza central en mármol marfil, macetón central con ciprés, 4 setos geométricos y 2 bancos de madera y hierro.
  - Vegetación facetada (`Ricos_Tree_2/3` en jardín Este fuera del perímetro `R_NE`, `Ricos_Tree_0/1` en sector NO), 4 faroles LED blanco cálido sin sombras (`Ricos02_StreetLampLight_0..3`, `maxIntensity = 15.0`, `range = 19.0`, `cull = 88m`), 2 parches orgánicos, 3 alcantarillas fuera del vano VIP y collarines en señales verticales.

- **`RicosBackdrop_Root`:**
  - Diferenciación por instancia (`0` clones) de las 4 torres de fondo (`Bld_R_SE_TorreN`, `Bld_R_SE_TorreS`, `Bld_R_NW_TorreN`, `Bld_R_NW_TorreS`) más remates arquitectónicos (`BuildTorreRearAccents`) para quebrar muros ciegos traseros visibles desde `zone_ricos_02` y la Dársena VIP.
  - Reemplazo facetado de `Ricos_Tree_6` y `Ricos_Tree_7`.

- **Nota de pasadas visuales (`01_after` — 21 + 1 capturas):**
  - Se elevaron patios y senderos interiores por encima del césped (`GardenLawnTopY = 0.190f`) en `R_SC`, `R_NE` y la placita Sur de `R_NC` para evitar z-fighting y hundimientos.
  - Se reubicaron `Ricos_Tree_4/5` fuera del porche de `R_SC` hacia el patio interior, y se reubicó `Sign_Ricos` sobre un tótem de piedra y bronce despejando `BusStop_Ricos` (`x = 46.22..49.78`).
  - Se agregaron parantes verticales anclados al muro bajo para sostener las placas `RESIDENCIA LAS HERAS` y `PALACIO ALVEAR` en `R_NE`.
  - Se calibró `AlignLampLightAndBulb` a partir del submesh `GlassLit` real para un encaje `0-gap` del foco LED bajo la carcasa y se subió `TextMesh.fontSize` a `84` para mejorar la lectura de toda la cartelería.

---

## 3. Verificación y Resultados

### Capturas Comparativas (`Before` / `After`)
- **`zone_ricos_01`** (7 vistas + `audit.txt`):
  - `Assets/Screenshots/pulido-ricos/zone_ricos_01/00_before/`
  - `Assets/Screenshots/pulido-ricos/zone_ricos_01/01_after/`
- **`zone_ricos_02`** (7 vistas + `audit.txt`):
  - `Assets/Screenshots/pulido-ricos/zone_ricos_02/00_before/`
  - `Assets/Screenshots/pulido-ricos/zone_ricos_02/01_after/`
- **`landmarks`** (7 vistas comparativas + `08_sign_ricos_totem.png` en `01_after`):
  - `Assets/Screenshots/pulido-ricos/landmarks/00_before/`
  - `Assets/Screenshots/pulido-ricos/landmarks/01_after/` (incluye `08_sign_ricos_totem.png`)

### Static Batching, Faroles e Iluminación
| Cuadra / Zona | Static Batching Before | Static Batching After | Faroles | Activas Día (`10:30`) | Activas Noche (`21:30`, `cull=88m`) | `GroundWarnings` |
|---|---|---|---|---|---|---|
| **`cuadra_1`** *(sin regresión)* | `295 / 308 (95,8%)` | **`295 / 308 (95,8%)`** | 4 (legacy) | `0` | — | — |
| **`cuadra_2`** *(sin regresión)* | `269 / 280 (96,1%)` | **`269 / 280 (96,1%)`** | 4 (`StreetLampProfile`) | `0` | — | — |
| **`cuadra_3`** *(sin regresión)* | `316 / 330 (95,8%)` | **`316 / 330 (95,8%)`** | 4 (`StreetLampProfile`) | `0` | — | — |
| **`zone_ricos_01`** | `54 / 63 (85,7%)` | **`591 / 599 (98,7%)`** | 4 LED (`15.0`, `r=19.0`, `cull=88m`) | `0` | `14 / 20` | `0` |
| **`zone_ricos_02`** | `67 / 71 (94,4%)` | **`886 / 890 (99,6%)`** | 4 LED (`15.0`, `r=19.0`, `cull=88m`) | `0` | `8 / 20` | `0` |

> Verificación posterior a los tests en Unity Editor: `Neighborhood_01.unity` guardada y limpia (`isDirty = false`), consola sin errores ni warnings (`0`), `activeStreetLampProfiles = 0 / 16` (`ricosActive = 0 / 8`), `sunRot = (48.00, 328.00, 0.00)`.

### Suites de Tests (Unity Editor `6000.7.1f1` vía `unityMCP`)
| Suite | Resultado | Duración | Detalle |
|---|---|---|---|
| **EditMode** | **472 / 472 PASSED** (`0 failed`, `0 skipped`) | `15,44 s` | `durationSeconds = 15.4395717`, 100% en verde |
| **PlayMode** | **1 / 1 PASSED** (`0 failed`, `0 skipped`) | `0,99 s` | `Neighborhood01_BootsCleanlyAndSystemsTick` (`durationSeconds = 0.9854371`) |

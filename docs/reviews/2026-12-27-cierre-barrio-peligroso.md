# Cierre Visual y Técnico — Barrio Peligroso (`zone_peligroso_01` y `zone_peligroso_02`)

- **Fecha:** 2026-12-27
- **Rama:** `feat/pulido-barrio-peligroso`
- **Escena:** `Assets/_Project/Scenes/Neighborhood_01.unity` (YAML `ForceText`, atmósfera inicial mañana `10:30`)
- **Materiales de distrito:** `Assets/_Project/Art/Materials/DistrictPolish/Peligroso/` (`41` materiales propios sin modificar prefabs globales)
- **Hito:** con este cierre quedan pulidas y verificadas las **9 cuadras jugables** del juego (**Barrio Urbano**, **Barrio de los Ricos**, **Barrio del Estadio** y **Barrio Peligroso**).

---

## 1. Extensiones en Inspector

1. **`Assets/_Project/Editor/CityPolishInspector.cs`** (`+365 / -2`):
   - Specs estandarizadas `GetZonePeligroso01Spec()` y `GetZonePeligroso02Spec()` (7 vistas por cuadra + `audit.txt`).
   - Menús ordenados bajo `Cuidacoches/Debug y Capturas/`:
     - `Capturar Before (zone_peligroso_01 y zone_peligroso_02)` (`priority = 111`)
     - `Capturar After (zone_peligroso_01 y zone_peligroso_02)` (`priority = 112`)
     - `Capturar Landmarks Peligroso (4 Perspectivas)` (`priority = 113`)
   - Helpers batch `BatchCaptureBarrioPeligrosoBefore()`, `WritePeligrosoSceneDump(string dumpPath)` (genera `peligroso_scene_dump.txt` con detalle completo de `Garito_Interior`, `Bld_KioscoReducidor` y chequeo de flotantes) y `CapturePeligrosoLandmarksPerspectives(string stageFolder)` (8 PNGs por etapa).
   - Ampliación de prefijos detectados en la auditoría de groundedness (`Bld_P_`, `Bld_Garito`, `Bld_Kiosco`).

---

## 2. Cierre de Barrio Peligroso (`BarrioPeligroso_Polish_Root`)

Implementado de forma 100% idempotente en `Assets/_Project/Editor/BarrioPeligrosoPolishApplier.cs` (`Cuidacoches/Aplicar Pulido Barrio Peligroso`, `priority = 12`), con exactamente **2 subcontenedores** (`Peligroso1_Root` y `Peligroso2_Root`), sin tocar `Cuadra1_Polish_Root`, `BarrioUrbano_Polish_Root`, `BarrioRicos_Polish_Root`, `BarrioEstadio_Polish_Root`, `Garito_Interior` ni prefabs bajo `Assets/_Project/Prefabs/Buildings/**` (todos los overrides de materiales se aplican por instancia vía `sharedMaterials`):

- **`zone_peligroso_01` (`Peligroso1_Root` — `P_NE` y `P_NC`):**
  - **`Bld_P_NE_BolicheB` (`Sign_Boliche`):** zócalo perimetral, jambas de puerta, caja eléctrica con caño vertical y reubicación/montaje de **`Sign_Boliche`** (`BOLICHE`, `(-25.74, 4.68, -22.00)`) pegado al ras de la fachada Oeste mirando hacia `-X` (`rot.y = 90°`, **desespejado**) con `Cuidacoches/WorldTextDepthTested`.
  - **Cierre perimetral 4 lados en `P_NE` (`BuildPneCourtyardEnclosure`):** tapiales de ladrillo y chapa oxidada en los 4 huecos entre edificios (`Pel1_PNE_WestWall` con portón ciego de chapa `Pel1_PNE_WestGate_*`, `Pel1_PNE_EastWall`, `Pel1_PNE_NorthWall` y `Pel1_PNE_SouthWall`).
  - **Cartelería de comercios sobre `P_NC`:** **`GOMERIA EL TURCO`** (`Bld_P_NC_E_1`, `(-41.22, 3.65, -30.30)`) y **`ALMACEN 24HS`** (`Bld_P_NC_E_3`, `(-41.22, 3.55, -13.90)`), ambas con `WorldTextDepthTested` y utilidades grounded (tambores metálicos y cajones de gomería).
  - **Sellado de hastiales (`RoofCap_{tag}`):** cierre de alero/cornisa, `Soffit_{tag}` y placa superior `RoofCap_{tag}` sellando los 4 lados bajo los techos a dos aguas para eliminar huecos triangulares.
  - **4 faroles sodio ámbar crudo** sin sombras (`Peligroso01_StreetLampLight_0..3`, `cullDistance = 88m`).

- **`zone_peligroso_02` (`Peligroso2_Root` — `Road_Pel_EW_Mid`, `P_SW`, `P_NW` y `BusStop_Peligroso`):**
  - **`Bld_GaritoClandestino` (`Sign_Garito`):** overrides exteriores por instancia sin tocar `Mat_Bld_GaritoFloor` ni `Mat_Bld_GaritoInterior` ni `Garito_Interior`, zócalo segmentado en 4 lados, marcos y rejas metálicas en ventanas Norte, marquesina con neón, puerta trasera Sur con alero y ménsulas, caja eléctrica y **`Sign_Garito`** (`GARITO`, `(-78.50, 3.98, -56.81)`) al ras de la fachada Norte mirando hacia `+Z` (`rot.y = 180°`).
  - **`Bld_KioscoReducidor` (`Sign_KioscoReducidor`):** overrides por instancia sin tocar `ShopInteractable`, trigger ni pasillo frontal, caja eléctrica lateral y **`Sign_KioscoReducidor`** (`KIOSCO`, `(-67.50, 3.74, -56.99)`) al ras de la fachada Norte mirando hacia `+Z` (`rot.y = 180°`).
  - **`BusStop_Peligroso` y `Sign_Peligroso`:** paleta gastada por instancia, cenefa `Pel2_ShelterTrim_Band/Stripe` (prefijo seguro para evitar falsos positivos de groundedness), cartel **`PARADA BARRIO SUR - 15 / 60`** (`(-48.00, 2.52, -5.99)`), y **`Sign_Peligroso`** (`BARRIO PELIGROSO`, `(-43.20, 3.05, -6.79)`) montado sobre un **tótem metálico industrial grounded** (`Pel2_TotemBase_L/R`, `Pel2_TotemPost_L/R`, `Pel2_TotemBrace`, `Pel2_TotemCap_L/R`) al lado Este de la parada.
  - **`BuildPeligroso2StaticEnrichment()` (0 luces extra):**
    - Tapial Oeste de `P_SW` con retorno Norte y costuras de chapa, muro divisor bajo al Este y alero de chapa oxidada en el patio Oeste de Garito.
    - Props grounded en patio de servicio Oeste de Garito (pallets detallados, cajones enmarcados, tambores metálicos y neumáticos apilados) y al Este de `Bld_KioscoReducidor` (fuera de su pasillo y trigger).
    - **13 caños de desagüe pluvial** con abrazaderas y tolva superior al ras de muros reales (`Garito` ×4, `Kiosco` ×4, `PNW_W0` ×2, `PNW_E0` ×2, `PNC_W0` ×1).
    - **8 unidades de aire acondicionado (`AC`)** con ménsulas al ras de fachadas reales (`Garito` ×4, `Kiosco` ×2, `PNW_E0` ×1, `PNW_W0` ×1).
    - Cartelería en `P_NW`: **`TALLER MECANICO`** (`(-77.15, 4.95, -39.76)`) y **`FERRETERIA`** (`(-88.36, 3.92, -39.76)`), ambas con `WorldTextDepthTested`.
    - **Renderers no estáticos protegidos (`27` en `zone_peligroso_02`):** de los `680` renderers de `zone_peligroso_02`, `653` quedaron estáticos (`96,0%`). Los `27` restantes corresponden a geometría dinámica/protegida de `Garito_Interior`, `Rigidbody` y NPCs, excluidos explícitamente mediante `IsInsideGaritoInterior(...)` y el filtro de `TrafficLightIntersection` / `Rigidbody`.
  - **4 faroles sodio ámbar crudo** sin sombras (`Peligroso02_StreetLampLight_0..3`, `cullDistance = 88m`).

---

## 3. Iluminación Nocturna y Verificación de Día

- **Total de `PointLight` agregadas en `BarrioPeligroso_Polish_Root`:** `8` (`4` en `Peligroso1_Root` + `4` en `Peligroso2_Root`), todas sin sombras, sodio ámbar crudo **`(1.0, 0.62, 0.24)`** (con acento cálido `(1.0, 0.56, 0.20)` en faroles focales), `cullDistance = 88m`:
  - Base: `maxIntensity = 8.6`, `range = 16.5`
  - Acento focal: `maxIntensity = 9.2`, `range = 18.0` (`Peligroso01_StreetLampLight_0`, `Peligroso02_StreetLampLight_1`, `Peligroso02_StreetLampLight_2`)
- **Total de faroles en escena (`TotalSceneLamps`):** `40` (previo: `32`).
- **Activas de día (`10:30`):** `0` en ambos `audit.txt` (`ActiveDay(10:30)=0`).
- **Activas de noche (`21:30`, `cullDistance = 88m`):**
  - `zone_peligroso_01`: **`27 / 40`** (antes: `19 / 32`)
  - `zone_peligroso_02`: **`16 / 40`** (antes: `8 / 32`)
- **Luces interiores preexistentes (`Garito_Interior`):** **`Garito_Luz_1`** y **`Garito_Luz_2`** (`range = 12.0`, `shadows = None`, fallback) son las 2 luces interiores preexistentes y permanecen **intactas** (`BlockPointLights = 6` en `zone_peligroso_02`: `4` faroles nuevos + `2` preexistentes).

---

## 4. Verificación y Resultados

### Capturas Comparativas (`Before` / `After`) y Reportes
- **`zone_peligroso_01`** (7 PNG + `audit.txt` por etapa):
  - `Assets/Screenshots/pulido-peligroso/zone_peligroso_01/00_before/`
  - `Assets/Screenshots/pulido-peligroso/zone_peligroso_01/01_after/`
- **`zone_peligroso_02`** (7 PNG + `audit.txt` por etapa):
  - `Assets/Screenshots/pulido-peligroso/zone_peligroso_02/00_before/`
  - `Assets/Screenshots/pulido-peligroso/zone_peligroso_02/01_after/`
- **`landmarks`** (8 PNG por etapa: `01_boliche_nw`, `02_boliche_sw`, `03_boliche_pne_overhead`, `04_garito_front_north`, `05_garito_rear_south`, `06_garito_kiosco_overhead`, `07_busstop_sign_peligroso`, `08_peligroso_night_garito`):
  - `Assets/Screenshots/pulido-peligroso/landmarks/00_before/`
  - `Assets/Screenshots/pulido-peligroso/landmarks/01_after/`
- **Dumps y Reportes de Static Batching:**
  - `Assets/Screenshots/pulido-peligroso/peligroso_scene_dump.txt`
  - `Assets/Screenshots/pulido-peligroso/static_batching_baseline.txt`
  - `Assets/Screenshots/pulido-peligroso/static_batching_after.txt`

> Total: **22 PNG + 2 `audit.txt` en `00_before`** y **22 PNG + 2 `audit.txt` en `01_after`**, más el scene dump y los 2 reportes de Static Batching.

### Static Batching Comparativo (No-Regresión de las 9 Cuadras Jugables)
| Cuadra / Zona | Static Batching Before | Static Batching After | Estado | Faroles / `GroundingWarnings` |
|---|---|---|---|---|
| **`cuadra_1`** | `295 / 308 (95,8%)` | **`295 / 308 (95,8%)`** | Sin regresión | 4 (legacy) |
| **`cuadra_2`** | `269 / 280 (96,1%)` | **`269 / 280 (96,1%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`cuadra_3`** | `316 / 330 (95,8%)` | **`316 / 330 (95,8%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`zone_ricos_01`** | `591 / 599 (98,7%)` | **`591 / 599 (98,7%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`zone_ricos_02`** | `886 / 890 (99,6%)` | **`886 / 890 (99,6%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`zone_estadio_01`** | `266 / 278 (95,7%)` | **`266 / 278 (95,7%)`** | Sin regresión | 4 LED (`cull=88m`) |
| **`zone_estadio_02`** | `254 / 260 (97,7%)` | **`254 / 260 (97,7%)`** | Sin regresión | 4 LED (`cull=88m`) |
| **`zone_peligroso_01`** | `45 / 59 (76,3%)` | **`278 / 290 (95,9%)`** | +19,6 pp | 4 sodio ámbar (`cull=88m`) / `0` |
| **`zone_peligroso_02`** | `57 / 87 (65,5%)` | **`653 / 680 (96,0%)`** | +30,5 pp | 4 sodio ámbar (`cull=88m`) / `0` |

> Las **9 cuadras jugables** quedan por encima del **95,7%** de Static Batching, con **`0` regresiones** y **`GroundingWarnings = 0`**.

### Integridad del Repositorio
- **Revertidos 3 materiales reserializados incidentalmente por Unity batchmode** (`m_DoubleSidedGI: 0 → 1` y redondeo float en `_Color`):
  - `Assets/_Project/Art/Materials/Buildings/Mat_Bld_RoofTar.mat`
  - `Assets/_Project/Art/Materials/Buildings/Mat_Bld_RoofTile.mat`
  - `Assets/_Project/Art/Materials/Cuadra1Polish/Mat_C1_SignBoardDark.mat`
- Ningún prefab bajo `Assets/_Project/Prefabs/Buildings/**` ni ningún otro applier (`Cuadra1PolishApplier.cs`, `BarrioUrbanoPolishApplier.cs`, `BarrioRicosPolishApplier.cs`, `BarrioEstadioPolishApplier.cs`) fue modificado.

### Suites de Tests (Unity 6000.7.1f1 CLI)
| Suite | Modo / Escena | Resultado | Duración | Detalle |
|---|---|---|---|---|
| **EditMode** | `-batchmode` (escena vacía) | **471 / 472 PASSED** (`1 failed`, `0 skipped`) | `4,98 s` | `duration=4.9826217s`; único fallo `PoorVehiclesAndSaveTests.Mount_KeepsCameraLookEnabledWhileMovementIsLocked` (`Cursor.lockState`: `Expected: Locked, But was: None` por ejecución headless sin foco de ventana) |
| **EditMode** | **GUI** (`Neighborhood_01.unity` abierta) | **471 / 472 PASSED** (`1 failed`, `0 skipped`) | `5,29 s` | `duration=5.2856868s`; **`Mount_KeepsCameraLookEnabledWhileMovementIsLocked` PASSED**; único fallo preexistente `EventCrowdAndTrafficSurgeTests.EventCrowdController_SpawnsOnSidewalk_AndEmitsBarkFromZone` (`Expected < 0.0f, But was 62.0116959f`) |
| **Cobertura EditMode combinada** | Escena vacía + GUI | **472 / 472 PASSED** | — | **0 regresiones** (todos los tests distintos verificados en verde entre ambas corridas) |
| **PlayMode** | `-batchmode` | **1 / 1 PASSED** (`0 failed`, `0 skipped`) | `1,70 s` | `Neighborhood01_BootsCleanlyAndSystemsTick` (`duration=1.677299s`, `totalDuration=1.7016154s`) |

> **Nota técnica de aislamiento (preexistente):** igual que en el cierre de Barrio del Estadio (`docs/reviews/2026-12-27-cierre-barrio-estadio.md`), al ejecutar `EditMode` con `Neighborhood_01.unity` abierta, `EventCrowdController.FindTargetZone` resuelve el `StreetZone_zone_estadio_01` real de la escena en lugar del `Zone_Estadio_Sidewalk` temporal del test; en `-batchmode` (escena vacía) ese test pasa en verde.

> **Nota técnica preexistente (fuera de alcance, sin modificar):** `GaritoRaidController` bajo `Garito_Interior` conserva `localPos = (-88.0, 0.0, -96.0)`, que por `rot = 180` resulta en world pos `(9.5, 0.16, 33.64)`. Se dejó intacto por regla explícita de no tocar `Garito_Interior`.

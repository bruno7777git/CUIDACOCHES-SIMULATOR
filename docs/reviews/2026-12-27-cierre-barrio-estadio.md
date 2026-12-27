# Cierre Visual y Técnico — Barrio del Estadio (`zone_estadio_01`, `zone_estadio_02` y Complejo Estadio)

- **Fecha:** 2026-12-27
- **Rama:** `feat/pulido-barrio-estadio`
- **Escena:** `Assets/_Project/Scenes/Neighborhood_01.unity` (YAML `ForceText`, atmósfera inicial mañana `10:30`, `sunRot = (48.00, 328.00, 0.00)`)
- **Materiales de distrito:** `Assets/_Project/Art/Materials/DistrictPolish/Estadio/` (`52` materiales propios sin modificar prefabs globales)

---

## 1. Extensiones en Inspector

1. **`Assets/_Project/Editor/CityPolishInspector.cs`:**
   - Soporte para calles Este-Oeste en `BlockCaptureSpec`: campos `IsEastWestRoad`, `RoadZMin` y `RoadZMax` para calcular el `expectedY` de groundedness sobre `Av_EW_East`.
   - Ampliación de prefijos detectados en la auditoría de groundedness (`Bld_E_`, `Bld_Estadio_`, `BusStop_`).
   - Specs estandarizadas `GetZoneEstadio01Spec()` y `GetZoneEstadio02Spec()` (7 vistas por cuadra + `audit.txt`).
   - Menús ordenados bajo `Cuidacoches/Debug y Capturas/`:
     - `Capturar Before (zone_estadio_01 y zone_estadio_02)` (`priority = 106`)
     - `Capturar After (zone_estadio_01 y zone_estadio_02)` (`priority = 107`)
     - `Capturar Complejo Estadio (4 Perspectivas)` (`priority = 108`)
   - Helpers batch `BatchCaptureBarrioEstadioBefore()` (genera `Assets/Screenshots/pulido-estadio/static_batching_baseline.txt`) y `CaptureEstadioComplex4Perspectives(string stageFolder)` (6 PNG por etapa: `nw`, `sw`, `ne`, `se`, `overhead` y `night_lot`).

---

## 2. Cierre de Barrio del Estadio (`BarrioEstadio_Polish_Root`)

Implementado de forma 100% idempotente en `Assets/_Project/Editor/BarrioEstadioPolishApplier.cs` (`Cuidacoches/Aplicar Pulido Barrio Estadio`, `priority = 13`), sin tocar `Cuadra1_Polish_Root`, `BarrioUrbano_Polish_Root`, `BarrioRicos_Polish_Root`, ni prefabs bajo `Assets/_Project/Prefabs/Buildings/**` (todos los overrides de materiales se aplican por instancia vía `sharedMaterials`):

- **`zone_estadio_01` (`Estadio1_Root` — `E_Parking_N_SW` y `Av_EW_East`):**
  - Reubicación de **`Lamp_AvS_3`** fuera de `Road_Estadio_Access_N` hacia la esquina NO de `E_Parking_N_SW` (`(30.35, 0.16, -7.10)`, `rotY = 180°`).
  - Reubicación de **`Sign_NoPark_zone_estadio_01_0`** (`(42.55, 0.16, -6.85)`) e **`Hydrant_zone_estadio_01_0`** (`x = 43.35, z = -6.72`) para despejar `BusStop_Estadio` (`x = 44.22..47.78`).
  - Perímetro Norte deportivo en `E_Parking_N_SW` (`z = -14.55`, `x = 29.90..60.10`) con paso peatonal franco (`x = 41.25..44.55`), bolardos deportivos, sendas guía, 2 bancos deportivos (`E1_Bench_W/E`), bicicletero (`E1_BikeRack`), 4 macetones con arbustos y remates de acceso vehicular Norte (`x = 29.95` y espejo `x = 20.05`).
  - Tótem metálico **`Totem_PlayaEstadio_AccesoN`** (`PLAYA ESTADIO - ACCESO`, `WorldTextDepthTested`).
  - **`BusStop_Estadio`** con paleta deportiva, cenefa frontal **`Estadio1_ShelterTrim_Crimson`** / **`Estadio1_ShelterTrim_White`** (evita falsos positivos de groundedness con prefijo `BusStop_`), cartel **`LINEAS ESTADIO - 28 / 42 / 130`** y tacho `Trash_Estadio01_BusStop`.
  - Vegetación facetada (`Tree_AvS_4` reemplazado por `E1_FacetedTree_AvS4` + `E1_FacetedTree_LotNW`, ambos en canteros de hormigón), 3 parches orgánicos de asfalto, 3 alcantarillas Este-Oeste, collarines en señales y 2 volantes en postes.
  - 4 faroles LED blanco frío `(0.88, 0.95, 1.0)` sin sombras (`Estadio01_StreetLampLight_0..3`, `maxIntensity = 14.5`, `range = 19.5`, `cullDistance = 88m`).

- **`zone_estadio_02` (`Estadio2_Root` — `E_WestStrip`):**
  - **`Bld_E_Galpon`** (**`PEÑA DEL ESTADIO - BUFFET`**): overrides por instancia, zócalo perimetral en 4 lados, jambas/dintel/cajón de persiana/umbral en portón, marcos y alféizares en 4 ventanas, aleros/fascias y sofito sólido N/S para evitar backface-culling, franjas de club, caja eléctrica con caño vertical y pallets/cajas grounded.
  - **`Bld_E_Chori_W`** (**`EL CHORI DEL 10`**): azul club + toldo azul/blanco + mesada acero inox, zócalo perimetral, cartel con ménsulas, detalles de mesada, heladera, cajones y pizarra de menú.
  - **`Bld_E_Chori_SW`** (**`PARRILLA LA TRIBUNA`**): bordó/terracota + toldo ámbar/grafito + mesada madera oscura, completamente diferenciado por instancia.
  - Muro de club entre Galpón y `Chori_SW` (`x = 10.45`) y cierre del borde Este de `E_WestStrip` (`x = 19.95`) con paso peatonal alineado en `z = -52.00..-48.80`.
  - 2 árboles facetados en canteros (`E2_FacetedTree_North/South`), 3 parches orgánicos, 3 alcantarillas, collarines en señales, 2 volantes y tacho `Trash_Estadio02_Galpon`.
  - 4 faroles LED blanco frío `(0.88, 0.95, 1.0)` sin sombras (`Estadio02_StreetLampLight_0..3`, `maxIntensity = 14.5`, `range = 19.5`, `cullDistance = 88m`).

- **Complejo Estadio (`EstadioComplex_Root` — `E_StadiumComplex` y remate Sur de playa):**
  - **0 clones** entre los 4 puestos de choripán (`EL CHORI DEL 10`, `PARRILLA LA TRIBUNA`, `CHORIPAN POPULAR`, `EL ASADOR SUR`), `Bld_E_Galpon` (`PEÑA DEL ESTADIO - BUFFET`) y `Bld_Estadio_Fachada`.
  - Reubicación de **`Lamp_EstadioLot_1`** fuera del pilar central de `Bld_Estadio_Fachada` hacia `(61.30, 0.16, -34.80)` (`rotY = 90°`).
  - **`Bld_Estadio_Fachada`:** overrides por instancia, zócalo oscuro y cornisa con filete dorado, cartel de boleterías **`ACCESO PLATEA - BOLETERIAS`** con ménsulas, viseras metálicas `Fachada_LightVisor_0/1` alineadas a los 2 cabezales superiores y fila de vallas de contención deportivas en vereda Oeste (`x = 61.02`).
  - **`Sign_Estadio` (`ESTADIO`):** reubicado al frente del tablero superior (`(61.58, 12.76, -49.50)`) con respaldo metálico `SignEstadio_BackBoard`, marco dorado/acero, 4 ménsulas con montantes anclados contra `Bld_Estadio_Fachada` y `Cuidacoches/WorldTextDepthTested` (`fontSize = 84`, `characterSize = 0.175`).
  - **`Estadio_Tribuna_W_N/W_S/E/N/S` y `Estadio_Rim_W/E/N/S`:** hormigón visto texturizado (`Mat_Estadio_TribunaConcrete`) y coronamiento `Mat_Estadio_ClubNavy`, con zócalos al ras, franjas de club (azul marino/carmesí/blanco) y costillas/contrafuertes en las 4 caras envolviendo esquinas sin escalón ni solape.
  - **Torres `Estadio_Tower_0..3` / `Estadio_TowerHead_0..3`:** pedestales de hormigón en base, collarines sobre el Rim, anillos estructurales a `y = 7m / 14m / 20.4m`, viseras/carcasas traseras y paneles reflectores emisivos HDR (**`Mat_Estadio_FloodlightEmissive`**, `(1.45, 1.70, 2.05)`).
  - **`Bld_Estadio_Chori_N`** (**`CHORIPAN POPULAR`**: verde oscuro + toldo verde/blanco + mesada hormigón claro) y **`Bld_Estadio_Chori_S`** (**`EL ASADOR SUR`**: ocre/mostaza + toldo carmesí/crema + mesada hierro oscuro), diferenciados por instancia.
  - Remate Sur de playa (`E_Parking_S_SW`, `z = -84.45`), bolardos de salida Sur (`x = 29.95`), tótem **`Totem_PlayaEstadio_SalidaS`** (`SALIDA PLAYA ESTADIO`), 4 parches orgánicos respetando `Estadio_LotLine_0..4` y 2 volantes en postes.
  - 4 faroles LED blanco frío `(0.88, 0.95, 1.0)` sin sombras (`EstadioComplex_StreetLampLight_0..3`, `maxIntensity = 15.0`, `range = 21.0`, `cullDistance = 88m`).

---

## 3. Iluminación Nocturna y Verificación de Día

- **Total de `PointLight` agregadas en `BarrioEstadio_Polish_Root`:** `12` (`4` por subcontenedor: `Estadio1_Root`, `Estadio2_Root`, `EstadioComplex_Root`), todas sin sombras, blanco frío `(0.88, 0.95, 1.0)` y `cullDistance = 88m`.
- **Total de `StreetLampProfile` en escena:** `28` (el `audit.txt` reporta `TotalSceneLamps=32` incluyendo los 4 faroles legacy de `cuadra_1`).
- **Activas de día (`10:30`):** `0` en toda la escena (`activeStreetLampProfiles = 0 / 28`, `estadioActiveStreetLampProfiles = 0 / 12`).
- **Activas de noche (`21:30`, `cullDistance = 88m`):** `21 / 32` tanto en `zone_estadio_01` como en `zone_estadio_02` (antes del pulido: `9 / 20`).

---

## 4. Verificación y Resultados

### Capturas Comparativas (`Before` / `After`) y Reportes
- **`zone_estadio_01`** (7 PNG + `audit.txt` por etapa):
  - `Assets/Screenshots/pulido-estadio/zone_estadio_01/00_before/`
  - `Assets/Screenshots/pulido-estadio/zone_estadio_01/01_after/`
- **`zone_estadio_02`** (7 PNG + `audit.txt` por etapa):
  - `Assets/Screenshots/pulido-estadio/zone_estadio_02/00_before/`
  - `Assets/Screenshots/pulido-estadio/zone_estadio_02/01_after/`
- **`complejo`** (6 PNG por etapa: `01_estadio_nw`, `02_estadio_sw`, `03_estadio_ne`, `04_estadio_se`, `05_estadio_overhead`, `06_estadio_night_lot`):
  - `Assets/Screenshots/pulido-estadio/complejo/00_before/`
  - `Assets/Screenshots/pulido-estadio/complejo/01_after/`
- **Reportes de Static Batching:**
  - `Assets/Screenshots/pulido-estadio/static_batching_baseline.txt`
  - `Assets/Screenshots/pulido-estadio/static_batching_after.txt`

> Total: **20 PNG + 2 `audit.txt` en `00_before`** y **20 PNG + 2 `audit.txt` en `01_after`**, más los 2 reportes de Static Batching.

### Static Batching Comparativo (No-Regresión de los 7 Bloques)
| Cuadra / Zona | Static Batching Before | Static Batching After | Estado | Faroles / `GroundWarnings` |
|---|---|---|---|---|
| **`cuadra_1`** | `295 / 308 (95,8%)` | **`295 / 308 (95,8%)`** | Sin regresión | 4 (legacy) |
| **`cuadra_2`** | `269 / 280 (96,1%)` | **`269 / 280 (96,1%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`cuadra_3`** | `316 / 330 (95,8%)` | **`316 / 330 (95,8%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`zone_ricos_01`** | `591 / 599 (98,7%)` | **`591 / 599 (98,7%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`zone_ricos_02`** | `886 / 890 (99,6%)` | **`886 / 890 (99,6%)`** | Sin regresión | 4 (`StreetLampProfile`) |
| **`zone_estadio_01`** | `43 / 55 (78,2%)` | **`266 / 278 (95,7%)`** | +17,5 pp | 4 LED (`14.5`, `r=19.5`, `cull=88m`) / `0` |
| **`zone_estadio_02`** | `57 / 63 (90,5%)` | **`254 / 260 (97,7%)`** | +7,2 pp | 4 LED (`14.5`, `r=19.5`, `cull=88m`) / `0` |

> `EstadioComplex_Root` suma además 4 faroles LED sin sombras (`15.0`, `r=21.0`, `cull=88m`), totalizando **12 faroles nuevos en `BarrioEstadio_Polish_Root`**.

### Verificación Final de Escena en Unity Editor
- Escena activa: `Neighborhood_01` (`Assets/_Project/Scenes/Neighborhood_01.unity`), `isDirty = false`.
- `sunRot = (48.00, 328.00, 0.00)`.
- `activeStreetLampProfiles = 0 / 28` (`estadioActiveStreetLampProfiles = 0 / 12`).
- Consola Unity sin errores (`0` errores tras limpiar el log esperado `InvalidOperationException: boom` de `AuditWave2RegressionTests.cs`).
- Ningún prefab bajo `Assets/_Project/Prefabs/Buildings/**` ni ningún otro `Polish_Root` (`Cuadra1_Polish_Root`, `BarrioUrbano_Polish_Root`, `BarrioRicos_Polish_Root`) fue modificado.

### Suites de Tests (Unity Editor vía `unityMCP`)
| Suite | Resultado | Duración | Detalle |
|---|---|---|---|
| **EditMode** | **472 / 472 PASSED** (`0 failed`, `0 skipped`) | `16,00 s` | `durationSeconds = 15.997826`, ejecutada en escena vacía temporal (`NewSceneSetup.EmptyScene`) |
| **PlayMode** | **1 / 1 PASSED** (`0 failed`, `0 skipped`) | `1,64 s` | `Neighborhood01_BootsCleanlyAndSystemsTick` (`durationSeconds = 1.6365744`) |

> **Nota técnica de aislamiento (preexistente):** al ejecutar `EditMode` con `Neighborhood_01.unity` abierta, `EventCrowdAndTrafficSurgeTests.EventCrowdController_SpawnsOnSidewalk_AndEmitsBarkFromZone` falla (`471 / 472`, `Expected < 0.0f, But was 62.7787743f`) porque `EventCrowdController.FindTargetZone` llama a `FindObjectsByType<StreetZone>()` y resuelve el `StreetZone_zone_estadio_01` real de la escena (`curb = (32.00, 0.00, -4.85)`) en lugar del `Zone_Estadio_Sidewalk` temporal del test (`(40.00, 0.00, 60.00)`). Ni `EventCrowdController.cs` ni `EventCrowdAndTrafficSurgeTests.cs` fueron modificados en esta rama; en escena vacía la suite completa pasa **472 / 472**.

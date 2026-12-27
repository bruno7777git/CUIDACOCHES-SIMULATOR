# Cierre Visual y Técnico — Barrio Urbano (`cuadra_2` y `cuadra_3`) + Toolkit Compartido

- **Fecha:** 2026-12-27
- **Rama:** `feat/pulido-barrio-urbano-y-toolkit`
- **Escena:** `Assets/_Project/Scenes/Neighborhood_01.unity` (YAML `ForceText`, atmósfera inicial mañana `10:30`)
- **Spec de diseño:** `docs/superpowers/specs/2026-12-27-pulido-barrio-urbano-y-toolkit-design.md`

---

## 1. Infraestructura Compartida

1. **`Assets/_Project/Editor/CityPolishToolkit.cs`:**
   - Biblioteca estática compartida que centraliza la creación/reutilización de materiales (`DistrictPolish/<Barrio>`), overrides locales de `sharedMaterials` sin tocar prefabs globales, primitivas de molduras 3D (zócalos, jambas, dinteles, alféizares, cajones de persiana, escalones, manijas, cornisas, carteles con `Cuidacoches/WorldTextDepthTested`), builders paramétricos por prefab (`LocalComercial A/B` y `DeptoUrbano A/B/C`), árboles low-poly facetados (`Mesh_C1_Canopy_A/B/C` + `Mesh_C1_Trunk`), parches orgánicos de asfalto, alineación exacta de focos/luces y volantes al mesh real de cada `Prop_PosteLuz`, collarines de señales verticales, props grounded y marcado de `BatchingStatic | OccluderStatic | OccludeeStatic`.
   - `cuadra_1` y `Cuadra1_Polish_Root` permanecen intactos.
2. **`Assets/_Project/Editor/CityPolishInspector.cs`:**
   - Capturador y auditor estandarizado de 7 vistas por cuadra (mañana, punto focal, vista sur, atardecer, noche con culling por distancia desde la cámara, fachadas Este mediodía, fachadas Oeste mediodía) + `audit.txt`.
3. **Iluminación nocturna escalable (`StreetLampProfile.cs` + `TimeOfDaySystem.cs`):**
   - Agregado `Assets/_Project/Gameplay/World/StreetLampProfile.cs` (`maxIntensity`, `lampColor`, `cullDistance = 88f`).
   - Actualizado `TimeOfDaySystem.cs` con culling por distancia respecto a cámara/jugador (transición suave en los últimos `15 m`, `0` luces activas de día, fallback total para los faroles legacy de `cuadra_1` sin `StreetLampProfile`, y soporte `ApplyCurrentAtmosphere(Vector3? focusPosition = null)` para capturas en Edit Mode y tests).

---

## 2. Cierre de Barrio Urbano (`BarrioUrbano_Polish_Root`)

Implementado de forma idempotente en `Assets/_Project/Editor/BarrioUrbanoPolishApplier.cs`:

- **`cuadra_2` (`Cuadra2_Root`, `Urb_NS_West` tramo Sur):**
  - 8 fachadas diferenciadas (0 clones): **Verdulería**, **Rotisería**, **Lavadero**, **Peluquería** y 4 edificios residenciales con paletas y carpinterías propias, marcos 3D, zócalos, cajones de persiana, cornisas y carteles con `WorldTextDepthTested`.
  - Árbol `Tree_UrbW_1` reemplazado por versión low-poly facetada + 1 árbol facetado de balance en vereda Oeste.
  - 3 faroles existentes (`Lamp_UrbW_0..2`) alineados + 1 farol de balance en vereda Oeste (`Lamp_Cuadra2_West_0`), todos con `StreetLampProfile` sodio cálido.
  - 3 parches orgánicos sin cruzar líneas viales, 3 alcantarillas en cordón, volantes al ras del fuste, caja eléctrica con caño, collarines en señales, cajones/cajas grounded, macetón en Peluquería y respaldo depth-tested en `Sign_Feria`.
- **`cuadra_3` (`Cuadra3_Root`, `Urb_NS_East` tramo Norte):**
  - 4 fachadas Oeste sin clones (**Farmacia**, **Librería** + 2 residenciales) + `Bld3D_U_NE_W0` al Este (**Gestoría - Bar**).
  - **Remate perimetral lateral de Comisaría (`z = 57.6..77.5`, `x = -25.80`):** muro bajo revocado con zócalo de granito y colliders sólidos, pilares regulares con capitel, reja metálica oscura, portón vehicular de servicio cerrado con collider, cartel institucional `COMISARIA 4a - SALIDA PATRULLEROS` (`WorldTextDepthTested`), bolardos y macetones con arbustos facetados.
  - Corrección de `Sign_Comisaria` a `WorldTextDepthTested` + respaldo de chapa (eliminando el bleed-through que atravesaba el edificio en el estado `00_before`).
  - Árbol `Tree_UrbE_4` reemplazado por versión facetada + 1 árbol facetado de balance en vereda Este; 3 faroles existentes (`Lamp_UrbE_3..5`) alineados + 1 farol de balance en vereda Este (`Lamp_Cuadra3_East_0`); parches orgánicos, alcantarillas, volantes, collarines y props sobrios.

---

## 3. Verificación y Resultados

### Capturas Comparativas (7 vistas + `audit.txt`)
- `cuadra_2`: `Assets/Screenshots/pulido-urbano/cuadra_2/00_before/` vs `Assets/Screenshots/pulido-urbano/cuadra_2/01_after/`
- `cuadra_3`: `Assets/Screenshots/pulido-urbano/cuadra_3/00_before/` vs `Assets/Screenshots/pulido-urbano/cuadra_3/01_after/`
- Revisión visual completada (se corrigieron en segunda pasada el encaje de los focos bajo la carcasa y el cálculo del fuste real de `Prop_PosteLuz` para los volantes).

### Static Batching e Iluminación
| Cuadra | Static Batching Before | Static Batching After | Faroles en cuadra | Luces activas (10:30 día) |
|---|---|---|---|---|
| **`cuadra_1`** *(línea base)* | `287 / 296 (97.0%)` | **`287 / 296 (97.0%)`** *(sin regresión)* | 4 (legacy fallback) | `0` |
| **`cuadra_2`** | `53 / 64 (82.8%)` | **`269 / 280 (96.1%)`** | 4 (`StreetLampProfile`) | `0` |
| **`cuadra_3`** | `47 / 61 (77.0%)` | **`276 / 290 (95.2%)`** | 4 (`StreetLampProfile`) | `0` |

### Suites de Tests (Unity Editor)
| Suite | Resultado | Duración | Detalle |
|---|---|---|---|
| **EditMode** | **470 / 470 PASSED** (`0 failed`, `0 skipped`) | `15.29 s` | Incluye los nuevos tests de `TimeOfDaySystem` + `StreetLampProfile` y `SceneVisualSwapIntegrityTests` |
| **PlayMode** | **1 / 1 PASSED** (`0 failed`, `0 skipped`) | `0.61 s` | `Neighborhood01_BootsCleanlyAndSystemsTick` en verde |

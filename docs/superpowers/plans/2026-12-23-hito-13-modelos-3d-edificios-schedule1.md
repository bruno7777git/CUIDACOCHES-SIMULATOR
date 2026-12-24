# Hito 13 *(Independiente)* — Modelos 3D Low-Poly de Edificios Estilo *Schedule I* Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Crear el kit modular completo de **modelos 3D low-poly de edificios y mobiliario urbano estilo *Schedule I*** (en Blender -> FBX -> Prefabs URP bajo `Visuals`) para los 4 barrios (**Urbano, Estadio, Peligroso y Ricos**), incluyendo la carcasa hueca caminable de **`Bld_GaritoClandestino`**, y reemplazar los bloques greybox existentes sin tocar ninguna línea de lógica de gameplay.

**Architecture:** Este hito es **100% independiente de los Hitos 7 a 12** y puede ejecutarse en cualquier orden. Cada edificio sigue el patrón estricto `GameplayRoot` (colliders/interactuables/carteles) + hijo `Visuals` (malla FBX intercambiable con materiales URP compartidos). Todos los edificios comerciales/residenciales usan `BoxCollider` primitivos limpios; únicamente `Bld_GaritoClandestino` se modela como estructura hueca caminable (`~12 m × 10 m` interiores) con vano de entrada delantera, vano trasero al callejón y colliders compuestos de paredes/techo.

**Tech Stack:** Blender (vía `unityMCP:blender_bridge` o scripts Python de Blender), FBX, Unity 6 (`6000.7.1f1`), URP `17.7.0`, NUnit EditMode (tests de validación de prefabs/mallas/colliders), `unityMCP`.

**Spec:** `docs/specs/fase2/06-edificios-3d-arquitectura-y-roadmap-fase2.md` (§1).

## Global Constraints

- **Independencia total:** no requiere que los Hitos 7–12 estén implementados; todos los `.fbx` y prefabs se crean en `Assets/_Project/Art/Models/Buildings/` y `Assets/_Project/Prefabs/Buildings/`, y el pase de escena reemplaza los bloques `Visuals` que existan en `Neighborhood_01.unity` (Barrio Urbano hoy, y los otros 3 barrios si Hito 8 ya fue ejecutado).
- **Estética *Schedule I* (NO AAA / NO ultra HD):** siluetas chunky/estilizadas, bordes limpios, ventanas hundidas simples, toldos, rejas, aires acondicionados, antenas y materiales URP planos/sobrios compartidos (sin texturas 4K pesadas).
- **Presupuesto de geometría:** `400 – 2.500` triángulos por edificio estándar (`<= 4.500` para `Bld_EstadioFachada`), `0` `MeshCollider` pesados en edificios (solo `BoxCollider` primitivos/compuestos).
- **Excepción caminable obligatoria:** `Bld_GaritoClandestino` debe tener interior hueco libre de colliders bloqueantes en la zona caminable (`12 m × 10 m`), puerta frontal despejada (`ancho >= 1.8 m, alto >= 2.4 m`) y puerta trasera al callejón despejada.
- **Orientación consistente:** frente principal de todo edificio mirando hacia `-Z` (o eje estándar documentado en el prefab) con pivote en el piso (`Y = 0`) para encajar al ras de la vereda sin flotar ni enterrarse.
- **Commits en español.**

## Review Focus

- **Pivote en piso (`Y = 0`) y escala real en Unity (`1 unidad = 1 metro`):** ningún prefab de edificio puede aparecer enterrado, flotando o escalado `100x` por exportación FBX de Blender (`bounds.min.y` dentro de `[-0.05f, 0.05f]`, altura realista `3.5 m – 18 m`) (pinneado en **Task 5**).
- **Interior caminable real en `Bld_GaritoClandestino`:** el punto central interior y ambos umbrales (puerta delantera y trasera) no deben estar bloqueados por ningún `BoxCollider`; las 4 paredes y el techo sí deben tener `BoxCollider` sólido (pinneado en **Task 3 y Task 5**).
- **Presupuesto de triángulos y ausencia de `MeshCollider`:** ningún edificio estándar supera `2.500` triángulos (`4.500` para Estadio) y ninguno usa `MeshCollider` (pinneado en **Task 5**).
- **Materiales URP válidos (sin rosa/missing shader):** todos los `MeshRenderer` de cada prefab deben tener materiales asignados usando `Universal Render Pipeline/Lit` o `Simple Lit`, cero materiales `null` o magenta (pinneado en **Task 5**).
- **Reemplazo no destructivo en `Neighborhood_01.unity`:** reemplazar `Visuals` de Almacén, Comisaría, Feria, Contacto y Boliche en `Neighborhood_01.unity` no debe borrar ni desconectar ningún `ShopInteractable`, `DiegeticRadio`, `StreetSignBoard` ni collider de interacción existente (pinneado en **Task 6**).

---

## File Structure

| Archivo / Carpeta | Responsabilidad única |
|---|---|
| `Assets/_Project/Art/Materials/Buildings/` | Paleta compartida de materiales URP low-poly estilo *Schedule I* (revoques, ladrillo, chapa, vidrio oscuro/iluminado, madera, neón, mármol cheto) |
| `Assets/_Project/Art/Models/Buildings/Urbano/` | `Bld_AlmacenMalaFama.fbx`, `Bld_CafeteriaUrbana.fbx`, `Bld_Comisaria.fbx`, `Bld_FeriaPuesto.fbx`, `Bld_ContactoEsquina.fbx`, `Bld_DeptoUrbano_A/B/C.fbx`, `Bld_LocalComercial_A/B.fbx` |
| `Assets/_Project/Art/Models/Buildings/Estadio/` | `Bld_EstadioFachada.fbx`, `Bld_PuestoChoripan.fbx`, `Bld_GalponEstadio.fbx` |
| `Assets/_Project/Art/Models/Buildings/Peligroso/` | `Bld_BolicheNocturno_A/B.fbx`, `Bld_KioscoReducidor.fbx`, `Bld_GaritoClandestino.fbx` *(hueco caminable)*, `Bld_CasaDeteriorada_A/B.fbx` |
| `Assets/_Project/Art/Models/Buildings/Ricos/` | `Bld_Mansion_A/B.fbx`, `Bld_CafeCheto.fbx`, `Bld_TorreResidencial.fbx`, `Bld_GaritaSeguridad.fbx` |
| `Assets/_Project/Art/Models/Buildings/Props/` | `Prop_BancoParque.fbx`, `Prop_TachoBasura.fbx`, `Prop_PosteLuz.fbx`, `Prop_ParadaColectivo.fbx` |
| `Assets/_Project/Prefabs/Buildings/` | Prefabs Unity listos (`GameplayRoot` + `Visuals` + `BoxCollider`s) para los 24 edificios y 4 props urbanos |
| `Assets/_Project/Tests/EditMode/Hito13/BuildingAssetsValidationTests.cs` | Suite automatizada que valida presupuesto de triángulos, pivote `Y=0`, shaders URP, ausencia de `MeshCollider` y pasabilidad del Garito |

---

### Task 1: Paleta de Materiales URP Estilo *Schedule I* y Kit del Barrio Urbano (10 Edificios)

**Files:**
- Create: `Assets/_Project/Art/Materials/Buildings/Mat_Bld_*.mat`
- Create: `Assets/_Project/Art/Models/Buildings/Urbano/*.fbx` (10 modelos)
- Create: `Assets/_Project/Prefabs/Buildings/Urbano/*.prefab` (10 prefabs)

- [ ] **Step 1:** Crear la paleta compartida de materiales URP (`Simple Lit` / `Lit` low-poly) en `Assets/_Project/Art/Materials/Buildings/`.
- [ ] **Step 2:** Modelar y exportar en Blender (pivote al piso `Y = 0`, escala `1 m`, `400–2.500` tris) los 10 modelos del **Barrio Urbano**: `Bld_AlmacenMalaFama`, `Bld_CafeteriaUrbana`, `Bld_Comisaria`, `Bld_FeriaPuesto`, `Bld_ContactoEsquina`, `Bld_DeptoUrbano_A/B/C`, `Bld_LocalComercial_A/B`.
- [ ] **Step 3:** Importar en Unity y empaquetar cada uno como prefab (`Root` + `Visuals` + `BoxCollider` ajustado) en `Assets/_Project/Prefabs/Buildings/Urbano/`.
- [ ] **Step 4: Commit**
  - `git commit -m "feat: agregar materiales URP y modelos 3D low-poly de edificios del Barrio Urbano"`

---

### Task 2: Kit de Edificios del Barrio del Estadio (3 Edificios)

**Files:**
- Create: `Assets/_Project/Art/Models/Buildings/Estadio/*.fbx` (`Bld_EstadioFachada`, `Bld_PuestoChoripan`, `Bld_GalponEstadio`)
- Create: `Assets/_Project/Prefabs/Buildings/Estadio/*.prefab`

- [ ] **Step 1:** Modelar y exportar `Bld_EstadioFachada` (tribuna exterior chunky, portones metálicos y torres de iluminación `<= 4.500` tris), `Bld_PuestoChoripan` (chapa + toldo + parrilla simple) y `Bld_GalponEstadio`.
- [ ] **Step 2:** Crear sus prefabs con colliders primitivos en `Assets/_Project/Prefabs/Buildings/Estadio/`.
- [ ] **Step 3: Commit**
  - `git commit -m "feat: agregar modelos 3D low-poly de edificios del Barrio del Estadio"`

---

### Task 3: Kit del Barrio Peligroso (6 Edificios, incl. `Bld_GaritoClandestino` Hueco Caminable)

**Files:**
- Create: `Assets/_Project/Art/Models/Buildings/Peligroso/*.fbx` (`Bld_BolicheNocturno_A/B`, `Bld_KioscoReducidor`, `Bld_GaritoClandestino`, `Bld_CasaDeteriorada_A/B`)
- Create: `Assets/_Project/Prefabs/Buildings/Peligroso/*.prefab`

- [ ] **Step 1:** Modelar y exportar `Bld_BolicheNocturno_A/B` (vallas, marquesina neón), `Bld_KioscoReducidor` (persiana semiabierta, rejas) y `Bld_CasaDeteriorada_A/B`.
- [ ] **Step 2:** Modelar y exportar **`Bld_GaritoClandestino`** como **carcasa hueca 3D caminable** (`~12 m × 10 m` interiores libres, altura `3.6 m`, vano delantero `2.0 m × 2.5 m` y vano trasero `1.8 m × 2.5 m` hacia el callejón).
- [ ] **Step 3:** Empaquetar prefabs en `Assets/_Project/Prefabs/Buildings/Peligroso/`, armando **`Bld_GaritoClandestino.prefab`** con **colliders compuestos de paredes/techo/piso** dejando completamente despejados el salón interior y ambos vanos de puerta.
- [ ] **Step 4: Commit**
  - `git commit -m "feat: agregar modelos 3D del Barrio Peligroso incluido Garito hueco caminable"`

---

### Task 4: Kit del Barrio de los Ricos (5 Edificios) y Mobiliario Urbano Compartido (4 Props)

**Files:**
- Create: `Assets/_Project/Art/Models/Buildings/Ricos/*.fbx` (`Bld_Mansion_A/B`, `Bld_CafeCheto`, `Bld_TorreResidencial`, `Bld_GaritaSeguridad`)
- Create: `Assets/_Project/Art/Models/Buildings/Props/*.fbx` (`Prop_BancoParque`, `Prop_TachoBasura`, `Prop_PosteLuz`, `Prop_ParadaColectivo`)
- Create: `Assets/_Project/Prefabs/Buildings/Ricos/*.prefab` y `Assets/_Project/Prefabs/Buildings/Props/*.prefab`

- [ ] **Step 1:** Modelar y exportar los 5 edificios del **Barrio de los Ricos** (contraste limpio: muros altos, portones de garaje, setos estilizados, toldo elegante de café) y los 4 props de mobiliario urbano para parques y veredas.
- [ ] **Step 2:** Empaquetar todos los prefabs en `Assets/_Project/Prefabs/Buildings/Ricos/` y `Props/` con pivote en piso `Y = 0` y colliders primitivos.
- [ ] **Step 3: Commit**
  - `git commit -m "feat: agregar modelos 3D del Barrio de los Ricos y mobiliario urbano"`

---

### Task 5: Suite Automatizada de Validación de Assets 3D (`BuildingAssetsValidationTests`)

**Files:**
- Create: `Assets/_Project/Tests/EditMode/Hito13/BuildingAssetsValidationTests.cs`

**Interfaces:**
- Consumes: Todos los prefabs en `Assets/_Project/Prefabs/Buildings/`

- [ ] **Step 1: Write tests in `Assets/_Project/Tests/EditMode/Hito13/BuildingAssetsValidationTests.cs`**
  - `AllBuildingPrefabs_MeetTriangleBudgetAndNoMeshColliders` (Review Focus #3): afirma `<= 2500` tris en edificios estándar, `<= 4500` en `Bld_EstadioFachada` y `0` `MeshCollider`.
  - `AllBuildingPrefabs_PivotAtGroundAndRealisticScale` (Review Focus #1): afirma `bounds.min.y` en `[-0.1f, 0.1f]` y altura entre `1.0 m` y `24.0 m`.
  - `AllBuildingPrefabs_HaveValidUrpMaterials` (Review Focus #4): afirma ningún `sharedMaterial == null` y shader URP válido.
  - `GaritoClandestinoPrefab_InteriorAndDoorsAreWalkable` (Review Focus #2): realiza `Physics.CheckBox` / evaluación de bounds en el centro interior y ambos vanos de puerta afirmando que ningún `BoxCollider` los bloquea, y verifica `>= 4` colliders de pared/techo presentes.
- [ ] **Step 2: Run tests vía `unityMCP:run_tests` y corregir cualquier prefab que falle hasta 100% PASS.**
- [ ] **Step 3: Commit**
  - `git commit -m "test: agregar validacion automatizada de prefabs 3D de edificios y pasabilidad del Garito"`

---

### Task 6: Swap Visual No Destructivo en `Neighborhood_01.unity` y Verificación Final Hito 13

**Files:**
- Modify: `Assets/_Project/Scenes/Neighborhood_01.unity`
- Test: `Assets/_Project/Tests/EditMode/Hito13/SceneVisualSwapIntegrityTests.cs` + suite completa EditMode

- [ ] **Step 1:** Reemplazar únicamente los hijos `Visuals` (cubos/bloques greybox) en `Neighborhood_01.unity` por los prefabs 3D correspondientes vía `unityMCP:execute_code` (Almacén, Comisaría, Feria, Contacto, Boliche, edificios de relleno del Barrio Urbano, y los edificios de Estadio/Peligroso/Ricos + Garito hueco si Hito 8 ya está en escena), preservando intactos todos los `ShopInteractable`, `DiegeticRadio`, `StreetSignBoard` y colliders de interacción.
- [ ] **Step 2:** Agregar mobiliario urbano (`Prop_BancoParque`, `Prop_TachoBasura`, `Prop_PosteLuz`, `Prop_ParadaColectivo`) en veredas y parques sin obstruir carriles ni waypoints de NPCs. Guardar escena.
- [ ] **Step 3:** Ejecutar `SceneVisualSwapIntegrityTests` (Review Focus #5: confirma que ningún interactuable ni cartel se rompió) y la **suite completa EditMode** vía `unityMCP:run_tests` verificando 100% PASS + 0 errores de consola.
- [ ] **Step 4: Commit**
  - `git commit -m "feat: completar Hito 13 reemplazando greybox por modelos 3D de edificios estilo Schedule I"`

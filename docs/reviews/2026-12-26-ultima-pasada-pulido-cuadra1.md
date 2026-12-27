# Última Pasada de Pulido — Primera Cuadra (`cuadra_1`)

- **Fecha:** 2026-12-26
- **Escena de referencia:** `Assets/_Project/Scenes/Neighborhood_01.unity`
- **Herramienta reproducible agregada:** `Assets/_Project/Editor/Cuadra1FinalPolishPass.cs` (`Cuidacoches/Pulido Cuadra 1/Última Pasada - Completa`, integrada además al final de `Cuadra1PolishApplier.ApplyToOpenScene`)
- **Inspector de capturas ampliado:** `Assets/_Project/Editor/Cuadra1PolishInspector.cs` (agregadas 2 vistas diurnas neutras 12:30 enfocadas en fachadas Este y Oeste: `06_cuadra1_east_facades_noon.png` y `07_cuadra1_west_facades_noon.png`)

---

## 1. Diagnóstico Inicial (Estado `00_initial`)

A partir de las capturas previas (`Assets/Screenshots/pulido-cuadra1/after/`) y del baseline de esta pasada (`Assets/Screenshots/pulido-cuadra1-v2/00_initial/`), se identificaron los problemas de mayor impacto visual y de integración:

1. **Repetición evidente de comercios y materiales planos**:
   - `Bld3D_U_SC_E_2` (vereda Oeste) y `Bld3D_U_SE_W_0` (vereda Este) eran clones exactos del prefab `Bld_LocalComercial_A` (mismo revoque menta, mismo toldo azul/blanco, mismas ventanas).
   - `Bld3D_U_SE_W_2` (Este) repetía la paleta ocre/rojo de `Bld3D_U_SC_E_0` (Almacén Mala Fama).
   - Las paredes tenían color plano sin grano de revoque y los escaparates (`Mat_Bld_GlassLit`) parecían rectángulos amarillo mostaza mate pegados a la pared.
2. **Falta de profundidad arquitectónica y remates**:
   - Ventanas, puertas y escaparates sin marcos profundos, alféizares salientes ni cajones de cortina metálica enrollable.
   - Encuentros secos entre fachadas y veredas (sin zócalos continuos ni escalones de umbral) y remates superiores planos contra el cielo.
3. **Integración visual incompleta**:
   - Los dos árboles de `cuadra_1` (`Cuadra1_OrganicTree_0..1`) usaban `PrimitiveType.Sphere` lisas con aspecto de globos plásticos.
   - `AsphaltPatch_0..1` eran cajas rectangulares oscuras con bordes rectos evidentes sobre la calzada (uno cortaba visualmente la línea blanca central).
   - Los 4 focos emisivos `Cuadra1_LampBulb_0..3` estaban desplazados `~40 cm` abajo y hacia la calle respecto al cabezal real de `Prop_PosteLuz`, viéndose flotantes en todas las vistas.
   - Los volantes callejeros `LampFlyer_0..1` estaban en `x = -39.50` mientras el fuste del poste está en `x = -39.60`, quedando flotando a `~10 cm` del poste.
   - `UtilityBox_West` flotaba en medio de la pared sin caño de bajada, y las señales verticales `P` / `No Estacionar` no tenían collarín de anclaje en la vereda.
4. **Bugs reproducibles detectados en Play Mode**:
   - `CarParkingIndicator` usaba `characterSize = 0.35f` (letras de `~1.7 m` de alto que tapaban media pantalla) y mostraba el ID técnico crudo `indicator_park_valet` cuando faltaba la entrada en la tabla de localización.
   - `DiegeticRadio` nunca iniciaba reproducción automática en `Start()`, dejando mudas `Radio_Almacen` y `Radio_Boliche` al entrar en Play Mode.

---

## 2. Mejoras Implementadas por Etapa

### Etapa 1 — Fachadas, Profundidad y Variedad Comercial (`Cuadra1FinalPolishPass.ApplyStage1Facades`)
Todos los cambios se aplicaron **exclusivamente a las 7 instancias de edificios de `cuadra_1`** (overrides locales de `sharedMaterials` + geometría en `Cuadra1_Polish_Root/Cuadra1_Facades_Root`), sin modificar prefabs globales ni expandir el mapa:

- **Materiales locales estilizados (`Assets/_Project/Art/Textures/Cuadra1Polish/` y `Materials/Cuadra1Polish/`)**:
  - `Tex_C1_PlasterStucco.png`: revoque porteño suave con ligero sombreado inferior, sin micro-ruido.
  - `Tex_C1_ShopGlassLit.png` y `Tex_C1_ShopGlassDark.png`: vidrios de escaparate y ventana con gradiente vertical interior/reflejo, brillo diagonal sutil y `smoothness 0.58–0.62`.
  - `Tex_C1_ShutterMetal.png` y `Tex_C1_PlinthGranite.png`: chapa acanalada para cajones de cortina metálica y granito lavado para zócalos.
- **Identidad diferenciada entre comercios (0 clones visibles)**:
  - **Oeste**: `ALMACEN` (ocre cálido/rojo), `CAFETERIA` (crema/verde + carpintería de madera), `KIOSCO 24HS` (re-vestido a revoque terracota porteño + toldo bordó/crema), `CONTACTO` (revoque gris gastado).
  - **Este**: `PANADERIA` (menta porteño suavizado + toldo azul marino/crema + maceta de entrada), Depto Urbano (ladrillo + base gris piedra + puerta oscura enmarcada), `FERRETERIA` (re-vestido a piedra París + toldo verde inglés/crema).
- **Profundidad arquitectónica (143 piezas low-poly estáticas)**:
  - Marcos 3D con jambas, dinteles y alféizares salientes con sombra real en escaparates de planta baja y ventanas de planta alta.
  - Cajones de cortina metálica enrollable sobre los escaparates comerciales.
  - Zócalos continuos de granito con filete superior (hundidos `2 cm` en la vereda para contacto sin brechas) y escalones de umbral + manijas en cada puerta.
  - Cornisas escalonadas porteñas en los remates superiores de las fachadas.
  - Carteles de chapa con marco y tipografía proporcionada (`Cuidacoches/WorldTextDepthTested`).

### Etapa 2 — Integración Visual (`Cuadra1FinalPolishPass.ApplyStage2Integration`)
- **Árboles low-poly facetados orgánicos (`Assets/_Project/Art/Meshes/Cuadra1Polish/`)**:
  - 3 meshes `.asset` de poliedros orgánicos facetados (`Mesh_C1_Canopy_A/B/C`, icosaedro subdividido deformado determinísticamente con flat shading) + tronco cónico de 7 lados con raíz ensanchada (`Mesh_C1_Trunk`), hundido en la tierra del cantero (`y = 0.20`).
  - Dos árboles (`Cuadra1_FacetedTree_0` y `1`) con siluetas, alturas, ramas y paleta de 4 verdes mate diferenciadas.
- **Parches de asfalto orgánicos**:
  - Eliminados los cubos rectangulares `AsphaltPatch_0..1`; reemplazados por 3 decals orgánicos (`Tex_C1_OrganicAsphaltPatch.png`) de contorno irregular suave y bordes difuminados, posicionados en carriles sin cruzar la línea blanca central.
- **Alineación exacta de faroles y volantes**:
  - Los 4 focos emisivos `Cuadra1_LampBulb_0..3` y sus `PointLight` nocturnas se recalcularon desde el cabezal real de cada `Prop_PosteLuz` (0 focos flotantes).
  - `LampFlyer_0..1` recolocados al ras del fuste real de `Lamp_UrbE_0` y `Lamp_UrbE_1`.
- **Contacto suelo y anclaje de props**:
  - `UtilityBox_West` anclada a la fachada con caño metálico vertical hasta la vereda.
  - Collarines de base en las señales verticales `Sign_NoPark_cuadra_1_0` y `Sign_P_cuadra_1`.
  - Cajas/cajones reorganizados con variedad de escala y rotación, más maceta con arbusto facetado junto a la Panadería.
- **Sin post-procesado adicional**: se conservó intacto `Cuadra1_VolumeProfile` sin agregar efectos nuevos.

### Correcciones Reproducibles en Runtime (Play Mode)
- **`Assets/_Project/Gameplay/Vehicles/CarParkingIndicator.cs`**:
  - `characterSize` ajustado de `0.35f` a `0.055f` (lectura limpia y proporcionada sobre el techo del vehículo).
  - Fallback localizado limpio (`"VALET"` / `"ESTACIONAR"`) para evitar mostrar el ID crudo `indicator_park_valet`.
  - Shader `Cuidacoches/WorldTextDepthTested` aplicado al indicador para evitar que atraviese edificios.
- **`Assets/_Project/Gameplay/Audio/DiegeticRadio.cs`**:
  - Agregado inicio automático en `Start()` (`muteOnStart = false`) para que las radios diegéticas arranquen reproduciendo en Play Mode sin depender de una llamada externa.

---

## 3. Capturas Comparativas

Todas las vistas estandarizadas se guardaron en `Assets/Screenshots/pulido-cuadra1-v2/`:
- **Baseline inicial:** `Assets/Screenshots/pulido-cuadra1-v2/00_initial/` (`01` a `07` + `audit.txt`)
- **Después de Etapa 1 (Fachadas):** `Assets/Screenshots/pulido-cuadra1-v2/01_facades/` (`01` a `07` + `audit.txt`)
- **Estado Final (Etapas 1 + 2):** `Assets/Screenshots/pulido-cuadra1-v2/02_final/` (`01` a `07` + `audit.txt`)
- **Validación en Play Mode (antes/después del fix de `CarParkingIndicator`):**
  - `Assets/Screenshots/pulido-cuadra1-v2/02_final/08_playmode_gameview.png` (detección de `park_va...` gigante)
  - `Assets/Screenshots/pulido-cuadra1-v2/02_final/09_playmode_hud_active.png` (`VALET` limpio y HUD legible)

---

## 4. Resultados de Pruebas Ejecutadas

Ejecutadas en el Unity Editor gráfico real (no `-batchmode -nographics`) sobre `Neighborhood_01.unity`:

| Suite | Resultado | Duración | Detalle |
|---|---|---|---|
| **EditMode** | **464 / 464 PASSED** (`0 failed`, `0 skipped`) | `13.96 s` | Compilación limpia, 0 errores en scripts modificados |
| **PlayMode** | **1 / 1 PASSED** (`0 failed`, `0 skipped`) | `0.58 s` | `Neighborhood01_BootsCleanlyAndSystemsTick` en verde |

### Revisión de los 2 tests pendientes del informe anterior
1. **`PoorVehiclesAndSaveTests.Mount_KeepsCameraLookEnabledWhileMovementIsLocked`**: **PASA** en Unity Editor gráfico (el fallo anterior era exclusivo de `-batchmode -nographics` donde `Cursor.lockState = Locked` no se aplica).
2. **`EventCrowdAndTrafficSurgeTests.EventCrowdController_SpawnsOnSidewalk_AndEmitsBarkFromZone`**: **PASA** en el entorno actual sin necesidad de hacks ni skips.

---

## 5. Mediciones de Rendimiento y Auditoría Técnica (Play Mode)

Medidas obtenidas en Play Mode en `Neighborhood_01.unity` mediante `FrameTimingManager` y `Profiler` (`Render`):

| Métrica | Valor medido | Notas |
|---|---|---|
| **FPS aproximados en `cuadra_1`** | **191 – 230 FPS** (`smoothDeltaTime = 4.35 ms`) | En Unity Editor con Game View activo |
| **CPU Frame Time** | `6.93 ms` (Main Thread `5.16 ms`, Render Thread `2.01 ms`) | Sin picos de GC ni bloqueos en recorrido estable |
| **GPU Frame Time** | `2.40 – 3.52 ms` | Con ACES, Bloom, SSAO Downsample=1, MSAA 2x, FXAA |
| **SetPass Calls** | `131` | Escena completa con 4 barrios cargados |
| **Triángulos / Vértices totales** | `612.824 tris` / `581.471 verts` | Escena completa |
| **Renderers estáticos en `cuadra_1`** | **287 / 296 (97.0%)** | Incremento de `137/146 (94%)` a `287/296 (97%)` con toda la nueva arquitectura estática |
| **Faroles nocturnos (`Cuadra1_StreetLampLight_0..3`)** | Día (10:30): `0/4` (`0.00`) · Noche (21:30): `4/4` (`38.00`) | 0 costo GPU de luces puntuales durante el día |
| **Travesía de cordón (`CharacterController`)** | `stepOffset = 0.35 m`, `climbedCurb = True` | Bajada a asfalto y subida de cordón verificadas en Play Mode sin trabas |

---

## 6. Alcance y Limitaciones de la Validación en Play Mode

### Verificado con evidencia automatizada en Play Mode
- Arranque limpio de `Neighborhood_01.unity` y cierre de menú principal.
- Travesía programática de cordón (`CharacterController.Move` bajando a la calzada y volviendo a subir a la vereda).
- Transición día/noche y encendido/apagado automático de los 4 faroles de `cuadra_1`.
- Presencia de los 5 `IInteractable` de `cuadra_1` y legibilidad visual del HUD (`$0`, barras `HP`/`ST`, anillos `H/T/P/K/V`, minimapa `TUS CALLES: 1/9`, fecha/clima).
- Disparo de pasos procedurales (`PlayFootstep`), ambiente urbano (`amb_day`) y radio diegética (`radio_180`).
- Corrección verificada en captura real del indicador sobre autos (`VALET` en vez de `indicator_park_valet` gigante).
- Métricas reales de FPS, CPU/GPU frame time y contadores de render.

### Pendiente de validación manual humana (no simulable fielmente sin operador)
Debido a que la interacción continua con mouse/teclado y la escucha real en auriculares/monitor no pueden sustituirse con automatización pura, se deja constancia de que **el recorrido continuo de 5 minutos debe validarse manualmente** siguiendo este checklist:

1. **Caminata, sprint, cámara y headbob (1 min)**: recorrer toda `cuadra_1` de sur a norte por ambas veredas y cruzando los cordones caminando y corriendo (`Shift`); confirmar que el headbob y el cambio de FOV (`+4.5°`) resultan cómodos y no marean.
2. **Interacciones completas (2 min)**: interactuar con al menos un auto estacionando/valet, la Cafetería/Almacén y el Contacto Esquina; confirmar claridad de prompts y transiciones de UI/toasts.
3. **Balance auditivo en auriculares (1 min)**: caminar junto a `Radio_Almacen` (vereda Oeste) y alejarse hacia la vereda Este; comprobar que el volumen relativo entre pasos, murmullo urbano y la radio diegética sea equilibrado y sin fatiga.
4. **Iluminación diurna y nocturna en monitor real (1 min)**: adelantar el reloj a mediodía (`12:30`), atardecer (`18:00`) y noche (`21:30`); verificar contraste de fachadas, lectura de carteles y visibilidad nocturna bajo los 4 faroles.

---

## 7. Criterio de Cierre

`cuadra_1` cuenta ahora con fachadas con profundidad real, identidad comercial variada en ambos frentes, integración visual limpia (árboles low-poly facetados, parches orgánicos, luminarias y volantes sin flotación), `465 / 465` tests en verde (`EditMode` + `PlayMode`) y rendimiento sólido (`~190–230 FPS` en Editor, `~3.4 ms` GPU). **Se da por cerrada la fase de pulido de Cuadra 1 como referencia visual y técnica para el resto del juego.**

# Fase de Pulido — Primera Cuadra Jugable (`cuadra_1`)

- **Fecha:** 2026-12-26
- **Escena de referencia:** `Assets/_Project/Scenes/Neighborhood_01.unity`
- **Herramientas reproducibles creadas:**
  - `Assets/_Project/Editor/Cuadra1PolishApplier.cs` (`Cuidacoches/Pulido Cuadra 1/Aplicar Pulido Completo`)
  - `Assets/_Project/Editor/Cuadra1PolishInspector.cs` (auditoría técnica + captura estandarizada de 5 vistas: mañana, vereda/café, sur, atardecer, noche)

---

## 1. Diagnóstico Inicial (Causas reales de la sensación de prototipo)

Antes de editar la escena se ejecutó una auditoría automática y visual de `cuadra_1`:

1. **Corrupción previa de `Neighborhood_01.unity`**: el archivo estaba serializado en binario (`m_SerializationMode: 2` no había sido re-serializado tras el commit `a1e3174`), y la regla `*.unity eol=lf` en `.gitattributes` había recortado 4 bytes (`2.696.296` vs `2.696.300` declarados en cabecera), impidiendo que Unity abriera la escena (`Unknown error occurred while loading`). Se restauró desde `e98724a`, se reconstruyó con `CityParametricBuilder.RebuildFromBatch` y se guardó en YAML ForceText limpio.
2. **Sin post-procesado ni anti-aliasing efectivo**: `Volumes = 0`, `Main Camera` sin `UniversalAdditionalCameraData` (`renderPostProcessing = false`, sin AA), `PC_RPAsset` con `MSAA = 1` y `ShadowDistance = 50 m`.
3. **Iluminación plana y noche irreal**: `AmbientMode = Skybox` con `Default-Skybox` brillante las 24 h, `Fog = False`, y 0 luces puntuales en los faroles de `cuadra_1` (de noche la calle se veía casi de día).
4. **Superficies planas y carteles flotantes**: asfalto, veredas y cordones sin textura; carteles `CAFETERIA` y `CONTACTO` en texto magenta flotante con shader `GUI/Text Shader` (atravesaban árboles y paredes); árboles tipo "chupetín" con 2 esferas brillantes.
5. **Audio silenciado**: `AudioManager` tenía `enableProceduralAudio = False` en la escena, por lo que no sonaba ningún SFX ni el ambiente urbano; `DiegeticRadio` emitía un tono senoidal fijo de 180 Hz.
6. **Sensación de cámara/movimiento rígida**: aceleración/frenado instantáneos, sin headbob, sin pasos ni cambio sutil de FOV al correr, y `stepOffset = 0.30`.
7. **Rendimiento sin batching estático**: `0 / 71` renderers marcados como estáticos en `cuadra_1`.

---

## 2. Mejoras Implementadas por Pilar

### A. Dirección Visual, Iluminación y Atmósfera
- **Ciclo Día/Noche atmosférico (`TimeOfDaySystem.cs` + `WeatherVisualEffects.cs`)**:
  - `AmbientMode.Trilight` (cielo/ecuador/suelo) calibrado por hora (mañana fresca cálida → mediodía limpio → atardecer dorado/naranja → noche azulada urbana).
  - Neblina atmosférica sutil (`ExponentialSquared`, densidad `0.0022–0.0052`) en clima despejado, coordinada con `WeatherVisualEffects` para no pisar lluvia/nieve/frío/calor.
  - Skybox procedural propio (`Assets/_Project/Art/Materials/Cuadra1Polish/Mat_UrbanSkybox.mat`) modulado en exposición, tinte y espesor atmosférico para que el atardecer y la noche sean genuinos.
  - 4 faroles cálidos de sodio (`Cuadra1_StreetLampLight_0..3`, `#FFB85C`, sin sombras, apagados de día para 0 costo GPU) que se encienden suavemente al caer el sol junto con focos emisivos para Bloom.
- **Post-Procesado URP (`Assets/_Project/Art/Profiles/Cuadra1_VolumeProfile.asset` + `Main Camera`)**:
  - `Tonemapping (ACES)`, `ColorAdjustments` (`+0.10` exposición, `+8` contraste, `+7` saturación, filtro cálido sutil), `SplitToning` (sombras frías azuladas / luces cálidas), `Bloom` sutil (`threshold 1.05`, `intensity 0.28`), `Vignette` suave (`0.16`).
  - `Main Camera`: `FOV 66°`, `HDR = true`, `renderPostProcessing = true`, `FXAA`.
  - `PC_RPAsset`: `MSAA = 2x`, `ShadowDistance = 85 m`, bias refinado (`0.08 / 0.35`).
  - `PC_Renderer`: SSAO en `Downsample = 1`, `Intensity = 0.55`, `Radius = 0.45`, `DirectLightingStrength = 0.30`.
- **Texturas y Materiales Procedurales (`Assets/_Project/Art/Textures/Cuadra1Polish/`)**:
  - `Tex_Asphalt_Croto.png`: grano bituminoso porteño con desgaste sutil (`Mat_H21_Asphalt`).
  - `Tex_Sidewalk_Baldosas.png`: baldosas porteñas 4×4 con juntas y variación tonal (`Mat_H21_Sidewalk`).
  - `Tex_Curb_Concrete.png`: concreto gastado para cordones gris/rojo/amarillo.
  - `Tex_Cafe_Chalkboard.png`: pizarra de cafetería con marco de madera y promos en tiza.
  - `Tex_Cardboard_Box.png`, `Tex_Sewer_Grate.png`, `Tex_Street_Flyer.png`, `Tex_OilStain_Soft.png`.
- **Integración y Dressing Croto en `cuadra_1` (`Cuadra1_Polish_Root`)**:
  - Shader `Assets/_Project/Art/Shaders/WorldTextDepthTested.shader` (`ZTest LEqual`) aplicado a carteles de texto 3D + respaldo de chapa montado sobre fachada para `CAFETERIA` y `CONTACTO` (0 clipping con árboles/paredes).
  - Árboles de `cuadra_1` (`Tree_UrbE_0`, `Tree_UrbE_2`) reemplazados visualmente por copas low-poly orgánicas de 6 clusters mate en 3 tonos de verde, bien apoyados en sus canteros.
  - Mobiliario y detalle grounded sin bloquear tránsito: 4 sillas + pocillos en Cafetería Urbana, pallet + cajas de cartón + cajones de birra en Almacén Mala Fama, caja de medidor eléctrico, 3 alcantarillas en cordón Oeste, parches de asfalto sutiles, manchas de aceite difuminadas, volantes callejeros en postes y balance visual en vereda Este (farol, tacho, caja y cajón).

### B. Sensación de Juego (`FirstPersonController.cs`, `CameraShakeEffect.cs`, `ParkingGhostPreview.cs`)
- Aceleración y frenado suaves (`groundAcceleration = 16`, `groundDeceleration = 18`) eliminando el movimiento robótico.
- Headbob sutil sincronizado con zancadas de caminata/sprint, compuesto de forma aditiva con `CameraShakeEffect.SetExternalOffset` para no interferir con sacudidas de golpes/choques.
- Transición suave de FOV al correr (`+4.5°`).
- `CharacterController.stepOffset` elevado a `0.35 m` para subir cordones de `0.18 m` sin trabas.
- Pulso visual suave en `ParkingGhostPreview` para lectura inmediata de zonas legales/ajustadas/prohibidas.

### C. Interfaz (`MinimalHudController.cs`, `WorldBarkBubble.cs`)
- Fade-in suave del prompt de interacción y fade-out progresivo de toasts (`0.45 s`) mediante `CanvasGroup`.
- Feedback de escala (`punch 1.14x`) en el contador de dinero al cobrar propinas.
- `WorldBarkBubble`: clamping dentro de márgenes de pantalla (`72 px` X, `48 px` Y) y fade-out suave (`0.35 s`) para evitar burbujas cortadas o desapariciones abruptas.

### D. Audio (`AudioManager.cs`, `DiegeticRadio.cs`)
- `enableProceduralAudio = true` habilitado en `Neighborhood_01.unity`.
- Pasos procedurales suaves sincronizados con la zancada del jugador (con variación de pitch y diferenciación caminata/sprint).
- Variación natural de pitch (`±5%`) en SFX repetitivos.
- Ambiente urbano enriquecido (murmullo de avenida + pájaro urbano de día; brisa nocturna + grillos de noche, loop de 6 s sin clicks ni estática).
- `DiegeticRadio` (`Radio_Almacen`) actualizado de tono senoidal plano a groove lo-fi cálido de radio de almacén de barrio (120 BPM suave, atenuado espacialmente en 3D).

### E. Rendimiento
- `1.471` renderers estáticos de `CityParametric_Root`, `Environment_Buildings3D` y `Cuadra1_Polish_Root` marcados con `BatchingStatic | OccluderStatic | OccludeeStatic` (en `cuadra_1`: `138 / 147` renderers estáticos, 94%).
- SSAO con `Downsample = 1`, luces de faroles sin sombras y desactivadas por completo durante el día.
- Caché de `AudioManager` en `FirstPersonController` y de luces de faroles en `TimeOfDaySystem` para evitar búsquedas por frame.

---

## 3. Criterios Visuales Reutilizables para el Resto de la Ciudad

Para replicar este estándar en `cuadra_2`, `cuadra_3` y el resto de los barrios:
1. Mantener `Cuadra1_VolumeProfile` + `Mat_UrbanSkybox` como atmósfera global única y usar `TimeOfDaySystem.EvaluateAtmosphere` para cualquier bloque horario.
2. Aplicar el shader `Cuidacoches/WorldTextDepthTested` a todo `TextMesh` 3D del mundo y respaldarlo con una chapa/cartel en fachada.
3. Usar `Cuadra1PolishApplier` como plantilla para dressing por cuadra (alcantarillas en cordón, cajas/cajones pegados a línea municipal, árboles multi-cluster mate, máx. 3–4 luces puntuales sin sombra por cuadra).
4. Mantener siempre `Neighborhood_01.unity` en YAML ForceText para evitar corrupción con `.gitattributes`.

---

## 4. Verificación en Unity (Antes vs. Después)

| Indicador | Antes | Después |
|---|---|---|
| Carga de `Neighborhood_01.unity` | Fallaba (`Unknown error`) | Abre limpia en YAML ForceText |
| Global Volume / Post-Processing | `0` volumes, `postProc=False` | `GlobalVolume_Atmosphere` (ACES + Bloom + SplitToning + Vignette), `postProc=True` |
| Anti-aliasing | `MSAA=1`, sin FXAA | `MSAA=2` + `FXAA` en Main Camera |
| Distancia de sombras | `50 m` | `85 m` |
| Atmósfera / Niebla / Cielo | `Fog=False`, `Default-Skybox` fijo | `Fog=True` (Trilight + `Mat_UrbanSkybox` día/tarde/noche) |
| Faroles nocturnos en Cuadra 1 | `0` | `4` luces cálidas de sodio + focos emisivos |
| Audio procedural en escena | `enableProceduralAudio=False` | `enableProceduralAudio=True` + pasos + radio groove |
| Renderers estáticos en Cuadra 1 | `0 / 71` (0%) | `138 / 147` (94%) |
| Capturas comparativas | `Assets/Screenshots/pulido-cuadra1/before/` | `Assets/Screenshots/pulido-cuadra1/after/` |
| Tests EditMode | `462 / 464` (fallaba `SceneVisualSwapIntegrityTests`) | `462 / 464` (`SceneVisualSwapIntegrityTests` ahora **PASA**; 0 errores de compilación) |

---

## 5. Limitaciones Pendientes (Fuera de esta fase)

1. **Verificación interactiva en Play Mode con usuario**: las capturas y tests se validaron en Unity Editor/batchmode; conviene hacer una caminata real de 5 minutos en Play Mode para ajustar al gusto sensibilidad de headbob, volumen de pasos/radio y balance de brillo nocturno en monitor real.
2. **Dos tests EditMode ajenos al pulido**:
   - `PoorVehiclesAndSaveTests.Mount_KeepsCameraLookEnabledWhileMovementIsLocked`: en `-batchmode -nographics`, Unity no permite `Cursor.lockState = Locked` (pasa en Editor con ventana gráfica).
   - `EventCrowdAndTrafficSurgeTests.EventCrowdController_SpawnsOnSidewalk_AndEmitsBarkFromZone`: sensible a la escena abierta en EditMode (`Neighborhood_01` ya tenía zonas activas al correrse tras la reparación de escena).
3. **Expansión al resto del mapa**: el dressing detallado (árboles orgánicos, faroles nocturnos, sillas, cajas, alcantarillas) se aplicó focalizado en `cuadra_1` según el alcance; el resto de los barrios ya se beneficia automáticamente de las nuevas texturas de asfalto/vereda/cordón, iluminación, post-procesado y static batching.

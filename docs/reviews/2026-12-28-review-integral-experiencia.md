# Review integral de experiencia de juego — CUIDACOCHES SIMULATOR

- **Fecha:** 2026-12-28
- **Tipo:** revisión de experiencia con ejecución real en Unity Editor + lectura de código. No es una auditoría de arquitectura.
- **Escena evaluada:** `Assets/_Project/Scenes/Neighborhood_01.unity` (9 cuadras jugables, 4 barrios).
- **Entorno de medición:** Unity 6000.7.1f1, Windows Editor, Play Mode, ventana 2048×960, escena `Neighborhood_01`, partida guardada real del usuario (`slot_0.json`) restaurada con "Continuar".
- **Método:**
  - Lectura de código y documentación por dominios: arranque/menús, movimiento/cámara/interacción, HUD/paneles/localización, guardado/continuidad, audio/ritmo/economía.
  - Observación en ejecución con `unityMCP`: capturas de pantalla, raycasts sobre la escena, lectura de estado de runtime (reloj, HUD, FPS, supervivencia), teleport entre barrios y mediciones puntuales de frame time y memoria.
  - Suite EditMode y PlayMode al inicio (línea base) y al final.
- **Limitaciones:** no hubo operador humano jugando con mouse/teclado real; las impresiones de "feel" se basan en valores leídos y observación de estado, no en sesión manual. No se compiló build independiente ni se midió FPS sostenido (las cifras son frame timing puntual del Editor). No se escuchó audio. El mapa no se repulió.
- La partida guardada del usuario (`slot_0.json`) se usó solo para "Continuar" y se respaldó antes de las pruebas en `%TEMP%/opencode/cuidacoches-save-backup`; no se apretó "Nueva partida" ni se borró. Evidencia visual en `docs/reviews/screenshots/review-experiencia/` (`review_01` a `review_09`, ignorada por `.gitignore`).

---

## 1. Veredicto ejecutivo

**El juego está cerca de sentirse coherente, pero hoy un jugador nuevo choca contra tres paredes antes de llegar al ciclo principal:**

1. **El spawn arranca con un farol a 0,62 m de la cámara** que tapa un cuarto del centro de la pantalla y la mira. Ocurre en cada partida nueva o continuada. **Corregido.**
2. **No hay ninguna explicación de controles, objetivo ni ciclo inicial.** El jugador aparece en la calle con `$0`, barras y hotbar vacía, y nada le dice que existe `[Tab]` celular, `[I]` inventario, `[Esc]` pausa, ni que su trabajo es llamar autos y cobrar. **Pendiente (propuesta concreta en §5).**
3. **"Nueva partida" con una partida guardada hereda inventario, XP, habilidades, dueños de cuadra y reloj de la partida anterior** (el autoload corre en `Start`, antes del menú). **Pendiente.**

Lo bueno que se confirmó en ejecución: los cuatro barrios tienen identidad visual y referencias claras (Ferretería/Panadería, Residencia Belgrano, Líneas Estadio, Boliche), el minimapa cubre las 9 cuadras y el HUD croto se lee bien. El rendimiento en Editor es cómodo (CPU 3,9–6,7 ms por frame en 2048×960).

**Recomendación:** **cerrar la fase con reservas.** La base visual y de sistemas está bien; antes de una demo a alguien externo hay que resolver el onboarding mínimo, "Nueva partida" limpia y la persistencia de lo que el jugador construye (carpa, efectos, posición, trabajos).

---

## 2. Línea base y estado de validación

### 2.1 Tests

| Momento | Suite | Resultado | Detalle |
|---|---|---|---|
| Línea base (escena vacía) | EditMode | **471 / 472** | Fallaba `QuickFineJailHandler_WithZeroCashNeverGoesNegativeAndKeepsTentStash` por `MissingReferenceException` de un `WeatherSystem` destruido que seguía suscrito al `EventBus`. |
| Línea base (con `Neighborhood_01` cargada) | EditMode | **469 / 472** | 3 fallos extra (`GapsClosureTests`, `MaskAndWantedStarsTests`, `EventCrowdAndTrafficSurgeTests`) porque esos tests buscan `StreetZone`/`PoliceAI` en la escena activa. |
| Final (tras correcciones) | EditMode | **474 / 474** (2 corridas consecutivas) | Incluye 2 tests de regresión nuevos. |
| Final | PlayMode | **1 / 1** | `Neighborhood01_BootsCleanlyAndSystemsTick`. |

Notas de aislamiento detectadas (preexistentes, no introducidas por este review):
- Los tests EditMode dependen de que la escena activa esté vacía; con `Neighborhood_01` abierta fallan tests que usan `FindObjectsByType`.
- En EditMode Unity no invoca `Awake`/`OnDestroy` sobre componentes creados por test, así que un `WeatherSystem` configurado por un test dejaba un handler muerto salvo auto-depuración en el handler.
- `PoliceAI` tenía un guard estático `_lastIllegalParkPenaltyFrame == Time.frameCount` que no se reseteaba entre corridas en el mismo frame; se amplió `ResetGlobalHarassCooldownForTest()` para resetearlo.

### 2.2 Consola

- 0 errores de compilación tras las correcciones.
- 15 warnings preexistentes `CS0618` en los appliers de pulido (`StaticEditorFlags.OccluderStatic/OccludeeStatic` y `MaterialGlobalIlluminationFlags.RealtimeEmissive`). No los introdujo este review.
- 1 warning de runtime de assets: `[NpcOutfitApplier] Outfit '' tiene animatorController pero no tiene baseModelPrefab ni Animator en hijos`.

### 2.3 Mediciones de rendimiento (Editor, Play Mode, 2048×960, muestras puntuales)

| Zona | Frame CPU | Main thread | Render thread | GPU |
|---|---:|---:|---:|---:|
| Urbano (spawn corregido) | 6,04 ms | 4,86 ms | 1,57 ms | 2,57 ms |
| Ricos | 6,73 ms | 5,20 ms | 2,70 ms | 4,10 ms |
| Estadio | 4,22 ms | 3,26 ms | 1,28 ms | 2,70 ms |
| Peligroso | 3,92 ms | 2,84 ms | 1,15 ms | 1,81 ms |

Memoria (en menú/partida cargada): App Used 1,32 GB, Reserved 2,53 GB, Gfx 489 MB, Texturas 297 MB, Mallas 11 MB, 10.572 GameObjects, 40.210 objetos de escena, 57.103 objetos totales, basura GC del frame 16 KB. Sin picos medidos; **no** se probó en build independiente ni en recorrido sostenido de 20–30 minutos.

---

## 3. Hallazgos priorizados

Leyenda de evidencia: **[OBS]** observado en ejecución · **[LEÍDO]** verificado en código/docs · **[HIP]** hipótesis pendiente de reproducción.

### P0 — bloquean la primera experiencia o pierden progreso

| # | Hallazgo | Evidencia | Estado |
|---|---|---|---|
| E1 | **Spawn tapado por farol.** `Lamp_UrbE_1` a 0,62 m de la cámara ocupa ~25 % central de la pantalla y está sobre la mira. | **[OBS]** Raycast desde la cámara al iniciar: primer impacto a 0,62 m (`Lamp_UrbE_1`). Capturas `review_03_gameplay_spawn.png` (antes) vs `review_08_spawn_corregido.png` (después). | **Corregido** |
| E2 | **Sin onboarding ni objetivo inicial.** `EMPEZAR EN LA CALLE` solo aplica el rasgo y cierra el menú. No se explican `Tab` (celular), `I` (inventario), `M`, `P`/`K`, `F`, `Shift`, `R`, ni el ciclo llamar → estacionar → cobrar. | **[LEÍDO]** `MainMenuOverlayUI.cs:119-127`, `GameBootstrap.StartNewGameWithTrait`, sin claves `tutorial_*`/`onboarding_*` en tablas. | Pendiente |
| E3 | **Claves crudas en el celular:** los SMS de laburitos muestran `[UI_Strings:sms_job_negro_loot_1]`, etc. Faltan las 14 claves `sms_job_*` (y `sms_cabo_sosa_raid_tipoff`, `msg_friend_police_warning`) en `UI_Strings`. | **[LEÍDO]** `StreetJobCatalog.cs:22`, `BurnerPhoneUI.cs:767`, `LocaleService.GetString` devuelve `[tabla:clave]`. | Pendiente |
| E4 | **"Nueva partida" con save existente hereda la partida vieja:** `autoLoadOnStart` carga el save en `Start`; `StartNewGameWithTrait` solo borra el archivo y resetea billetera, rasgo y carpa. Quedan inventario, XP, habilidades, dueños de cuadra, reloj/clima, estrellas, contadores y baúl. | **[OBS]** al iniciar Play Mode con save, antes de tocar "Continuar" el estado ya era Día 2 / HP 85. **[LEÍDO]** `GameBootstrap.cs:203-214, 65-83`. | Pendiente |
| E5 | **Guardar en prisión y recargar te libera gratis** (la sesión carcelaria no se persiste) y durante prisión el guardado pierde `zoneOwners`, `tentState`, `ownedVehicles` y relaciones porque `FindObjectsByType` no ve `CityWorldRoot` desactivado. | **[LEÍDO]** `PrisonSceneJailHandler.cs:59-107`, `GameBootstrap.cs:383-416, 405`. | Pendiente |
| E6 | **HUD desincronizado tras "Continuar":** muestra `Día 1 · Mañana`, `$0` y `Nv 1` aunque el reloj/billetera/progresión restaurados sean otros. | **[OBS]** con save restaurado: reloj Día 2 Mañana y HUD `Día 1 · Mañana`; dinero/nivel también se pisan con los defaults. | **Corregido** (día/bloque/clima/plata/nivel; verificado `Día 2 · Mañana` tras el fix) |

### P1 — fricción alta y continuidad

| # | Hallazgo | Evidencia | Estado |
|---|---|---|---|
| E7 | **El menú principal y la pausa no congelan el mundo:** el reloj avanza (≈4,5 min reales por bloque), dispara eventos y puede activar el KO de fin de día con la pausa abierta; los NPCs siguen. | **[OBS]** reloj pasó de 07:00 a 08:56 en ~100 s con el menú abierto. **[LEÍDO]** `TimeOfDaySystem.Update` no consulta pausa; no hay `Time.timeScale` en el proyecto. | Pendiente |
| E8 | **El prompt de interacción queda pegado sobre paneles:** con inventario/celular/pausa abiertos, el raycaster limpiaba su estado sin publicar el ocultamiento. | **[LEÍDO]** `InteractionRaycaster.cs:58-66`. | **Corregido** + test |
| E9 | **Prompt de guía duplica la tecla:** `[LMB] Mantener [LMB]: Dale`. | **[LEÍDO]** `ParkingGuideController.cs:183,264,268` + `MinimalHudController.cs:775`. | **Corregido** |
| E10 | **Leyenda del celular dice `[1–5] Acceso rápido`** cuando hay 6 slots y 6 teclas. | **[LEÍDO]** `BurnerPhoneUI.cs:680`. | **Corregido** |
| E11 | **`WeatherSystem` destruido seguía suscrito al `EventBus`**, rompiendo cada cambio de inventario posterior con `MissingReferenceException` (causa del fallo de suite). | **[OBS]** fallo de suite en línea base; stack en `WeatherSystem.ApplyCurrentWeather`. | **Corregido** + test |
| E12 | **Dormir no restaura hambre ni sed:** `Sleep()` solo toca Energía, Estamina, Vejiga e Intestino. Con las tasas actuales (0,08/s y 0,11/s) el Día 1 termina con Hambre ≈ 23 y Sed 0; en ola de calor la sed se vacía en ~7,6 min. | **[LEÍDO]** `SurvivalState.cs:69-75`, `SurvivalConfig.asset`. Verificado que la estamina sí se regenera (14/s, 6/s con poca energía), a diferencia del review de diciembre 24. | Pendiente |
| E13 | **El autosave al dormir depende del orden de suscriptores** del `EventBus`: si `GameBootstrap` corre antes que `TimeOfDaySystem`/`WeatherSystem`, guarda día/hora/clima viejos. | **[LEÍDO/HIP]** `GameBootstrap.cs:255-258`, `EventBus.cs:51-53`. | Pendiente |
| E14 | **Save corrupto no cae a `.bak`/`.tmp` y "Continuar" falla en silencio:** `HasSave()` da true con archivos inválidos; `OnContinueClicked` ignora el retorno. | **[LEÍDO]** `SaveManager.cs:61-64,82-112`, `MainMenuOverlayUI.cs:101-109`. | Pendiente |
| E15 | **No se persiste:** posición del jugador (siempre reaparece en el spawn), mejoras de carpa (`HasExtraStash/HasPadlock/HasMattress`), efectos de estado activos (resaca, olor, frío), reputación de cuadra, eventos activos, trabajos callejeros, sesión de prisión ni progreso parcial de hitos. | **[LEÍDO]** `SaveDataDTOs.cs:68-120`, `GameBootstrap.SaveCurrentState/LoadCurrentState`. | Pendiente |
| E16 | **Continuar con Ex-Boxedor cura +20 HP** (orden rasgo/progreso y recálculo de MaxHealth). | **[LEÍDO]** `GameBootstrap.cs:515-525`, `ProgressionRuntime.cs:143-166`. | Pendiente |
| E17 | **Después de "Continuar" no hay trabajos callejeros activos** hasta el próximo cambio de bloque. | **[LEÍDO]** `GameBootstrap.cs:203-214` retorna antes de `TriggerInitialRotation`. | Pendiente |
| E18 | **Cargar la hora directo en el reloj deja tiendas y sistemas fuera de bloque:** `Clock.SetTime` no publica `TimeBlockChangedEvent` ni actualiza `UpdateShops()`. | **[LEÍDO]** `GameBootstrap.cs:506-510`. | Pendiente |
| E19 | **Conflictos de input durante la guía manual:** se pueden abrir celular/inventario/tienda con la guía activa y la guía sigue leyendo mouse/teclado; se puede limpiar, rayar o montar vehículo durante la guía; `F` dispara a la vez ganzúa y empujón/asalto; cerrar el celular tras una guía puede dejar la pausa suprimida para siempre. | **[LEÍDO]** `ParkingGuideController.cs:223-279`, `BurnerPhoneUI.cs:178-180,221-234`, `MeleeCombatController.cs:132,142-147`, `VehicleBreakInController.cs:406-413`, `WindshieldZone.cs:49-56`. | Pendiente |
| E20 | **Rayar auto exige mantener `F` 2,5 s sin prompt, sin barra y sin sonido** hasta completar. | **[LEÍDO]** `CarKeyingController.cs:82-114`, `CarKeyingProgress.Progress01` sin consumidores. | Pendiente |
| E21 | **El broker de zona usa el prompt como toast de error** (`toast_zone_purchase_failed`) y queda pegado. | **[LEÍDO]** `ZoneBrokerInteractable.cs:41-52`. | Pendiente |
| E22 | **Audio:** cada cobro suena dos veces (dinero + estacionamiento); todo el SFX es 2D (`spatialBlend = 0`); sin límite de voces ni cooldown; ambiente a 0,075; loop de 6 s con trino fijo cada 6 s; comprar/comer/fumar/recoger/forzar autos sin sonido; sin audio de lluvia; `enableProceduralAudio` arranca en `false` en código. | **[LEÍDO]** `AudioManager.cs:47,59,98,110-129,290`, `AudioCueRouter.cs:27-61`, `DiegeticRadio.cs:32-63`. | Pendiente |
| E23 | **Localización incompleta (ES/EN):** selector de rasgos, celular (títulos, clima como `Clear`/`Rain`, "Día n"), inventario/carpa, ganzúa, blackjack, tragamonedas, Modo Dios, minimapa (`TUS CALLES`) y overlay de estacionamiento quedan en español; el idioma no se persiste. | **[LEÍDO]** `MainMenuOverlayUI.cs:215-218,246-266`, `BurnerPhoneUI.cs:549-680`, `InventoryPanelUI.cs:494-530`, `LockpickHudUI.cs:327`, `TopDownMinimapUI.cs:214`, `LocaleService.cs:24`. | Pendiente |
| E24 | **IDs técnicos visibles:** `WEAPON`, `LEGAL`, `CARPA`, `Clear`, `ParkCars`, `Slacking`, `Unknown`, IDs de zona en botones, `Lat 0.00m · Áng 0.0°`. | **[LEÍDO]** `InventoryPanelUI.cs:863`, `BurnerPhoneUI.cs:555,708,741,978`, `ExternalFirstPersonParkController.cs:466`. | Pendiente |
| E25 | **Un solo toast sin cola:** dos eventos en el mismo frame se pisan; vender varios ítems dispara N toasts y se ve uno; el toast de accidente se repite al consumir. | **[LEÍDO]** `MinimalHudController.cs:654-676,333-338`, `ShopInteractable.cs:175-189`. | Pendiente |
| E26 | **Movimiento/cámara:** salto del headbob al cruzar el umbral de velocidad (hasta 2,8–4,8 cm en un frame); aceleración/frenado casi instantáneos (~62 ms); sin opción de sensibilidad ni invertir Y. | **[LEÍDO]** `FirstPersonController.cs:224-231,261-288`. | Pendiente |
| E27 | **Recompensa poco interpretable:** el toast de estacionamiento no avisa cuando el dueño rata no paga ($0) ni desglosa multiplicadores; sin toast de `+XP`; las habilidades no muestran descripción; hitos genéricos; un evento urbano que expira sin participación da +60 XP. | **[LEÍDO]** `MinimalHudController.cs:471-494,707-719`, `BurnerPhoneUI.cs:832-886`, `ProgressionRuntime.cs:241-266`. | Pendiente |
| E28 | **Menú/pausa:** "Nueva partida" borra el save sin confirmación; "Nueva partida" desde pausa recarga sin selector de rasgo y deja estáticos sucios; "Guardar y salir" cierra aunque falle el guardado; no hay autosave al cerrar ni aviso de guardado al dormir. | **[LEÍDO]** `MainMenuOverlayUI.cs:119-127`, `PauseMenuUI.cs:204-235`, `GameBootstrap.cs:233-258`. | Pendiente |

### P2 — menores y opcionales

| # | Hallazgo | Evidencia |
|---|---|---|
| E29 | Minimapa redibuja su textura cada 1 s sin POIs; texto fijo en español. | **[LEÍDO]** `TopDownMinimapUI.cs:214,227-231` |
| E30 | Paneles de supervisión y Modo Dios con estilo plano distinto al resto; botones sin estado hover/pressed; panel de supervisión queda abierto si empieza una pelea; botón "Sin otra cuadra" clickeable sin efecto. | **[LEÍDO]** `WorkerSupervisionPanelUI.cs:238-287`, `GodModePanelUI.cs:106-179`, `ShopPanelUI.cs:534-537` |
| E31 | Modo Dios se superpone a la tarjeta de pausa en 4:3. | **[LEÍDO]** `GodModePanelUI.cs:104-114`, `PauseMenuUI.cs:125-130` |
| E32 | Paneles centrales sin fondo modal (tienda, inventario, blackjack, tragamonedas). | **[LEÍDO]** `ShopPanelUI.cs:379-396`, `InventoryPanelUI.cs:411-428` |
| E33 | El mapa `OnFoot` no tiene bindings de gamepad (solo teclado/mouse). | **[LEÍDO]** `InputSystem_Actions.inputactions:1022-1047` |
| E34 | 15 warnings de API obsoleta en appliers de pulido. | **[OBS]** consola de Unity |

### Hallazgos descartados en la verificación (no vigentes)

- **Textos corruptos de localización** ("tem vendido", "Auto salvado"): el archivo actual tiene `"Ítem vendido"` y `"¡Auto salvado! +${0}"` correctos (`UI_Strings_es.asset:562,646`). No se reporta.
- **Estamina que nunca se regenera**: ya no ocurre; `SurvivalState.Tick` regenera 14/s (6/s con Energía < 20).
- **`EventBus` sin aislamiento de excepciones**: ya tiene try/catch por handler (`EventBus.cs:56-63`).

---

## 4. Correcciones implementadas

| # | Archivo(s) | Cambio | Por qué | Antes → Después | Verificación |
|---|---|---|---|---|---|
| C1 | `Assets/_Project/Scenes/Neighborhood_01.unity` | Posición inicial del `Player`: `(-40.4, 0.26, 26.0)` → `(-40.4, 0.26, 27.6)` (mismo yaw 90°). | El farol `Lamp_UrbE_1` (`x=-39.6, z=26.0`) quedaba a 0,62 m sobre la mira. Corrimiento de 1,6 m por el mismo eje de vereda; conserva cuadra, orientación y vista. | Primer impacto hacia adelante: 0,62 m (poste) → 14,4 m (fachada). Capturas `review_03` vs `review_08`. | Play Mode: raycast + captura. |
| C2 | `Assets/_Project/Gameplay/World/WeatherSystem.cs` | `OnDestroy()` llama a `UnsubscribeEvents()`; los handlers `HandleInventoryChanged`/`HandlePlayerSlept` se auto-depuran si el componente ya fue destruido (`this == null` → unsubscribe y return). | `Configure()` suscribe aunque el componente esté deshabilitado y `OnDestroy` no desuscribía: el `EventBus` estático quedaba con un handler muerto y cada `InventoryChangedEvent` posterior lanzaba `MissingReferenceException` (EditMode) y en runtime tras destruir el sistema. | Falla reproducida en suite (`QuickFineJail...`) → 0 fallas por este motivo. | Test nuevo `WeatherSystem_OnDestroy_UnsubscribesFromEventBus`. |
| C3 | `Assets/_Project/Gameplay/Player/InteractionRaycaster.cs` | Cuando `IsMovementLocked` es true, llama `EvaluateTarget(null)` en lugar de limpiar el estado a mano. | El prompt de interacción quedaba dibujado sobre inventario, celular o pausa porque nunca se publicaba el `InteractionPromptEvent(false)`. | Prompt visible sobre panel → se oculta al bloquear movimiento (y se resetea el cache para volver a mostrarlo al cerrar). | Test nuevo `Update_WhenMovementLocked_PublishesPromptHidden_AndClearsTarget`. |
| C4 | `Assets/_Project/Gameplay/Parking/ParkingGuideController.cs` | `.KeyHint` de los 3 prompts de guía pasa a `"RMB/Esc: Salir"`. | El texto localizado ya incluye `[LMB]`/`[Espacio]`; el hint duplicaba la tecla (`[LMB] Mantener [LMB]: Dale` y `[Space] Soltar / [Espacio]: ¡PARÁ!`). | `[LMB] Mantener [LMB]: Dale` / `[Space] Soltar / [Espacio]: ¡PARÁ!` → `[RMB/Esc: Salir] Mantener [LMB]: Dale` / `[RMB/Esc: Salir] Soltar / [Espacio]: ¡PARÁ!`. | Lectura de `MinimalHudController.RefreshPromptText` (`$"[{hint}] {localized}"`). |
| C5 | `Assets/_Project/UI/BurnerPhoneUI.cs` | Leyenda del home: `[1–5] Acceso rápido` → `[1–6]`. | El HUD tiene 6 slots/teclas `Hotbar1..6` y la leyenda decía 5. | Texto corregido. | Lectura. |
| C6 | `Assets/_Project/UI/MinimalHudController.cs` | Nuevo `RefreshFromRuntime()`: relee reloj, clima, billetera y progresión vivos y refresca `DayBlockText`/`MoneyText`/`LevelXpText`. | Al "Continuar" la restauración no publica `TimeBlockChangedEvent`/`MoneyChangedEvent`/`XpGainedEvent`; el HUD quedaba con Día 1, `$0`, `Nv 1`. | Con save (Día 2): `Día 1 · Mañana` → `Día 2 · Mañana · Despejado`. | Play Mode: `HUD DayBlockText` leído tras "Continuar". |
| C7 | `Assets/_Project/UI/MainMenuOverlayUI.cs` | `CloseMainMenu()` llama `hud.RefreshFromRuntime()`. | Cierra el flujo iniciado en C6 tanto para "Continuar" como para "Nueva partida". | — | Play Mode. |
| C8 | `Assets/_Project/Gameplay/AI/PoliceAI.cs` | `ResetGlobalHarassCooldownForTest()` también resetea `_lastIllegalParkPenaltyFrame`/`_lastIllegalParkPenaltyZone`. | Evita el falso negativo de `Hito19_PoliceFriskGlobalCooldown_AndIllegalParkingConsequence` cuando dos corridas de EditMode caen en el mismo `Time.frameCount`. | 1 fallo intermitente en suite → 2 corridas seguidas 474/474. | Suite EditMode. |
| C9 | Tests: `Assets/_Project/Tests/EditMode/World/WeatherSystemTests.cs`, `.../Player/InteractionRaycasterTests.cs` | 2 tests de regresión nuevos. | Fijar C2 y C3. | — | Ambos PASS. |

No se agregaron funcionalidades ni se tocó el pulido visual de los barrios. Los cambios de `.mat` y `EditorSettings.asset` que Unity reescribió durante las corridas se restauraron a HEAD.

---

## 5. Pendientes recomendados (por orden de impacto)

1. **Onboarding mínimo (E2, P0, esfuerzo bajo):** al confirmar partida nueva, mostrar una tarjeta/toast de una sola vez con el ciclo y las teclas: `"Llamá autos con [E] → guiá/estacioná → cobrá. [Tab] Celular · [I] Inventario · [Esc] Pausa"`. Sin sistema de tutorial nuevo; reusar toast/HUD. Alternativa: agregar un panel de controles al menú de pausa leyendo las acciones del input asset.
2. **"Nueva partida" limpia (E4, P0, esfuerzo medio):** no auto-cargar en `GameBootstrap.Start`; cargar solo desde "Continuar". Si se mantiene el autoload, recargar la escena al confirmar nueva partida (reseteando estáticos: `ZoneAcquisitionService`, `StartingTraitApplier`, `_sessionStarted`) y pedir confirmación si existe save.
3. **Claves de SMS faltantes (E3, P0, esfuerzo bajo):** agregar las 14 `sms_job_*` + `sms_cabo_sosa_raid_tipoff` + `msg_friend_police_warning` a `UI_Strings` ES/EN y un test que valide que toda clave usada por `StreetJobCatalog` exista.
4. **Congelar el mundo en menú y pausa (E7, P1, esfuerzo medio):** `Time.timeScale = 0` (con UI en `unscaledDeltaTime`) o un flag compartido que `TimeOfDaySystem`/eventos/NPCs consulten. Evita cambios de bloque, toasts y KO con la pausa abierta.
5. **Persistencia (E5, E12–E16, esfuerzo medio/alto):** bloquear guardado en prisión (o persistir la sesión), guardar posición del jugador, mejoras de carpa, efectos activos, reputación de cuadra, trabajos/eventos; restaurar al despertar hambre/sed (p. ej. piso 55) o evitar el arranque del Día 2 en 0; autosave diferido al final del frame tras dormir; `TryLoad` que caiga a `.tmp`/`.bak` y "Continuar" que muestre error si falla.
6. **Conflicto de inputs en guía manual (E19, P1, esfuerzo medio):** bloquear apertura de celular/inventario/tienda/limpieza/rayado/montaje mientras `ParkingGuideController.IsGuiding || IsBusy`; y que `MeleeCombatController` ceda `ContextCrime` cuando hay ganzúa activa.
7. **Feedback de interacción (E20, E21, E27, P1):** prompt + barra para rayar auto; usar toast real en el broker; avisar pago rechazado (`No te quiso pagar`) y mostrar delta de plata; `+XP` y descripción de habilidades.
8. **Audio (E22, P1):** un solo dueño del sonido de cobro, pool con tope de voces, volúmenes relativos, sonidos faltantes en comprar/comer/lluvia, `enableProceduralAudio = true` por defecto.
9. **Localización (E23–E24, P1):** mover literales a claves ES/EN y persistir idioma en `PlayerPrefs`; tabla enum→clave para clima, categorías, estados de empleado y confianza. **No** tocar las tablas a mano sin test de claves.
10. **Opcionales (P2):** cola de toasts, suavizado de headbob, opciones de sensibilidad/invertir Y, bindings de gamepad en `OnFoot`, limpiar warnings `CS0618` de appliers.

---

## 6. Pendientes manuales (requieren operador humano)

- Recorrido de 10 minutos como jugador nuevo con mouse/teclado real: confirmar si con el spawn corregido se descubre el cartel de estacionamiento y el prompt `[E/R] Llamar auto`, y si con el onboarding propuesto alcanza.
- Prueba auditiva: solapamiento de sonidos de cobro, niveles del ambiente vs SFX, fatiga del loop de 6 s, radio diegética a distancia.
- Ciclo completo de guardado/carga con partida avanzada (ítems, carpa mejorada, efectos, trabajos, día 4 noche) y con archivo de save corrupto.
- "Nueva partida" desde el menú con save existente y desde pausa (estáticos + rasgo).
- Sesión prolongada 20–30 minutos con cambios de horario y clima (memoria, acumulación de mensajes, estabilidad de FPS).
- Build independiente Windows: medir FPS/frame time sostenido y tirones al cambiar de barrio (fuera del Editor).
- Prueba de guardar estando preso y recargar.
- Revisar mapa/minimapa a ojo en los 4 barrios con la nueva posición de spawn solo afecta a Urbano (cuadra 1).

---

## 7. Recomendación de cierre de fase

**Cerrar la fase de review integral con las correcciones C1–C9 aplicadas**, dejando documentados los pendientes P0/P1. La experiencia queda claramente mejor en lo verificable (spawn, HUD consistente al continuar, sin excepción de `WeatherSystem`, prompts que no se pegan ni duplican tecla, suite 474/474 + PlayMode 1/1), pero **no está lista para un jugador nuevo sin operador que lo guíe** hasta resolver el onboarding (E2), "Nueva partida" limpia (E4) y los SMS con claves crudas (E3), que son los tres arreglos de mayor impacto y menor esfuerzo. El resto (persistencia ampliada, pausa real, audio, localización) puede ir en una fase de pulido de experiencia posterior.

---

## 8. Segunda pasada — cierre de hallazgos con subagentes (misma fecha)

Se despacharon 6 subagentes en paralelo con archivos 100% disjuntos (bootstrap/guardado, menú-pausa-HUD, localización-paneles, interacción-conflictos, audio, movimiento-cámara), seguidos de una revisión independiente (`reviewer`, modelo distinto al implementador) y de la integración/validación central.

### 8.1 Estado final de los hallazgos

| # | Estado | Nota |
|---|---|---|
| E1 spawn tapado | **Corregido** (1ª pasada) | `review_03` vs `review_08` |
| E2 onboarding | **Corregido** | `MinimalHudController.ShowOnboardingHint()` al confirmar partida nueva, bilingüe, 7 s, encolado como crítico. Verificado en Play Mode: mostró el texto correcto |
| E3 claves SMS | **Corregido** | 12 `sms_job_*` + `sms_job_completed` + `sms_cabo_sosa_raid_tipoff` + `msg_friend_police_warning` en ES/EN; `ReviewLocalizationKeysTests` valida las claves |
| E4 nueva partida limpia | **Corregido** | Sin autoload en `Start`; `StartNewGameWithTrait` resetea estáticos, progreso, inventario/efectos, zonas, empleados, trabajos, estrellas, reloj/clima, eventos activos y tent state (verificado en Play Mode: día 1, ExBoxer 120 HP, save borrado) |
| E5 guardar en prisión | **Corregido** | `SaveCurrentState` devuelve false en prisión; guardado/restauración con `FindObjectsInactive.Include` |
| E6 HUD al continuar | **Corregido** (1ª pasada) | `RefreshFromRuntime()`; verificado `Día 2 · Mañana` tras Continuar |
| E7 pausa/menú no congelan | **Corregido** | `Time.timeScale = 0` en menú y pausa, restaurado al cerrar/OnDisable/recarga; toasts con `unscaledDeltaTime`. Verificado `timeScale=0` con menú abierto y reloj detenido |
| E8 prompt sobre paneles | **Corregido** (1ª pasada) | + test |
| E9 guía duplica tecla | **Corregido** (1ª pasada) | hints `RMB/Esc: Salir` |
| E10 leyenda `[1–5]` | **Corregido** (1ª pasada) | `[1–6]` |
| E11 leak `WeatherSystem` | **Corregido** (1ª pasada) | + test |
| E12 dormir sin hambre/sed | **Corregido** | `Sleep()` piso 55 de hambre y sed |
| E13 autosave por orden de suscriptores | **Corregido** | `_savePending` + guardado en `LateUpdate`; autosave en `OnApplicationQuit`/`OnApplicationPause(true)` sólo con sesión iniciada |
| E14 save corrupto / Continuar mudo | **Corregido** | `TryLoad` cae a `.tmp` y `.bak`; `OnContinueClicked` muestra "No se pudo cargar la partida" y no cierra |
| E15 persistencia | **Corregido** | Posición/rotación del jugador, mejoras de carpa, efectos activos con tiempo restante, reputación de cuadra, eventos activos, trabajos activos, progreso parcial de hitos (`milestoneProgress`), contadores de trabajos (`streetJobsCompletedCount`/`streetJobsExpiredCount`) y mensajes del celular (`phoneMessages`, tope 40) con estado compartido en `GameBootstrap.PhoneState` y sincronización de badge vía `PhoneMessagesRestoredEvent` |
| E16 ExBoxer cura +20 HP | **Corregido** | `RestoreProgressForLoad` + statics aplicados antes de progresión |
| E17 trabajos vacíos al continuar | **Corregido** | `TriggerInitialRotation` con día/bloque restaurados y trabajos persistidos |
| E18 hora restaurada no actualizaba tiendas | **Corregido** | `TimeOfDaySystem.RestoreClock(day, hour)` |
| E19 conflictos de input | **Corregido** | `TickGuide` ignora input con panel abierto y deduplica prompt; raycaster bloquea E durante `IsBusy`; guards en limpieza/rayado/montaje/melee con ganzúa; valet captura y restaura estado; BurnerPhone/Inventory no abren durante guía |
| E20 rayar auto sin prompt | **Corregido** | Prompt `prompt_scratch_car` con `%` de progreso deduplicado; texto EN corregido ("Scratch car") |
| E21 broker pega error | **Corregido** | Error 1,8 s con `WaitForSecondsRealtime` y restauración/ocultamiento del prompt |
| E22 audio | **Corregido** | Dedupe de cobro por frame (mismo dueño), pool 3D con tope 12 voces, cooldown 80 ms, pitch por voz, ambiente 0,16 con loop 12 s y crossfade, lluvia procedural, radio retoma, compra/consumo/forzado con sonido, `enableProceduralAudio` default true (en escena ya era True) |
| E23/E24 localización e IDs | **Corregido** | 163 claves nuevas ES/EN; pantallas localizadas y refresco al cambiar idioma; categorías/clima/estados/zonas localizados; idioma persistido en `PlayerPrefs` (`cc_locale`, solo en Play Mode/build) |
| E25 toasts | **Corregido** | Cola FIFO con tope 8, críticos protegidos, colapso de repetidos, `unscaledDeltaTime`; fallback de locale para eventos tempranos (clave cruda `toast_phone_message` detectada y corregida en integración) |
| E26 movimiento/cámara | **Corregido** | Headbob con peso interpolado y frecuencia por velocidad real; pasos por desplazamiento real; aceleración/frenado 20/22,5 m/s² (~0,23 s caminando); sensibilidad e invertir Y vía `PlayerPrefs` + controles en pausa |
| E27 recompensas | **Corregido** | +XP toast, aviso de punto de habilidad, hito con título real, descripción de habilidades, XP de evento gateado por ganancia, `ValetCompletedEvent.XpAwarded` respetado en `ProgressionRuntime` (con fallback a `config.XpValet` si es 0; `ProgressionAndXpTests` alineado), aviso de dueño rata que no paga (`$0`) y desglose de multiplicadores activos (`Chaleco ×1.2`, `Hab.`, `Evento`, `Doble fila`) en `MinimalHudController` |
| E28 menú/pausa | **Corregido** | Confirmación de nueva partida con save, "Guardar y salir" valida guardado, nueva partida desde pausa resetea estáticos y vuelve al selector de rasgo |
| E29–E34 (P2) | **Parcial** | Minimapa sin redibujado cada 1 s y localizado; supervisión cierra en pelea y con hover; Modo Dios rediseñado a 560 y estilo redondeado; backdrops modales en Shop/Inventory/Blackjack/Slot; botón "Sin otra cuadra" deshabilitado; fila de venta "c/u" y feedback de compra. Pendientes: bindings de gamepad en `OnFoot`, warnings `CS0618` de appliers, textos/POIs del minimapa |

### 8.2 Hallazgos del `reviewer` corregidos en integración

1. **Toasts congelados en pausa:** `MinimalHudController.Update` pasó a `Time.unscaledDeltaTime`.
2. **Nueva partida no limpiaba eventos de ciudad:** `CityEventSystem.ResetForNewGame()` llamado desde `StartNewGameWithTrait`.
3. **Broker podía dejar el error pegado:** `RestorePrompt` publica ocultamiento cuando no hay raycaster activo ni otro objetivo.
4. **Dedupe de cobro de 150 ms silenciaba transacciones distintas:** ahora deduplica por frame (misma transacción) y no por ventana de tiempo.
5. **Pausa podía quedar visible al reanudar:** `FirstPersonController.ResumeFromPause()` publica siempre `PauseToggledEvent(false)`.

### 8.3 Evidencia final

- **Compilación:** 0 errores. Consola: 0 errores; warnings `CS0618` preexistentes de appliers de pulido.
- **EditMode:** **496/496** (474 previos + 16 tests de 2ª pasada + 6 tests de cierre E15/E27 en `Assets/_Project/Tests/EditMode/Review/`: persistencia/reloj/efectos/hitos/contadores/SMS, recompensas valet/rata/desglose, audio, movimiento, localización, y los 2 de la 1ª pasada).
- **PlayMode:** **1/1**.
- **Aislamiento de tests corregido:** `Hito13/SceneVisualSwapIntegrityTests` abría `Neighborhood_01` con `OpenSceneMode.Single` y la dejaba cargada para el resto de la suite (sus 9 `StreetZone` contaminaban `EventCrowdAndTrafficSurgeTests`). Ahora abre aditivo y cierra en `finally`, sin cambiar sus assertions. Las dos corridas completas pasan de forma determinista.
- **Verificación en Play Mode (escena `Neighborhood_01`):**
  - Menú abierto: `Time.timeScale = 0`, reloj detenido en 07:00, Día 1 (sin autoload).
  - `Continuar`: `loadOk = true`, `timeScale = 1`, Día 2 07:00, HUD `Día 2 · Mañana · Despejado`, `$0`, `Nv 1 · 0 XP`.
  - `Nueva partida` (con save): borra save, Día 1, `maxHealth = 120` con Ex-Boxer, `timeScale = 1`, onboarding `"Llamá autos con [E] → guialos o estacionalos → cobrá. [Tab] Celular · [I] Inventario · [Esc] Pausa"` mostrado y localizado. Save del usuario respaldado y restaurado tras la prueba.
  - `AudioManager.enableProceduralAudio` serializado en escena: `True`.
- **Pendientes manuales:** los de §6 siguen vigentes (prueba humana de 10 min con onboarding nuevo, prueba auditiva, sesión de 20–30 min con guardado/carga ampliados, build independiente Windows, guardar en prisión).

### 8.4 Recomendación actualizada

**Fase lista para cerrar.** Los tres bloqueantes de primera experiencia (spawn, onboarding, nueva partida limpia + SMS legibles) están corregidos y verificados en ejecución, la pausa congela el mundo de verdad, el guardado conserva lo que el jugador construye y la suite quedó determinista en verde. Lo que resta es pulido menor/opcional y validación con operador humano + build real.

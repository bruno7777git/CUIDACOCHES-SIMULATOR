# 06 — Arquitectura Unity 6, Convenciones de Código y Hooks de Fase 2

> **Módulos Unity:** `Assets/_Project/Core/`, `Assets/_Project/Save/` y estructura global del repositorio  
> **Stack verificado en el proyecto actual:** Unity 6, URP `17.7.0`, Input System `6.7.0`, uGUI `2.7.0`, módulos Physics, AI, Audio, Animation, Vehicles

---

## 1. Estructura de Carpetas del Proyecto (`Assets/_Project/`)

Todo lo propio del juego vive aislado bajo `Assets/_Project/` para nunca mezclarse con paquetes externos ni el template `TutorialInfo`:

```text
Assets/
└── _Project/
    ├── Core/                  # EventBus, GameBootstrap, ServiceLocator liviano, Interfaces compartidas
    ├── Player/                # FirstPersonController, InteractionRaycaster, HandVisuals, CameraEffects
    ├── Parking/               # StreetZone, CurbSpaceManager, ParkingGuideController, VoiceCommandAdapter, WindshieldCleaner, CarKeying
    ├── Vehicles/              # TrafficSpawner, CarAIController, ValetDriveController, PlayerPoorVehicleController
    ├── Survival/              # PlayerSurvivalSystem, ExcretionSystem, AddictionSystem, StatusEffectManager
    ├── Economy/               # WalletSystem, ShopController, InventoryHotbar, ScavengingSpawner
    ├── Camp/                  # CampTentController, TentPlacementValidator, TentStash
    ├── AI/                    # NpcBrain, PerceptionSensor, PoliceAI, CuidacochesAI (dinámico Rival/Neutral/Amigo), DriverFootAI
    ├── Combat/                # MeleeCombatController, Damageable, KnockdownRagdoll, PlayerKoHandler
    ├── Crime/                 # CrimeWitnessSystem, QuickFineJailHandler (IJailFlowHandler)
    ├── World/                 # TimeOfDaySystem, WeatherSystem, CityEventSystem, StoreRobberyEvent
    ├── Progression/           # ProgressionSystem, SkillTreeManager, MilestoneTracker
    ├── Save/                  # SaveManager, SaveDataDTOs, JsonFileStorage
    ├── UI/                    # MinimalHudController, InteractionPromptView, BurnerPhoneUI, SkillTreeUI, ShopUI
    ├── Audio/                 # AudioManager, SurfaceImpactSounds, DiegeticRadio
    ├── Localization/          # StringTables (UI, Items, Barks, Events, Skills) y LocaleSelector (ES / EN)
    ├── ScriptableObjects/     # Instancias .asset organizadas por subcarpeta (Items, Drivers, Weather, Events, Skills, Zones)
    ├── Prefabs/               # Prefabs desacoplados: GameplayRoot + VisualModel hijo intercambiable
    ├── Art/                   # Materiales URP, shaders simples (suciedad vidrio), modelos 3D, animaciones
    └── Scenes/                # Boot.unity, MainMenu.unity, Neighborhood_01.unity
```

---

## 2. Principios de Arquitectura C# (Para Programar Rápido y Limpio)

### 2.1 Assembly Definitions (`.asmdef`) `[Propuesta del desarrollador]`
Separar en ensamblados livianos para compilación rápida y evitar dependencias circulares:
- `Cuidacoches.Core` (interfaces, eventos, structs, enums — sin dependencias hacia gameplay).
- `Cuidacoches.Data` (ScriptableObjects de datos puros).
- `Cuidacoches.Gameplay` (todos los sistemas de juego, dependen solo de `Core` y `Data`).
- `Cuidacoches.UI` (lee estados y escucha eventos de `Core`/`Gameplay`; el gameplay nunca depende de UI).
- `Cuidacoches.Editor` (herramientas de editor para pintar slots de estacionamiento y validar SOs).

### 2.2 Comunicación por Bus de Eventos Tipado (`GameEvents`)
En lugar de que `CarKeying` conozca directamente a `PoliceAI`, `ProgressionSystem` y `HudController`, emite eventos de valor (`struct`) en `EventBus`:
- `ParkingCompletedEvent(zoneId, grade, tip, isIllegal)`
- `WindshieldCleanedEvent(carId, paidTip, wasInsulted)`
- `CrimeCommittedEvent(crimeType, position, culprit, visibilityRadius, culpritMasked)`
- `PlayerNeedCriticalEvent(needType, value)`
- `PlayerKnockedOutEvent(attackerId, stolenCash, stolenItemsCount)`
- `PlayerArrestedEvent(fineAmount, confiscatedCount, hoursLost)`
- `TimeBlockChangedEvent(dayNumber, timeBlock)`
- `WeatherChangedEvent(weatherType)`
- `CityEventStartedEvent(eventId, zoneId)`
- `LevelUpEvent(newLevel, skillPoints)`
- `TentThreatenedEvent(tentPosition, attackerId)`

### 2.3 Separación Lógica vs. Visual (Swap de Modelos 3D sin Dolor)
Todo prefab interactuable (auto, policía, cuidacoches, carpa, vehículo de pobre, ítem) sigue la jerarquía:
```text
Car_Sedan_01 (Root: Collider, Rigidbody, CarAIController, ParkingTarget, WindshieldZone)
└── Visuals  (Solo mallas 3D, luces, Animator — 100% intercambiable)
```
Esto permite implementar y jugar el **100% de las mecánicas con modelos geométricos simples/ProBuilder** y luego reemplazar `Visuals` por modelos "medios boludos" finales sin reescribir una sola línea de C#.

---

## 3. Input System (`InputSystem_Actions.inputactions`)

Se aprovecha el asset `Assets/InputSystem_Actions.inputactions` ya instalado (`com.unity.inputsystem 6.7.0`) organizado en **Action Maps** limpios que se activan según el contexto:

| Action Map | Acciones principales `[Propuesta del desarrollador]` |
|---|---|
| `OnFoot` | `Move (WASD)`, `Look (Mouse)`, `Sprint (Shift)`, `Jump (Space)`, `Interact (E)`, `PrimaryAction (LMB: golpear / llamar / dale)`, `SecondaryAction (RMB: bloquear / cancelar)`, `ContextCrime (Hold F: rayar / empujar)`, `Pee (P)`, `Poop (Hold K)`, `Hotbar (1-6 / Scroll)`, `TogglePhone (Tab)` |
| `ParkingGuide` | Comparte movimiento a pie + `BeckonHold (LMB)`, `StopSignal (Release LMB / Space)` + puente opcional `IVoiceCommandProvider` |
| `WindshieldClean` | `ScrubMove (Mouse Delta)`, `ExitClean (RMB / Esc)` |
| `Driving` | `ThrottleBrake (W/S)`, `Steer (A/D)`, `Handbrake (Space)`, `Horn (H)`, `StealAshtray (F)`, `ExitVehicle (E)` |
| `PhoneUI` | Navegación limpia con cursor liberado, `ClosePhone (Tab / Esc)` |

---

## 4. Sistema de Guardado (`SaveSystem`)

- **Formato:** JSON serializado en `Application.persistentDataPath/saves/slot_X.json` con campo `saveVersion: 1` para migraciones futuras.
- **Cuándo guarda:**
  - Automáticamente cada vez que **dormís en tu carpa** (inicio de nuevo día).
  - Opción de "Guardar y Salir" desde el menú de pausa (restaura posición segura o junto a tu carpa).
- **Qué persiste (`SaveData`):**
  - Día actual, bloque horario, clima actual y calendario de próximos eventos.
  - Dinero en bolsillo, inventario, equipo desbloqueado, vehículos de pobre comprados (incluyendo posición en el mapa, combustible de la motito y contenido del carrito de supermercado).
  - Nivel, XP, puntos de habilidad y nodos desbloqueados del árbol.
  - Estado de supervivencia, adicciones activas y resacas pendientes.
  - Posición y estado de la carpa (armada/dañada/confiscada), mejoras de carpa y contenido completo del `TentStash`.
  - Diccionario de `RelationshipScore` de todos los cuidacoches NPC y estado de `StreetZone` (dueño, reputación).

---

## 5. Paquetes Adicionales Recomendados en Unity

El proyecto ya trae URP, Input System, uGUI y Physics. Antes de empezar el Hito 1 se deben agregar vía Package Manager:
1. **`com.unity.localization`** *(obligatorio desde Hito 1)*: `LocalizedString` y `StringTables` para Español (`es`) e Inglés (`en`) en todos los ScriptableObjects, UI, barks y diccionarios de voz.
2. **`com.unity.ai.navigation`** *(obligatorio)*: `NavMeshSurface` moderno en Unity 6 para peatones, policía y cuidacoches.
3. **`com.unity.probuilder`** `[Propuesta del desarrollador]`: para bloquear el Barrio V1 rápido en geometría limpia estilo indie.
4. **`com.unity.cinemachine`** *(opcional)*: para transiciones suaves entre a pie, asiento de Valet, bicicleta/motito y efectos de cámara de borrachera/golpes.
5. **Steamworks.NET** *(solo en etapa de publicación Steam, no necesario para el desarrollo base)*.

---

## 6. Orden Recomendado de Implementación (Hitos)

Para programar de forma incremental y tener algo jugable en cada paso:

1. **Hito 1 — Base Jugable, Localización ES/EN y Cuadra 1 (Vertical Slice de Estacionamiento):**
   - `Core` (EventBus), `Localization` (`es`/`en`), `Player` (FPS limpio), `StreetZone` + `CurbSpace` (Cuadra 1 en greybox), autos spawneando, mecánica **"Dale… ¡PARÁ!"** (one-shot), evaluación de propinas y HUD mínimo.
2. **Hito 2 — Oficio Completo (2 modos manuales al inicio + Auto-Park desbloqueable, Semáforo, Limpieza y Venganza):**
   - **Inicio (Nivel 1):** dos opciones manuales — **Valet jugable en 1ra persona** (`[E]`) y **guía manual *"dale… ¡PARÁ!"*** (`[Q]` o auto común). El **Auto-Park rápido (~3 s)** queda listo y **bloqueado por progresión (`autoParkUnlocked = false`)** para desbloquearse con XP/árbol de habilidades. Incluye intersección con **semáforo real (`TrafficLightIntersection`)**, limpieza interactiva de vidrios con mouse y rayado de autos.
3. **Hito 3 — Supervivencia, Mear/Cagar, Adicción Permanente, Carpa y Almacén:**
   - Estadísticas vitales, excreción con chequeo de testigos, colillas/botellas en vereda, adicción permanente y escalable desde Día 1 + buffs/resaca, carpa (dormir + stash + recuperación + dormir sin carpa + guardado JSON) y Almacén de Mala Fama.
4. **Hito 4 — IA Callejera, Violencia Sandbox, Conquista de Cuadras y Policía:**
   - `PerceptionSensor` + `CrimeWitnessSystem`, violencia sandbox sobre todos los NPCs (`Damageable` + ragdoll), `PoliceAI` (acoso regulado, `FriskCheck` en redadas, refuerzos por `PoliceAssault`, arresto V1), `CuidacochesAI` unificado (conquista de Cuadras 2 y 3, invasiones, robo de carpa, amigos para drogarse juntos) y combate melee + KO/robo.
5. **Hito 5 — Barrio Completo, Ciclo, Climas, Eventos y Vehículos de Pobre:**
   - Cuadras 2 y 3 con defensores rivales iniciales, ciclo Mañana/Tarde/Noche, 5 climas, eventos (Boliche, Partido, Recital, Robo en tienda), Feria/Contacto y vehículos de pobre (carrito, patineta, bici, motito con bidón de nafta).
6. **Hito 6 — Progresión, Celular Descartable, Rejugabilidad y Pulido:**
   - Niveles + XP, Árbol de habilidades de 3 ramas, Celular descartable 3D, rasgos de Nueva Partida, pase de arte "modelos medios boludos" y audio final.

---

## 7. Hooks Explícitos para Fase 2 (Sin Implementar en V1)

Estos puntos de extensión quedan diseñados desde el día uno para sumar el futuro sin refactorizar el proyecto:

| Feature Fase 2 | Hook ya previsto en la arquitectura V1 |
|---|---|
| **Pilar 3: Comprar / Robar calles en mapa grande** | `StreetZone` ya maneja propiedad viva en V1 (`zoneId`, `ownerId`, `streetReputation`, `StreetZoneConfigSO`). Escalar a múltiples barrios y compra de calles solo requiere cargar nuevas escenas/prefabs de `StreetZone` + un `TerritoryEconomyController`. |
| **Pilar 3: Contratar cuidacoches NPC** | Los cuidacoches amigos ya tienen `NpcId`, `RelationshipScore` y `NpcArchetypeSO`. `StreetZone` reserva un campo `List<string> assignedWorkerIds` y la interfaz `IStreetIncomeSimulator` para simular ingresos y conflictos en calles secundarias. |
| **Cárcel jugable detallada** | `PoliceAI` no ejecuta la penalización directamente: delega siempre a `IJailFlowHandler.HandleArrest(ArrestContext)`. En V1 se inyecta `QuickFineJailHandler`; en Fase 2 se cambia por `PrisonSceneJailHandler`. |
| **Apuestas clandestinas** | `WalletSystem` expone transacciones etiquetadas (`TransactionSource.Gambling`) y `CuidacochesAI` (en estado Amigo) + `CityEventSO` (especialmente *Día de Partido de Fútbol*) exponen un punto de diálogo/evento extensible para lanzar minijuegos de apuestas callejeras (dados, quiniela trucha, resultado del partido). |
| **Robo de autos (con minijuego de apertura)** | Los vehículos ya comparten `ValetDriveController` y `CrimeType.CarTheft`. Se reserva la interfaz `IVehicleLockpickMinigame` sobre las puertas de autos estacionados (el diseño concreto del minijuego se definirá en Fase 2) para forzar puertas y habilitar conducción robada / desarmadero o venta. |
| **Robo a personas y sistema de Máscara** | `ItemSO` soporta equipo facial (`GearSlot.FaceMask`), `CrimeCommittedEvent` ya transporta `bool culpritMasked`, y `PoliceAI` / `CrimeWitnessSystem` reservan `PlayerRecognitionState`: si robás **sin máscara**, los testigos y la policía te identifican y reconocen mucho más fácil después; si robás **con máscara**, al escapar y sacártela evitás el reconocimiento directo. |

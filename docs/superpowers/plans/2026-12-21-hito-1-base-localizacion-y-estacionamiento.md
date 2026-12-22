# Hito 1 — Base Jugable, Localización ES/EN y Estacionamiento (Cuadra 1) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Construir la base modular de Unity 6 (`.asmdef`, `EventBus`, `Unity Localization ES/EN`, ScriptableObjects y controles FPS) y el vertical slice jugable completo de la Cuadra 1 con Tetris de cordón, guía física *"dale… ¡PARÁ!"* (one-shot), personalidades de conductores, propinas y HUD ultra limpio.

**Architecture:** Separación estricta en 5 ensamblados (`Cuidacoches.Core`, `Cuidacoches.Data`, `Cuidacoches.Gameplay`, `Cuidacoches.UI`, `Cuidacoches.Tests.EditMode`). Toda lógica pura (bus de eventos, cálculo continuo de espacios en cordón, máquina de estados *"dale… ¡PARÁ!"* y evaluador de propinas) vive en clases C# puras sin dependencia de `MonoBehaviour` para validación rápida vía Unity EditMode NUnit, conectada a prefabs desacoplados (`Root` + hijo `Visuals` intercambiable) y a un HUD que solo escucha eventos.

**Tech Stack:** Unity 6, C#, URP `17.7.0`, New Input System `6.7.0`, uGUI `2.7.0`, Unity Test Framework (`NUnit`), `com.unity.localization`, `com.unity.probuilder`, Unity MCP (`run_tests`, `refresh_unity`, `manage_packages`, `manage_scene`).

**Spec:** `docs/specs/00-vision-y-arquitectura.md`, `docs/specs/01-core-loop-estacionamiento-y-vehiculos.md` (§1–3, §8), `docs/specs/05-progresion-habilidades-y-ui.md` (§4), `docs/specs/06-arquitectura-unity-y-roadmap-fase2.md` (§1–3, §5–6).

## Global Constraints

- Motor y plataforma: Unity 6, URP `17.7.0`, Input System `6.7.0`, Windows/Steam.
- Localización obligatoria desde Hito 1: todo texto visible usa `LocalizedString` (`com.unity.localization`) con soporte **Español (`es`)** e **Inglés (`en`)**; cero textos de UI/datos hardcodeados en `MonoBehaviour`.
- Desacoplamiento obligatorio: `Cuidacoches.Gameplay` nunca referencia `Cuidacoches.UI`; toda comunicación cruza `EventBus` (`Cuidacoches.Core`).
- Prefabs desacoplados del arte: todo vehículo/objeto interactuable mantiene jerarquía `Root` (lógica + colliders) → `Visuals` (solo mallas intercambiables).
- Interfaz ultra limpia: retícula de `3–4 px`, prompt contextual breve únicamente al apuntar interactuables, 90%+ de pantalla libre.
- Evaluador de estacionamiento exacto: `0.05 m <= d <= 0.35 m` → `Millimetric` (`1.5x` propina, `+25 XP`); `0.35 m < d <= 0.90 m` → `Good` (`1.0x`, `+12 XP`); `d > 0.90 m` → `Poor` (`0.5x`, `+3 XP`); colisión → `Crashed` (`0` propina, `0 XP`, alarma + puteada).
- Frenado *"dale… ¡PARÁ!"* es **one-shot**: el primer stop tras retroceder compromete la frenada definitiva; solo pausas espontáneas de conductores cautelosos (*Abuela*) permiten volver a hacer seña.
- Hooks de Fase 2 presentes desde Hito 1: `StreetZone` incluye `ownerId`, `streetReputation`, `assignedWorkerIds`; `CrimeCommittedEvent` incluye `bool culpritMasked`; `WalletSystem` etiqueta cada movimiento con `TransactionSource` (incluyendo `Gambling`).
- Regla de repositorio: todos los mensajes de `git commit` se redactan obligatoriamente en **español**.

## Review Focus

- **Trampa de micro-toques en *"dale… ¡PARÁ!"*:** si el jugador suelta y vuelve a apretar LMB tras haber dado la señal de freno para burlar el `brakeDelay` de conductores borrachos/nieve, la sesión debe ignorar nuevas señas de retroceso y completar el frenado comprometido (pinneado en **Task 5**).
- **Doble reserva del mismo hueco de cordón:** si el jugador llama un segundo auto al mismo hueco mientras el primero aún se está alineando, `CurbSpaceSolver` debe rechazarlo por reserva activa para evitar autos superpuestos (pinneado en **Task 4**).
- **Fuga de espacios al irse o expirar un auto:** si un auto estacionado se retira o un auto esperando se va por paciencia agotada/cancelación, su intervalo en `CurbSpaceSolver` debe liberarse siempre para no bloquear la cuadra (pinneado en **Task 7**).
- **Cambio de idioma ES ↔ EN en caliente o clave faltante:** cambiar el locale activo o pedir una clave inexistente en `LocaleService` debe devolver un fallback seguro sin lanzar `NullReferenceException` (pinneado en **Task 2**).
- **Cancelación o destrucción de auto en plena interacción:** si un auto desaparece o deja de ser válido mientras el jugador lo mira o lo guía, `InteractionRaycaster` debe limpiar el prompt y `ParkingGuideController` devolver control limpio al jugador sin quedar bloqueado (pinneado en **Task 6** y **Task 7**).

---

## File Structure

| Archivo | Responsabilidad única |
|---|---|
| `.gitignore` | Reglas estándar Unity (`Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Obj/`, `Builds/`) |
| `Assets/_Project/Core/Cuidacoches.Core.asmdef` | Ensamblado base sin dependencias de gameplay ni UI |
| `Assets/_Project/Core/Events/EventBus.cs` | Bus tipado pub/sub por `struct` con iteración segura ante desuscripciones |
| `Assets/_Project/Core/Events/GameEvents.cs` | Structs de eventos (`ParkingCompletedEvent`, `MoneyChangedEvent`, `CrimeCommittedEvent`, `InteractionPromptEvent`, `DriverBarkEvent`) |
| `Assets/_Project/Core/Types/CoreEnums.cs` | Enums compartidos (`ParkingGrade`, `CurbZoneType`, `CrimeType`, `TransactionSource`, `TimeBlock`) |
| `Assets/_Project/Core/Interfaces/IInteractable.cs` | Contrato de interacción contextual en 1ra persona (`PromptKey`, `CanInteract`, `Interact`) |
| `Assets/_Project/Core/Localization/LocaleService.cs` | Servicio C# puro (`ILocaleTableLookup` + `LocaleService`) para cambiar idioma `es`/`en` y resolver claves con fallback seguro |
| `Assets/_Project/Gameplay/Core/UnityLocalizationLookup.cs` | Adaptador runtime que conecta `LocaleService` con `LocalizationSettings.StringDatabase` |
| `Assets/_Project/Localization/Tables/*` | StringTables Unity Localization (`UI_Strings`, `Parking_Strings`, `Barks_Strings`) en `es` y `en` |
| `Assets/_Project/Data/Cuidacoches.Data.asmdef` | Ensamblado de ScriptableObjects (`Core` + `Unity.Localization`) |
| `Assets/_Project/Data/Parking/VehicleArchetypeSO.cs` | Datos de arquetipo de vehículo (dimensiones, multiplicador propina, prefab) |
| `Assets/_Project/Data/Parking/DriverProfileSO.cs` | Datos de personalidad del conductor (`reverseSpeed`, `brakeDelaySeconds`, `patienceSeconds`, etc.) |
| `Assets/_Project/Data/Parking/ParkingEvaluationResult.cs` | Resultado inmutable de una maniobra de estacionamiento |
| `Assets/_Project/Data/World/StreetZoneConfigSO.cs` | Configuración de cuadra y dueño inicial (`Player` vs `RivalCrew_*`) |
| `Assets/_Project/Gameplay/Cuidacoches.Gameplay.asmdef` | Ensamblado de lógica de juego (`Core`, `Data`, `Unity.InputSystem`, `Unity.Localization`) |
| `Assets/_Project/Gameplay/Parking/CurbSpaceSolver.cs` | Cálculo puro de Tetris continuo en cordón (huecos, reservas, zonas ilegales, distancia trasera) |
| `Assets/_Project/Gameplay/Parking/StreetZone.cs` | Componente de cuadra (posee `CurbSpaceSolver`, `ownerId`, `streetReputation`, `assignedWorkerIds`) |
| `Assets/_Project/Gameplay/Parking/ParkingEvaluator.cs` | Reglas puras de calificación, propina y XP por maniobra |
| `Assets/_Project/Gameplay/Parking/ParkingGuideSession.cs` | Máquina de estados pura de *"dale… ¡PARÁ!"* (one-shot + pausas de Abuela) |
| `Assets/_Project/Gameplay/Parking/ParkingGhostPreview.cs` | Silueta diegética en el asfalto (verde/amarillo/rojo, visible solo al apuntar con auto esperando) |
| `Assets/_Project/Gameplay/Parking/ParkingGuideController.cs` | Puente de input 1ra persona entre el jugador, `StreetZone` y `CarAIController` |
| `Assets/_Project/Gameplay/Economy/WalletSystem.cs` | Billetera en efectivo del jugador con etiquetas `TransactionSource` y eventos |
| `Assets/_Project/Gameplay/Player/FirstPersonController.cs` | Movimiento FPS limpio (`CharacterController` + cámara mouse look + sprint/salto) |
| `Assets/_Project/Gameplay/Player/InteractionRaycaster.cs` | Raycast central que detecta `IInteractable` y publica `InteractionPromptEvent` |
| `Assets/_Project/Gameplay/Vehicles/CarAIController.cs` | Ciclo del auto en cuadra (llegar, esperar, alinear, retroceder, frenar, pagar/putear, irse) |
| `Assets/_Project/Gameplay/Vehicles/TrafficSpawner.cs` | Spawner de autos ponderado por `StreetZoneConfigSO` |
| `Assets/_Project/UI/Cuidacoches.UI.asmdef` | Ensamblado de UI (`Core`, `Unity.Localization`, `Unity.TextMeshPro` / uGUI) |
| `Assets/_Project/UI/MinimalHudController.cs` | HUD ultra limpio (retícula 3–4 px, prompt contextual, dinero, bloque horario, selector ES/EN) |
| `Assets/_Project/UI/WorldBarkBubble.cs` | Burbuja mínima sobre conductores para puteadas/comentarios localizados |
| `Assets/_Project/Tests/EditMode/Cuidacoches.Tests.EditMode.asmdef` | Suite de pruebas NUnit EditMode |
| `Assets/_Project/Scenes/Neighborhood_01.unity` | Escena playable de Cuadra 1 en greybox con autos, jugador y HUD conectados |

---

### Task 1: Inicialización de Repo, Paquetes Unity, `.asmdef` y `EventBus`

**Files:**
- Create: `.gitignore`
- Modify: `Packages/manifest.json` (agregar `com.unity.localization` y `com.unity.probuilder`)
- Create: `Assets/_Project/Core/Cuidacoches.Core.asmdef`
- Create: `Assets/_Project/Data/Cuidacoches.Data.asmdef`
- Create: `Assets/_Project/Gameplay/Cuidacoches.Gameplay.asmdef`
- Create: `Assets/_Project/UI/Cuidacoches.UI.asmdef`
- Create: `Assets/_Project/Tests/EditMode/Cuidacoches.Tests.EditMode.asmdef`
- Create: `Assets/_Project/Core/Types/CoreEnums.cs`
- Create: `Assets/_Project/Core/Events/GameEvents.cs`
- Create: `Assets/_Project/Core/Interfaces/IInteractable.cs`
- Create: `Assets/_Project/Core/Events/EventBus.cs`
- Test: `Assets/_Project/Tests/EditMode/Core/EventBusTests.cs`

**Interfaces:**
- Consumes: Unity 6 base + NUnit (`com.unity.test-framework`).
- Produces:
  - `EventBus.Subscribe<T>(Action<T> handler)` / `Unsubscribe<T>(Action<T> handler)` / `Publish<T>(in T evt)` / `ClearAll()`
  - `enum ParkingGrade { Millimetric, Good, Poor, Crashed }`
  - `enum CurbZoneType { LegalCurb, Driveway, NoParking, DoubleParkLane }`
  - `enum CrimeType { Vandalism, PublicIndecency, IllegalPossession, Assault, CivilianAssault, VehicularAssault, PoliceAssault, CarTheft }`
  - `enum TransactionSource { ParkingTip, ValetTip, WindshieldTip, Scavenge, ShopPurchase, PoliceFine, CombatLoot, Gambling }`
  - `enum TimeBlock { Morning, Afternoon, Night }`
  - `readonly struct ParkingCompletedEvent(string zoneId, ParkingGrade grade, int tipAmount, int xpAwarded, bool isIllegalZone)`
  - `readonly struct MoneyChangedEvent(int newBalance, int delta, TransactionSource source)`
  - `readonly struct CrimeCommittedEvent(CrimeType crimeType, Vector3 position, string culpritId, float visibilityRadius, bool culpritMasked)`
  - `readonly struct InteractionPromptEvent(bool visible, string tableName, string entryKey, string keyHint)`
  - `readonly struct DriverBarkEvent(Vector3 worldPosition, string tableName, string entryKey, float durationSeconds)`
  - `interface IInteractable { string PromptTable { get; } string PromptKey { get; } string KeyHint { get; } bool CanInteract { get; } void Interact(GameObject interactor); }`

- [ ] **Step 1: Inicializar Git con `.gitignore` de Unity e instalar `com.unity.localization` y `com.unity.probuilder`**

Verificar si existe `.git`; si no, correr `git init` y crear `.gitignore` estándar de Unity. Instalar `com.unity.localization` y `com.unity.probuilder` mediante `unityMCP:manage_packages` (o `Packages/manifest.json`) y ejecutar `unityMCP:refresh_unity`.

- [ ] **Step 2: Crear los 5 archivos `.asmdef` respetando la dirección de dependencias**

Asegurar que `Cuidacoches.Core` no referencia nada externo; `Cuidacoches.Data` referencia `Cuidacoches.Core` y `Unity.Localization`; `Cuidacoches.Gameplay` referencia `Cuidacoches.Core`, `Cuidacoches.Data`, `Unity.InputSystem`, `Unity.Localization`; `Cuidacoches.UI` referencia `Cuidacoches.Core`, `Unity.Localization`; `Cuidacoches.Tests.EditMode` tiene `includePlatforms: ["Editor"]`, `optionalUnityReferences: ["TestAssemblies"]` y referencia `Core`, `Data`, `Gameplay`, `UI`, `Unity.Localization`.

- [ ] **Step 3: Escribir el test que falla para `EventBus`**

Crear `Assets/_Project/Tests/EditMode/Core/EventBusTests.cs`:

```csharp
using NUnit.Framework;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Tests.EditMode.Core
{
    public class EventBusTests
    {
        [SetUp] public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Publish_DeliversEventToSubscribedHandler()
        {
            MoneyChangedEvent received = default;
            EventBus.Subscribe<MoneyChangedEvent>(e => received = e);

            EventBus.Publish(new MoneyChangedEvent(150, 50, TransactionSource.ParkingTip));

            Assert.AreEqual(150, received.NewBalance);
            Assert.AreEqual(50, received.Delta);
            Assert.AreEqual(TransactionSource.ParkingTip, received.Source);
        }

        [Test]
        public void Unsubscribe_DuringPublish_DoesNotThrowOrSkipRemainingHandlers()
        {
            int secondCalls = 0;
            System.Action<MoneyChangedEvent> first = null;
            first = _ => EventBus.Unsubscribe(first);
            EventBus.Subscribe(first);
            EventBus.Subscribe<MoneyChangedEvent>(_ => secondCalls++);

            Assert.DoesNotThrow(() => EventBus.Publish(new MoneyChangedEvent(10, 10, TransactionSource.ParkingTip)));
            Assert.AreEqual(1, secondCalls);
        }

        [Test]
        public void Publish_WithNoSubscribers_DoesNotThrow()
        {
            Assert.DoesNotThrow(() => EventBus.Publish(new ParkingCompletedEvent("cuadra_1", ParkingGrade.Good, 20, 12, false)));
        }
    }
}
```

- [ ] **Step 4: Ejecutar los tests EditMode y verificar que fallen por tipos aún no implementados**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `EventBusTests`).
Expected: FAIL (error de compilación: `EventBus`, `MoneyChangedEvent`, `ParkingCompletedEvent` no existen).

- [ ] **Step 5: Implementar `CoreEnums.cs`, `GameEvents.cs`, `IInteractable.cs` y `EventBus.cs`**

Implementar las firmas exactas del bloque `Interfaces`. En `EventBus`, copiar el snapshot de la lista de suscriptores antes de iterar (o usar copy-on-write) para que `Unsubscribe` dentro de un callback nunca lance `InvalidOperationException`.

- [ ] **Step 6: Ejecutar los tests EditMode y verificar que pasen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `EventBusTests`).
Expected: PASS (3/3 tests en verde, 0 errores en consola).

- [ ] **Step 7: Commit**

```powershell
git add .gitignore Packages/manifest.json Assets/_Project/Core Assets/_Project/Data Assets/_Project/Gameplay Assets/_Project/UI Assets/_Project/Tests
git commit -m "feat: inicializar ensamblados base, localización y bus de eventos tipado"
```

---

### Task 2: Localización Español / Inglés (`LocaleService` y StringTables)

**Files:**
- Create: `Assets/_Project/Core/Localization/LocaleService.cs` (C# puro dentro de `Cuidacoches.Core`, sin dependencias externas)
- Create: `Assets/_Project/Gameplay/Core/UnityLocalizationLookup.cs` (adaptador runtime sobre `UnityEngine.Localization.Settings`)
- Create: `Assets/_Project/Localization/LocalizationSettings.asset`, `Locale_es.asset`, `Locale_en.asset`
- Create: `Assets/_Project/Localization/Tables/UI_Strings` (`es` + `en`), `Parking_Strings` (`es` + `en`), `Barks_Strings` (`es` + `en`)
- Test: `Assets/_Project/Tests/EditMode/Core/LocaleServiceTests.cs`

**Interfaces:**
- Consumes: `UnityEngine.Localization`, `UnityEngine.Localization.Settings`.
- Produces:
  - `public interface ILocaleTableLookup { bool TryGetEntry(string localeCode, string tableName, string entryKey, out string value); }`
  - `public sealed class LocaleService` con:
    - `string CurrentLocaleCode { get; }` (default `"es"`)
    - `event Action<string> OnLocaleChanged`
    - `bool SetLocale(string localeCode)` (acepta `"es"` o `"en"`, ignora códigos inválidos devolviendo `false`)
    - `string GetString(string tableName, string entryKey)` (devuelve texto localizado; si falta en el idioma activo hace fallback a `"es"`; si tampoco existe devuelve `[tableName:entryKey]` sin lanzar excepción)
  - Claves iniciales pobladas en `es` y `en`:
    - `UI_Strings`: `hud_day_morning`, `hud_day_afternoon`, `hud_day_night`, `prompt_call_car`, `prompt_beckon_hint`, `prompt_stop_hint`, `grade_millimetric`, `grade_good`, `grade_poor`, `grade_crashed`
    - `Parking_Strings`: `zone_cuadra_1`, `vehicle_compact`, `vehicle_sedan`, `vehicle_suv`, `driver_normal`, `driver_rushed`, `driver_drunk`, `driver_grandma`, `driver_nervous`, `driver_stingy`
    - `Barks_Strings`: `bark_thanks_big`, `bark_thanks_ok`, `bark_poor_park`, `bark_crash_insult`, `bark_stingy_refuse`

- [ ] **Step 1: Escribir los tests que fallan en `LocaleServiceTests.cs` (incluyendo Review Focus #4)**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using Cuidacoches.Core.Localization;

namespace Cuidacoches.Tests.EditMode.Core
{
    public class LocaleServiceTests
    {
        private sealed class InMemoryLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _map = new();
            public void Add(string loc, string tbl, string key, string val) => _map[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string value) => _map.TryGetValue((loc, tbl, key), out value);
        }

        [Test]
        public void SetLocale_SwitchesBetweenSpanishAndEnglish_AndNotifiesListeners()
        {
            var lookup = new InMemoryLookup();
            lookup.Add("es", "UI_Strings", "prompt_call_car", "Llamar auto");
            lookup.Add("en", "UI_Strings", "prompt_call_car", "Call car");
            var svc = new LocaleService(lookup);
            string notified = null;
            svc.OnLocaleChanged += code => notified = code;

            Assert.AreEqual("Llamar auto", svc.GetString("UI_Strings", "prompt_call_car"));
            Assert.IsTrue(svc.SetLocale("en"));
            Assert.AreEqual("en", notified);
            Assert.AreEqual("Call car", svc.GetString("UI_Strings", "prompt_call_car"));
        }

        [Test]
        public void GetString_MissingKeyOrInvalidLocale_FallsBackSafelyWithoutThrowing()
        {
            var lookup = new InMemoryLookup();
            lookup.Add("es", "Barks_Strings", "bark_crash_insult", "¡Me chocaste, animal!");
            var svc = new LocaleService(lookup);

            Assert.IsFalse(svc.SetLocale("fr"));
            Assert.AreEqual("es", svc.CurrentLocaleCode);

            svc.SetLocale("en");
            Assert.AreEqual("¡Me chocaste, animal!", svc.GetString("Barks_Strings", "bark_crash_insult"));
            Assert.AreEqual("[Barks_Strings:missing_key]", svc.GetString("Barks_Strings", "missing_key"));
        }
    }
}
```

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `LocaleServiceTests`).
Expected: FAIL (`LocaleService` no existe).

- [ ] **Step 3: Implementar `LocaleService.cs` + adaptador `UnityLocalizationLookup` y crear las StringTables `es`/`en` en Unity**

Crear `LocaleService` (inyectable con `ILocaleTableLookup` para tests puros y con `UnityLocalizationLookup` en runtime sobre `LocalizationSettings.StringDatabase`) y generar mediante script de editor/Unity MCP las tablas `UI_Strings`, `Parking_Strings` y `Barks_Strings` pobladas en `es` y `en` con todas las claves listadas en `Interfaces`.

- [ ] **Step 4: Ejecutar tests EditMode (incluyendo verificación de claves en los assets de tablas `es`/`en`)**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `LocaleServiceTests`).
Expected: PASS (todos los tests en verde).

- [ ] **Step 5: Commit**

```powershell
git add Assets/_Project/Core/Localization Assets/_Project/Gameplay/Core/UnityLocalizationLookup.cs Assets/_Project/Localization Assets/_Project/Tests/EditMode/Core/LocaleServiceTests.cs
git commit -m "feat: agregar servicio de localización español e inglés con tablas iniciales"
```

---

### Task 3: ScriptableObjects de Datos (`VehicleArchetypeSO`, `DriverProfileSO`, `StreetZoneConfigSO`)

**Files:**
- Create: `Assets/_Project/Data/Parking/ParkingEvaluationResult.cs`
- Create: `Assets/_Project/Data/Parking/VehicleArchetypeSO.cs`
- Create: `Assets/_Project/Data/Parking/DriverProfileSO.cs`
- Create: `Assets/_Project/Data/World/StreetZoneConfigSO.cs`
- Create: `Assets/_Project/ScriptableObjects/Vehicles/Vehicle_Compact.asset`, `Vehicle_Sedan.asset`, `Vehicle_SUV.asset`
- Create: `Assets/_Project/ScriptableObjects/Drivers/Driver_Normal.asset`, `Driver_Rushed.asset`, `Driver_Drunk.asset`, `Driver_Grandma.asset`, `Driver_Nervous.asset`, `Driver_Stingy.asset`
- Create: `Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_01.asset`
- Test: `Assets/_Project/Tests/EditMode/Data/DataAssetsValidationTests.cs`

**Interfaces:**
- Consumes: `Cuidacoches.Core.Types`, `UnityEngine.Localization.LocalizedString`.
- Produces:
  - `readonly struct ParkingEvaluationResult(ParkingGrade Grade, float GapMeters, bool IsIllegalZone, int TipAmount, int XpAwarded, bool RefusedPayment, bool Insulted)`
  - `VehicleArchetypeSO`: `string Id`, `LocalizedString DisplayName`, `float LengthMeters`, `float WidthMeters`, `GameObject Prefab`, `int BaseTipAmount`, `float BaseTipMultiplier`, `bool IsVipCandidate`, `bool HasAshtrayLoot`
  - `DriverProfileSO`: `string Id`, `LocalizedString ArchetypeName`, `float ReverseSpeed`, `float BrakeDelaySeconds`, `float PatienceSeconds`, `float TipMultiplier`, `float RefusePayChance`, `float InsultChance`, `float ValetOfferChance`, `bool SpontaneousPauseEnabled`, `float PauseIntervalSeconds`, `float SpeedSurgeVariance`, `string[] BarkKeys`
  - `StreetZoneConfigSO`: `string ZoneId`, `LocalizedString DisplayName`, `string DefaultOwnerId`, `float[] BaseTrafficRateByBlock` (len 3), `DriverProfileSO[] DriverPool`, `VehicleArchetypeSO[] VehiclePool`

- [ ] **Step 1: Escribir el test que falla para validar estructura y valores de los SOs iniciales**

Crear `Assets/_Project/Tests/EditMode/Data/DataAssetsValidationTests.cs` verificando:
- Existen al menos 3 `VehicleArchetypeSO` (`compact`, `sedan`, `suv`) con `LengthMeters` crecientes (`compact < sedan < suv`) y `BaseTipAmount > 0`.
- Existen los 6 `DriverProfileSO` con los valores clave del spec (`Driver_Normal.BrakeDelaySeconds == 0.15f`, `Driver_Drunk.BrakeDelaySeconds >= 0.45f`, `Driver_Grandma.SpontaneousPauseEnabled == true`, `Driver_Stingy.RefusePayChance >= 0.5f`).
- Existe `Zone_Cuadra_01.asset` con `ZoneId == "cuadra_01"`, `DefaultOwnerId == "Player"`, `DriverPool.Length == 6`, `VehiclePool.Length == 3`.

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `DataAssetsValidationTests`).
Expected: FAIL (clases SO y assets no existen).

- [ ] **Step 3: Implementar los ScriptableObjects y generar los assets iniciales**

Crear las 4 clases C# en `Assets/_Project/Data/` con atributos `[CreateAssetMenu]` y campos serializados claros. Crear los 10 `.asset` iniciales en `Assets/_Project/ScriptableObjects/` vinculados a las entradas `Parking_Strings` y `Barks_Strings` de Task 2.

- [ ] **Step 4: Ejecutar los tests y verificar que pasen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `DataAssetsValidationTests`).
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add Assets/_Project/Data Assets/_Project/ScriptableObjects Assets/_Project/Tests/EditMode/Data/DataAssetsValidationTests.cs
git commit -m "feat: crear ScriptableObjects y assets iniciales de vehículos, conductores y cuadra 1"
```

---

### Task 4: Tetris Continuo de Cordón (`CurbSpaceSolver`, `StreetZone` y `ParkingGhostPreview`)

**Files:**
- Create: `Assets/_Project/Gameplay/Parking/CurbSpaceSolver.cs`
- Create: `Assets/_Project/Gameplay/Parking/StreetZone.cs`
- Create: `Assets/_Project/Gameplay/Parking/ParkingGhostPreview.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/CurbSpaceSolverTests.cs`

**Interfaces:**
- Consumes: `Cuidacoches.Core.Types.CurbZoneType`, `StreetZoneConfigSO`.
- Produces:
  - `readonly struct CurbSegmentDef(float StartMeters, float EndMeters, CurbZoneType ZoneType)`
  - `readonly struct CurbSpotQueryResult(bool Fits, bool IsIllegalZone, float StartMeters, float EndMeters, float RearLimitMeters, CurbZoneType ZoneType)`
  - `public sealed class CurbSpaceSolver(float totalLengthMeters, IReadOnlyList<CurbSegmentDef> specialZones)` con:
    - `CurbSpotQueryResult EvaluateSpot(float aimCenterMeters, float vehicleLengthMeters, float minClearanceMeters = 0.25f)`
    - `bool TryReserveSpot(string carId, float startMeters, float endMeters)` (rechaza si solapa cualquier reserva u ocupación activa)
    - `void ConfirmParked(string carId, float actualStartMeters, float actualEndMeters)`
    - `bool ReleaseCar(string carId)` (libera tanto reservas pendientes como autos estacionados)
    - `float ComputeRearGapMeters(string carId, float carRearEdgeMeters, float aimedSpotRearLimitMeters)` (mide contra el auto estacionado inmediatamente atrás o, si el cordón está vacío detrás, contra `aimedSpotRearLimitMeters`)
  - `StreetZone : MonoBehaviour` con propiedades `string ZoneId`, `string OwnerId`, `float StreetReputation`, `List<string> AssignedWorkerIds` (hook Fase 2), `CurbSpaceSolver CurbSolver`, y conversión `WorldToCurbMeters(Vector3)` / `CurbMetersToWorld(float)`.

- [ ] **Step 1: Escribir los tests que fallan en `CurbSpaceSolverTests.cs` (incluyendo Review Focus #2)**

```csharp
using System.Collections.Generic;
using NUnit.Framework;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class CurbSpaceSolverTests
    {
        [Test]
        public void EvaluateSpot_FitsCompactButRejectsSuvInTightGap()
        {
            var solver = new CurbSpaceSolver(30f, new List<CurbSegmentDef>());
            Assert.IsTrue(solver.TryReserveSpot("car_a", 0f, 5f));
            solver.ConfirmParked("car_a", 0f, 5f);
            Assert.IsTrue(solver.TryReserveSpot("car_b", 9.6f, 14.6f));
            solver.ConfirmParked("car_b", 9.6f, 14.6f);

            // Hueco libre = 4.6m (entre 5.0 y 9.6)
            Assert.IsTrue(solver.EvaluateSpot(7.3f, 3.8f).Fits);
            Assert.IsFalse(solver.EvaluateSpot(7.3f, 5.2f).Fits);
        }

        [Test]
        public void TryReserveSpot_RejectsSecondCarTargetingAlreadyReservedInterval()
        {
            var solver = new CurbSpaceSolver(25f, new List<CurbSegmentDef>());
            Assert.IsTrue(solver.TryReserveSpot("car_1", 10f, 14.5f));
            Assert.IsFalse(solver.TryReserveSpot("car_2", 11f, 15.5f));
        }

        [Test]
        public void EvaluateSpot_OnDrivewayOrNoParking_MarksIllegalZone()
        {
            var zones = new List<CurbSegmentDef>
            {
                new CurbSegmentDef(8f, 12f, CurbZoneType.Driveway),
                new CurbSegmentDef(20f, 25f, CurbZoneType.NoParking)
            };
            var solver = new CurbSpaceSolver(30f, zones);

            var drivewayRes = solver.EvaluateSpot(10f, 4f);
            Assert.IsTrue(drivewayRes.Fits);
            Assert.IsTrue(drivewayRes.IsIllegalZone);
            Assert.AreEqual(CurbZoneType.Driveway, drivewayRes.ZoneType);
        }

        [Test]
        public void ComputeRearGapMeters_UsesParkedCarBehind_OrSilhouetteRearLimitWhenEmpty()
        {
            var solver = new CurbSpaceSolver(30f, new List<CurbSegmentDef>());
            Assert.AreEqual(0.25f, solver.ComputeRearGapMeters("car_1", 10.25f, 10.0f), 0.001f);

            solver.TryReserveSpot("car_back", 5.0f, 9.5f);
            solver.ConfirmParked("car_back", 5.0f, 9.5f);
            Assert.AreEqual(0.30f, solver.ComputeRearGapMeters("car_1", 9.80f, 10.0f), 0.001f);
        }
    }
}
```

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `CurbSpaceSolverTests`).
Expected: FAIL (`CurbSpaceSolver` no existe).

- [ ] **Step 3: Implementar `CurbSpaceSolver.cs`, `StreetZone.cs` y `ParkingGhostPreview.cs`**

En `CurbSpaceSolver`: discretizar el punto apuntado en incrementos de `0.5 m` (o ajustar al espacio continuo disponible más cercano) validando que `vehicleLengthMeters > 0` y no colisiona con ningún intervalo reservado/ocupado; en `ParkingGhostPreview`: mostrar malla/decal sutil en el asfalto únicamente cuando `SetPreview(CurbSpotQueryResult)` recibe `visible = true` (verde = legal cómodo, amarillo = margen `< 0.5 m`, rojo = ilegal o no entra).

- [ ] **Step 4: Ejecutar los tests y verificar que pasen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `CurbSpaceSolverTests`).
Expected: PASS (4/4 en verde).

- [ ] **Step 5: Commit**

```powershell
git add Assets/_Project/Gameplay/Parking/CurbSpaceSolver.cs Assets/_Project/Gameplay/Parking/StreetZone.cs Assets/_Project/Gameplay/Parking/ParkingGhostPreview.cs Assets/_Project/Tests/EditMode/Parking/CurbSpaceSolverTests.cs
git commit -m "feat: implementar Tetris continuo de cordón, StreetZone y silueta diegética"
```

---

### Task 5: Evaluador de Estacionamiento y Máquina de Estados "Dale… ¡PARÁ!"

**Files:**
- Create: `Assets/_Project/Gameplay/Parking/ParkingEvaluator.cs`
- Create: `Assets/_Project/Gameplay/Parking/ParkingGuideSession.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/ParkingEvaluatorTests.cs`
- Test: `Assets/_Project/Tests/EditMode/Parking/ParkingGuideSessionTests.cs`

**Interfaces:**
- Consumes: `ParkingGrade`, `ParkingEvaluationResult`, `VehicleArchetypeSO`, `DriverProfileSO`.
- Produces:
  - `public static class ParkingEvaluator`:
    - `ParkingEvaluationResult Evaluate(float gapMeters, bool collided, bool isIllegalZone, int baseTip, float vehicleTipMult, float driverTipMult, float refusePayChance, float insultChance, bool vestEquipped, float rngRoll01Pay, float rngRoll01Insult)`
  - `public enum ParkingGuideState { WaitingBeckon, Reversing, PausedByDriver, BrakingCommitted, Completed, Aborted }`
  - `public sealed class ParkingGuideSession`:
    - `ParkingGuideState State { get; }`
    - `float CurrentPositionMeters { get; }`
    - `float CurrentSpeedMps { get; }`
    - `bool Collided { get; }`
    - `ParkingGuideSession(float startPosMeters, float obstacleLimitMeters, float reverseSpeed, float brakeDelaySeconds, bool spontaneousPauseEnabled, float pauseIntervalSeconds, float weatherBrakeMult = 1f, bool isNightWithoutFlashlight = false)`
    - `void SetBeckonHeld(bool held)`
    - `void TriggerStopSignal()` (compromete `BrakingCommitted` de un solo intento si el auto ya se movió)
    - `void Tick(float deltaTime)`
    - `void Abort()`

- [ ] **Step 1: Escribir los tests que fallan para `ParkingEvaluator` y `ParkingGuideSession` (incluyendo Review Focus #1)**

En `ParkingEvaluatorTests.cs`:
- `gapMeters = 0.20f`, sin choque → `ParkingGrade.Millimetric`, `XpAwarded == 25`, propina `1.5x` (`+20%` si `vestEquipped == true`).
- `gapMeters = 0.60f` → `ParkingGrade.Good`, `XpAwarded == 12`, propina `1.0x`.
- `gapMeters = 1.20f` → `ParkingGrade.Poor`, `XpAwarded == 3`, propina `0.5x`.
- `collided = true` → `ParkingGrade.Crashed`, `TipAmount == 0`, `XpAwarded == 0`, `Insulted == true`.
- `refusePayChance = 0.8f` con `rngRoll01Pay = 0.2f` → `RefusedPayment == true`, `TipAmount == 0`.

En `ParkingGuideSessionTests.cs`:
- **Anti-cheese one-shot (Review Focus #1):** con `brakeDelaySeconds = 0.50f`, tras mantener `SetBeckonHeld(true)` `0.5s` y luego llamar `TriggerStopSignal()` (o `SetBeckonHeld(false)`), el estado pasa a `BrakingCommitted`; volver a llamar `SetBeckonHeld(true)` **NO** revierte a `Reversing` y el auto continúa deslizándose durante los `0.50s` de delay antes de quedar en `Completed`.
- **Pausa de Abuela:** con `spontaneousPauseEnabled = true`, `pauseIntervalSeconds = 2.0f`, tras `2.1s` retrocediendo pasa a `PausedByDriver` (sin entrar en `BrakingCommitted`); volver a llamar `SetBeckonHeld(true)` reanuda `Reversing`.
- **Choque:** si `CurrentPositionMeters <= obstacleLimitMeters` antes de terminar el frenado, `Collided == true` y `State == Completed`.

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `ParkingEvaluatorTests|ParkingGuideSessionTests`).
Expected: FAIL.

- [ ] **Step 3: Implementar `ParkingEvaluator.cs` y `ParkingGuideSession.cs`**

Fijar en `ParkingEvaluator` los umbrales exactos del spec (`0.05..0.35`, `0.35..0.90`, `> 0.90`, choque). En `ParkingGuideSession`, sumar `+0.15f` al `brakeDelaySeconds` si `isNightWithoutFlashlight == true` y multiplicar la distancia de desaceleración por `weatherBrakeMult`.

- [ ] **Step 4: Ejecutar los tests y verificar que pasen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `ParkingEvaluatorTests|ParkingGuideSessionTests`).
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add Assets/_Project/Gameplay/Parking/ParkingEvaluator.cs Assets/_Project/Gameplay/Parking/ParkingGuideSession.cs Assets/_Project/Tests/EditMode/Parking/ParkingEvaluatorTests.cs Assets/_Project/Tests/EditMode/Parking/ParkingGuideSessionTests.cs
git commit -m "feat: implementar evaluador de estacionamiento y sesión one-shot dale-pará"
```

---

### Task 6: Controlador FPS Limpio, Input Maps, `InteractionRaycaster` y `WalletSystem`

**Files:**
- Modify: `Assets/InputSystem_Actions.inputactions` (agregar Action Maps `OnFoot` y `ParkingGuide` con bindings teclado + mouse según Doc `06`)
- Create: `Assets/_Project/Gameplay/Economy/WalletSystem.cs`
- Create: `Assets/_Project/Gameplay/Player/FirstPersonController.cs`
- Create: `Assets/_Project/Gameplay/Player/InteractionRaycaster.cs`
- Test: `Assets/_Project/Tests/EditMode/Economy/WalletSystemTests.cs`
- Test: `Assets/_Project/Tests/EditMode/Player/InteractionRaycasterTests.cs`

**Interfaces:**
- Consumes: `EventBus`, `IInteractable`, `MoneyChangedEvent`, `InteractionPromptEvent`, `UnityEngine.InputSystem`.
- Produces:
  - `public sealed class WalletSystem`: `int Balance { get; }`, `void AddMoney(int amount, TransactionSource source)`, `bool TrySpend(int amount, TransactionSource source)`
  - `public sealed class FirstPersonController : MonoBehaviour`: `void SetMovementLocked(bool locked)`, `Transform CameraRoot { get; }`
  - `public sealed class InteractionRaycaster : MonoBehaviour`: `IInteractable CurrentTarget { get; }`, `void EvaluateTarget(IInteractable hitTarget)` (publica `InteractionPromptEvent` solo cuando cambia el estado o se destruye/invalida el target)

- [ ] **Step 1: Escribir los tests que fallan para `WalletSystem` y `InteractionRaycaster` (incluyendo Review Focus #5)**

En `WalletSystemTests.cs`:
- `AddMoney(35, TransactionSource.ParkingTip)` sube `Balance` a `35` y publica `MoneyChangedEvent(35, 35, ParkingTip)`.
- `TrySpend(50, TransactionSource.ShopPurchase)` con saldo `35` devuelve `false` y no modifica saldo ni emite evento.
- `AddMoney(0)` o negativo se ignora de forma segura.

En `InteractionRaycasterTests.cs`:
- Apuntar a un `IInteractable` con `CanInteract == true` publica `InteractionPromptEvent(visible: true, ...)`.
- Cuando el mismo target cambia a `CanInteract == false` o se pasa `null` (objeto destruido/fuera de alcance — Review Focus #5), publica inmediatamente `InteractionPromptEvent(visible: false, ...)` y `CurrentTarget == null`.

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `WalletSystemTests|InteractionRaycasterTests`).
Expected: FAIL.

- [ ] **Step 3: Actualizar `InputSystem_Actions.inputactions` e implementar `WalletSystem`, `FirstPersonController` e `InteractionRaycaster`**

En `InputSystem_Actions.inputactions`, mantener compatibilidad y añadir Action Maps `OnFoot` (`Move`, `Look`, `Sprint`, `Jump`, `Interact`, `PrimaryAction`, `SecondaryAction`) y `ParkingGuide` (`BeckonHold`, `StopSignal`). `FirstPersonController` usa `CharacterController` con pitch clamped `[-80, 80]` y cursor bloqueado en gameplay.

- [ ] **Step 4: Ejecutar los tests y verificar que pasen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `WalletSystemTests|InteractionRaycasterTests`).
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add Assets/InputSystem_Actions.inputactions Assets/_Project/Gameplay/Economy Assets/_Project/Gameplay/Player Assets/_Project/Tests/EditMode/Economy Assets/_Project/Tests/EditMode/Player
git commit -m "feat: agregar controlador FPS, mapa de controles, raycaster y billetera"
```

---

### Task 7: Tráfico, `CarAIController` y `ParkingGuideController` en Escena

**Files:**
- Create: `Assets/_Project/Gameplay/Vehicles/CarAIController.cs`
- Create: `Assets/_Project/Gameplay/Vehicles/TrafficSpawner.cs`
- Create: `Assets/_Project/Gameplay/Parking/ParkingGuideController.cs`
- Create: `Assets/_Project/Prefabs/Vehicles/Car_Compact.prefab`, `Car_Sedan.prefab`, `Car_SUV.prefab` (jerarquía estricta `Root` + hijo `Visuals` con geometría low-poly simple)
- Test: `Assets/_Project/Tests/EditMode/Vehicles/CarLifecycleTests.cs`

**Interfaces:**
- Consumes: `StreetZone`, `CurbSpaceSolver`, `ParkingGuideSession`, `ParkingEvaluator`, `WalletSystem`, `EventBus`, `VehicleArchetypeSO`, `DriverProfileSO`.
- Produces:
  - `public enum CarState { Approaching, WaitingForSpot, Aligning, GuidedReversing, Parked, Leaving, Despawned }`
  - `CarAIController : MonoBehaviour` con `string CarId`, `CarState State`, `VehicleArchetypeSO Archetype`, `DriverProfileSO Driver`, `void Initialize(StreetZone zone, VehicleArchetypeSO archetype, DriverProfileSO driver)`, `bool AssignParkingSpot(CurbSpotQueryResult spot)`, `void CancelAndDepart()` (siempre llama `zone.CurbSolver.ReleaseCar(CarId)`)
  - `ParkingGuideController : MonoBehaviour` que escucha input `OnFoot`/`ParkingGuide`, actualiza `ParkingGhostPreview` cuando hay un auto en `WaitingForSpot`, vincula `BeckonHold` / `StopSignal` a `ParkingGuideSession`, maneja aborto limpio si el auto desaparece, y acredita propina vía `WalletSystem` + publica `ParkingCompletedEvent` y `DriverBarkEvent`.
  - `TrafficSpawner : MonoBehaviour` que instancia autos del `StreetZoneConfigSO` con tope concurrente de autos esperando (`maxWaitingCars = 2`).

- [ ] **Step 1: Escribir los tests que fallan en `CarLifecycleTests.cs` (incluyendo Review Focus #3 y #5)**

Verificar:
- Cuando un auto reserva un hueco y luego llama `CancelAndDepart()` (o termina su `stayTimer` en `Parked` y pasa a `Leaving`), `CurbSpaceSolver.TryReserveSpot` sobre ese mismo intervalo vuelve a devolver `true` (cero fugas de espacio — Review Focus #3).
- Cuando un auto en `GuidedReversing` es abortado/destruido a mitad de la guía, `ParkingGuideController` vuelve a estado inactivo sin excepciones y libera el mapa de input `ParkingGuide` (Review Focus #5).

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `CarLifecycleTests`).
Expected: FAIL.

- [ ] **Step 3: Implementar `CarAIController`, `TrafficSpawner`, `ParkingGuideController` y crear los 3 prefabs de vehículos**

Asegurar en cada prefab la jerarquía exacta `Car_*` (Collider + `CarAIController`) → `Visuals` (carrocería simple estilizada + luces de giro/freno como hijos). En `CarAIController`, mover suavemente sobre waypoints de la calle y al alinear entregar control de avance al `ParkingGuideSession`; al concluir, emitir `DriverBarkEvent` (clave localizada de `Barks_Strings`) y si hubo choque emitir también `CrimeCommittedEvent` / alerta de alarma.

- [ ] **Step 4: Ejecutar los tests y verificar que pasen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `CarLifecycleTests`).
Expected: PASS.

- [ ] **Step 5: Commit**

```powershell
git add Assets/_Project/Gameplay/Vehicles Assets/_Project/Gameplay/Parking/ParkingGuideController.cs Assets/_Project/Prefabs/Vehicles Assets/_Project/Tests/EditMode/Vehicles/CarLifecycleTests.cs
git commit -m "feat: implementar tráfico, ciclo de vehículos y guía de estacionamiento en escena"
```

---

### Task 8: HUD Ultra Limpio y Escena Vertical Slice `Neighborhood_01.unity` (Cuadra 1)

**Files:**
- Create: `Assets/_Project/UI/MinimalHudController.cs`
- Create: `Assets/_Project/UI/WorldBarkBubble.cs`
- Create: `Assets/_Project/Gameplay/Core/GameBootstrap.cs` (inicializa `LocaleService`, `WalletSystem` y registra referencias de escena)
- Create: `Assets/_Project/Scenes/Neighborhood_01.unity` (Cuadra 1 en greybox: calle, veredas, 1 entrada de garaje, 1 cordón amarillo, `StreetZone`, `TrafficSpawner`, `Player` FPS, `MinimalHudCanvas`)
- Test: `Assets/_Project/Tests/EditMode/UI/MinimalHudTests.cs`

**Interfaces:**
- Consumes: `EventBus`, `LocaleService`, `MoneyChangedEvent`, `InteractionPromptEvent`, `ParkingCompletedEvent`, `DriverBarkEvent`.
- Produces:
  - `MinimalHudController : MonoBehaviour` (escucha `EventBus` y actualiza texto de dinero `$X`, bloque horario localizado, prompt contextual breve, toast mínimo de resultado de estacionamiento y botón/toggle rápido de idioma `ES / EN` en menú pausa `Esc`).
  - `WorldBarkBubble : MonoBehaviour` (muestra texto localizado flotante sobre el conductor durante `durationSeconds` y se oculta solo).
  - Escena `Assets/_Project/Scenes/Neighborhood_01.unity` lista para darle Play en Unity y estacionar autos en Cuadra 1.

- [ ] **Step 1: Escribir los tests que fallan en `MinimalHudTests.cs`**

Verificar:
- Al publicar `MoneyChangedEvent(120, 45, TransactionSource.ParkingTip)`, el modelo/presentador del HUD formatea `"$120"` sin depender de `WalletSystem`.
- Al publicar `InteractionPromptEvent(true, "UI_Strings", "prompt_call_car", "E")`, el texto de prompt refleja `[E] Llamar auto` en `es` y se actualiza automáticamente a `[E] Call car` al llamar `LocaleService.SetLocale("en")`.
- Al publicar `InteractionPromptEvent(false, ...)`, el prompt queda oculto.

- [ ] **Step 2: Ejecutar los tests y verificar que fallen**

Run: `unityMCP:refresh_unity` y `unityMCP:run_tests` (`mode: "EditMode"`, filtro `MinimalHudTests`).
Expected: FAIL.

- [ ] **Step 3: Implementar `MinimalHudController`, `WorldBarkBubble`, `GameBootstrap` y ensamblar `Neighborhood_01.unity`**

Construir `Neighborhood_01.unity` con geometría limpia estilo indie (calle de 40 m con veredas, 1 garaje marcado, 1 cordón amarillo, iluminación URP diurna, `StreetZone` apuntando a `Zone_Cuadra_01.asset`, `TrafficSpawner`, `Player` con `FirstPersonController` + `InteractionRaycaster` + `ParkingGuideController`, y `Canvas` ultra limpio con retícula de 4 px). Agregar la escena a `EditorBuildSettings`.

- [ ] **Step 4: Ejecutar la suite completa de EditMode y verificar 0 errores de compilación/consola**

Run: `unityMCP:refresh_unity`, `unityMCP:read_console` y `unityMCP:run_tests` (`mode: "EditMode"` — suite completa).
Expected: PASS (100% tests EditMode en verde, 0 errores en Unity Console).

- [ ] **Step 5: Commit**

```powershell
git add Assets/_Project/UI Assets/_Project/Gameplay/Core Assets/_Project/Scenes/Neighborhood_01.unity Assets/_Project/Tests/EditMode/UI ProjectSettings/EditorBuildSettings.asset
git commit -m "feat: agregar HUD minimalista y escena vertical slice jugable de Cuadra 1"
```

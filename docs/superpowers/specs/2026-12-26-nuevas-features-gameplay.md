# Especificación Técnica — Track 7: Nuevas Features de Gameplay ("Economía de Riesgo Callejero")

**Fecha:** 2026-12-26  
**Rama:** `feat/punto-7-nuevas-features`  
**Estado:** Aprobada para implementación (Stage 7C)  
**Alcance:** Solo código C# + ScriptableObject opcionales + tests EditMode. **0 modelos 3D externos**.

---

## 1. Visión y Sinergia entre las 3 Features

La tríada **Economía de Riesgo Callejero** conecta tres mecánicas livianas sobre sistemas que ya existen en el proyecto (`EventBus`, `WalletSystem`, `InventoryBag`, `LockpickMinigameLogic`, `BurnerPhoneState`, `CrimeWitnessSystem`, `CityEventSystem` y `CurbSpaceSolver`):

```mermaid
flowchart LR
    DP["3. Doble Fila & Cepo Municipal<br/>(DoubleParkClamp)"]
    PB["2. El Arreglo con la Gorra<br/>(PoliceBribe)"]
    SJ["1. Laburitos del Celu<br/>(StreetJobs)"]

    DP -- "ParkingCompletedEvent (IsIllegalZone)<br/>Más propina (1.5x–2.2x), riesgo de cepo" --> SJ
    DP -- "ClampRemovedEvent<br/>(Fierro de Cepo vendible + progreso)" --> SJ
    PB -- "BribeLedger por zoneId<br/>Reduce riesgo de inspector / heat menor" --> DP
    PB -- "BribeResolvedEvent<br/>Progreso y confianza con El Cabo Sosa" --> SJ
    SJ -- "Confianza Cabo Sosa (30/60/90)<br/>Descuento de coima y aviso de razzia" --> PB
    SJ -- "PhoneMessageReceivedEvent<br/>Encargos y avisos en BurnerPhoneUI" --> PB
```

### Ciclo de riesgo y recompensa
1. **Doble Fila & Cepo Municipal** permite arriesgarse a estacionar en zonas ilegales (`IsIllegalZone == true`) para ganar propinas multiplicadas (`1.5x–2.2x` en hora pico o día de partido), exponiéndose a una ventana de aviso de `10 s` y un eventual cepo. Si se serrucha el cepo, reutiliza `LockpickMinigameLogic` puro y entrega un *Fierro de Cepo* (`item_clamp_iron`) vendible al reducidor.
2. **El Arreglo con la Gorra** ofrece gestión táctica del riesgo: pagar protección por cuadra (`BribeLedger`) reduce la probabilidad de inspector municipal y el heat por faltas menores; además permite negociar coimas en encuentros de `1–2★` (efectivo o ítems de `InventoryBag`) y recibir avisos SMS previos a `event_police_raid`.
3. **Laburitos del Celu** unifica todo en objetivos dinámicos vía SMS (sin tocar `BurnerPhoneUI.cs`): 3 contactos (*El Negro*, *La Beba*, *El Cabo Sosa*) con confianza `0–100` y umbrales `30/60/90` que reaccionan a estacionar, limpiar parabrisas, rayar, saquear autos, vender ítems, arreglar con la gorra y sacar cepos.

---

## 2. Regla Explícita de No Conflicto

Para convivir en paralelo con los otros 7 tracks sin conflictos de merge:

### Archivos existentes que **NO** deben modificarse
- `Assets/_Project/Core/Types/CoreEnums.cs` (no agregar valores a enums globales; los enums nuevos viven en `Assets/_Project/Gameplay/{Jobs,Crime,Parking}/`).
- `Assets/_Project/UI/BurnerPhoneUI.cs` y `Assets/_Project/Gameplay/Progression/BurnerPhoneState.cs` (se integran solo publicando `PhoneMessageReceivedEvent`).
- `Assets/_Project/Gameplay/Parking/CurbSpaceSolver.cs` y `Assets/_Project/Gameplay/Parking/ParkingGuideController.cs`.
- `Assets/_Project/Gameplay/Crime/SimpleLockpickMinigame.cs`, `Assets/_Project/Gameplay/Crime/LockpickMinigameLogic.cs`, `Assets/_Project/Gameplay/Crime/QuickFineJailHandler.cs`, `Assets/_Project/Gameplay/Crime/CrimeWitnessSystem.cs` y `Assets/_Project/Gameplay/Crime/PlayerRecognitionState.cs`.
- `Assets/_Project/Gameplay/World/CityEventSystem.cs` y `Assets/_Project/Gameplay/World/PoliceRaidController.cs`.
- `Assets/_Project/Gameplay/Economy/WalletSystem.cs` e `Assets/_Project/Gameplay/Economy/InventoryBag.cs`.
- `Assets/_Project/Gameplay/Progression/ProgressionRuntime.cs`.
- `Assets/_Project/Gameplay/Save/SaveManager.cs` (la persistencia se deja preparada con DTOs puros en las clases de estado, sin modificar el esquema de `SaveManager`).
- Escenas `.unity`, prefabs `.prefab` y `ProjectSettings/`.

### Único archivo existente permitido para edición
- `Assets/_Project/Core/Events/GameEvents.cs`: **únicamente anexar** los 6 structs de la Sección 3 al final del `namespace Cuidacoches.Core.Events`.  
  *(Restricción asmdef: `Cuidacoches.Core` no referencia `Cuidacoches.Gameplay`; los eventos usan solo primitivas y tipos existentes en `Cuidacoches.Core.Types`.)*

### Archivos nuevos a crear
- `Assets/_Project/Gameplay/Jobs/`
  - `StreetJobEnums.cs`
  - `StreetJobDefinition.cs`
  - `ContactTrustState.cs`
  - `StreetJobBoard.cs`
  - `StreetJobCatalog.cs`
  - `StreetJobsRuntime.cs`
- `Assets/_Project/Gameplay/Crime/`
  - `BribeEnums.cs`
  - `BribeLedger.cs`
  - `BribeNegotiationLogic.cs`
  - `CorruptCopTipoffLogic.cs`
  - `PoliceBribeRuntime.cs`
- `Assets/_Project/Gameplay/Parking/`
  - `DoubleParkEnums.cs`
  - `DoubleParkPolicy.cs`
  - `MunicipalClampState.cs`
  - `DoubleParkClampRuntime.cs`
- Tests EditMode en `Assets/_Project/Tests/EditMode/Track7/` (ver Sección 8).

---

## 3. Eventos Nuevos en `GameEvents.cs`

Agregar exactamente al final de `namespace Cuidacoches.Core.Events` en `Assets/_Project/Core/Events/GameEvents.cs`:

```csharp
    public readonly struct VehicleClampedEvent
    {
        public readonly string CarId;
        public readonly string ZoneId;
        public readonly Vector3 Position;
        public readonly float WarningWindowSeconds;
        public readonly bool IsActiveClamp;

        public VehicleClampedEvent(string carId, string zoneId, Vector3 position, float warningWindowSeconds, bool isActiveClamp)
        {
            CarId = carId;
            ZoneId = zoneId;
            Position = position;
            WarningWindowSeconds = warningWindowSeconds;
            IsActiveClamp = isActiveClamp;
        }
    }

    public readonly struct ClampRemovedEvent
    {
        public readonly string CarId;
        public readonly string ZoneId;
        public readonly string ResolutionMethod;
        public readonly string DroppedItemId;
        public readonly bool WasWitnessed;

        public ClampRemovedEvent(string carId, string zoneId, string resolutionMethod, string droppedItemId, bool wasWitnessed)
        {
            CarId = carId;
            ZoneId = zoneId;
            ResolutionMethod = resolutionMethod;
            DroppedItemId = droppedItemId;
            WasWitnessed = wasWitnessed;
        }
    }

    public readonly struct BribeResolvedEvent
    {
        public readonly string ZoneId;
        public readonly string Outcome;
        public readonly int CashPaid;
        public readonly int ItemValuePaid;
        public readonly int StarsAtNegotiation;
        public readonly bool ProtectionGranted;

        public BribeResolvedEvent(string zoneId, string outcome, int cashPaid, int itemValuePaid, int starsAtNegotiation, bool protectionGranted)
        {
            ZoneId = zoneId;
            Outcome = outcome;
            CashPaid = cashPaid;
            ItemValuePaid = itemValuePaid;
            StarsAtNegotiation = starsAtNegotiation;
            ProtectionGranted = protectionGranted;
        }
    }

    public readonly struct PoliceTipoffReceivedEvent
    {
        public readonly string ZoneId;
        public readonly string EventId;
        public readonly int TrustLevel;
        public readonly bool ViaProtectionLedger;

        public PoliceTipoffReceivedEvent(string zoneId, string eventId, int trustLevel, bool viaProtectionLedger)
        {
            ZoneId = zoneId;
            EventId = eventId;
            TrustLevel = trustLevel;
            ViaProtectionLedger = viaProtectionLedger;
        }
    }

    public readonly struct StreetJobUpdatedEvent
    {
        public readonly string JobId;
        public readonly string ContactId;
        public readonly int CurrentProgress;
        public readonly int TargetCount;
        public readonly string Status;

        public StreetJobUpdatedEvent(string jobId, string contactId, int currentProgress, int targetCount, string status)
        {
            JobId = jobId;
            ContactId = contactId;
            CurrentProgress = currentProgress;
            TargetCount = targetCount;
            Status = status;
        }
    }

    public readonly struct StreetJobCompletedEvent
    {
        public readonly string JobId;
        public readonly string ContactId;
        public readonly int CashReward;
        public readonly int XpReward;
        public readonly int NewContactTrust;

        public StreetJobCompletedEvent(string jobId, string contactId, int cashReward, int xpReward, int newContactTrust)
        {
            JobId = jobId;
            ContactId = contactId;
            CashReward = cashReward;
            XpReward = xpReward;
            NewContactTrust = newContactTrust;
        }
    }
```

### Valores canónicos de strings en eventos
- `ClampRemovedEvent.ResolutionMethod`: `"SweetTalk"`, `"ValetReposition"`, `"SawClamp"`.
- `BribeResolvedEvent.Outcome`: `"Accepted"`, `"RejectedHigherFine"`, `"NoFunds"`.
- `StreetJobUpdatedEvent.Status`: `"Assigned"`, `"Progressed"`, `"Expired"`.

### Reutilización de `TransactionSource` y `CrimeType` existentes
Para no tocar `CoreEnums.cs`:
- Pago de encargos (`StreetJobBoard`): `TransactionSource.WorkerIncome`.
- Pago de coima o cuota de protección (`BribeLedger` / `BribeNegotiationLogic`): `TransactionSource.PoliceFine`.
- Venta del *Fierro de Cepo* (`item_clamp_iron`): `ItemCategory.StolenLoot` / `TransactionSource.FenceSale` (ya soportado por el flujo de reducidor existente).
- Propina bonus por doble fila: `TransactionSource.ParkingTip`.
- Delito por serruchar cepo con testigo: `CrimeType.Vandalism`.
- Aviso sonoro de SMS: `SfxCueId.PhoneBuzz`.

---

## 4. Feature 1 — Laburitos del Celu (`Cuidacoches.Gameplay.Jobs`)

### 4.1 `StreetJobEnums.cs`
```csharp
namespace Cuidacoches.Gameplay.Jobs
{
    public enum ContactTrustTier
    {
        Unknown,     // 0..29
        Known,       // 30..59
        Trusted,     // 60..89
        InnerCircle  // 90..100
    }

    public enum StreetJobObjectiveType
    {
        ParkCars,
        CleanWindshields,
        ScratchCars,
        LootCars,
        SellItems,
        ResolveBribe,
        RemoveClamp
    }

    public enum StreetJobStatus
    {
        Active,
        Completed,
        Expired
    }
}
```

### 4.2 `StreetJobDefinition.cs`
Clase pura inmutable (`public sealed class StreetJobDefinition`):
- `string JobId { get; }`
- `string ContactId { get; }` (`"el_negro"`, `"la_beba"`, `"cabo_sosa"`)
- `StreetJobObjectiveType ObjectiveType { get; }`
- `int TargetCount { get; }` (clamp `>= 1`)
- `int RewardCash { get; }` (clamp `>= 0`)
- `int RewardXp { get; }` (clamp `>= 0`)
- `int RewardTrust { get; }` (clamp `>= 0`)
- `int ExpiresAfterBlocks { get; }` (clamp `>= 1`, default `2`)
- `int MinTrust { get; }` (clamp `[0, 100]`)
- `string TargetZoneId { get; }` (opcional; `null`/vacío = cualquier cuadra)
- `string MessageKey { get; }` (clave para `PhoneMessageReceivedEvent`)
- `bool RequireIllegalZone { get; }` (aplica a `ParkCars`)
- `bool RequireAcceptedBribe { get; }` (aplica a `ResolveBribe`)

### 4.3 `ContactTrustState.cs`
Constantes y contactos fijos:
- `public const string ContactElNegro = "el_negro";` (Display: `"El Negro"`)
- `public const string ContactLaBeba = "la_beba";` (Display: `"La Beba"`)
- `public const string ContactCaboSosa = "cabo_sosa";` (Display: `"El Cabo Sosa"`)
- `public const int MinTrustValue = 0;`
- `public const int MaxTrustValue = 100;`
- `public const int KnownThreshold = 30;`
- `public const int TrustedThreshold = 60;`
- `public const int InnerCircleThreshold = 90;`

Métodos y propiedades:
- `int GetTrust(string contactId)` (retorna `0` si es nulo/desconocido)
- `ContactTrustTier GetTier(string contactId)` (`>= 90` → `InnerCircle`, `>= 60` → `Trusted`, `>= 30` → `Known`, resto `Unknown`)
- `int AddTrust(string contactId, int delta)` (clamp `[0, 100]`, retorna nuevo valor)
- `void SetTrust(string contactId, int value)` (clamp `[0, 100]`, útil para restauración/save)
- `string GetDisplayName(string contactId)` (`"El Negro"`, `"La Beba"`, `"El Cabo Sosa"` o el `contactId` si es otro)
- `bool IsKnownContact(string contactId)`
- `Dictionary<string, int> ExportSnapshot()` / `void RestoreSnapshot(IReadOnlyDictionary<string, int> snapshot)` (soporte futuro para `SaveManager`).

### 4.4 `StreetJobCatalog.cs`
Fábrica estática `public static IReadOnlyList<StreetJobDefinition> CreateDefaultCatalog()` con encargos iniciales cubriendo los 3 contactos y los 3 niveles de confianza (0, 30, 60):
- **El Negro (`el_negro`) — fierros, bardo y reducciones**:
  1. `job_negro_loot_1`: `LootCars`, target `1`, cash `45`, xp `20`, trust `10`, blocks `2`, minTrust `0`, msg `"sms_job_negro_loot_1"`.
  2. `job_negro_scratch_2`: `ScratchCars`, target `2`, cash `40`, xp `15`, trust `10`, blocks `2`, minTrust `0`, msg `"sms_job_negro_scratch_2"`.
  3. `job_negro_clamp_1`: `RemoveClamp`, target `1`, cash `65`, xp `25`, trust `14`, blocks `2`, minTrust `30`, msg `"sms_job_negro_clamp_1"`.
  4. `job_negro_sell_2`: `SellItems`, target `2`, cash `85`, xp `30`, trust `15`, blocks `3`, minTrust `60`, msg `"sms_job_negro_sell_2"`.
- **La Beba (`la_beba`) — laburo rápido y doble fila**:
  1. `job_beba_park_2`: `ParkCars`, target `2`, cash `35`, xp `15`, trust `10`, blocks `2`, minTrust `0`, msg `"sms_job_beba_park_2"`.
  2. `job_beba_windshield_2`: `CleanWindshields`, target `2`, cash `30`, xp `12`, trust `8`, blocks `2`, minTrust `0`, msg `"sms_job_beba_windshield_2"`.
  3. `job_beba_doublepark_1`: `ParkCars` (`RequireIllegalZone = true`), target `1`, cash `55`, xp `22`, trust `12`, blocks `2`, minTrust `30`, msg `"sms_job_beba_doublepark_1"`.
  4. `job_beba_sell_3`: `SellItems`, target `3`, cash `75`, xp `25`, trust `14`, blocks `3`, minTrust `60`, msg `"sms_job_beba_sell_3"`.
- **El Cabo Sosa (`cabo_sosa`) — arreglos, cobertura y calle tranquila**:
  1. `job_sosa_park_clean_3`: `ParkCars`, target `3`, cash `40`, xp `15`, trust `10`, blocks `2`, minTrust `0`, msg `"sms_job_sosa_park_clean_3"`.
  2. `job_sosa_bribe_1`: `ResolveBribe` (`RequireAcceptedBribe = true`), target `1`, cash `50`, xp `20`, trust `15`, blocks `2`, minTrust `0`, msg `"sms_job_sosa_bribe_1"`.
  3. `job_sosa_clamp_clean_1`: `RemoveClamp`, target `1`, cash `70`, xp `25`, trust `14`, blocks `2`, minTrust `30`, msg `"sms_job_sosa_clamp_clean_1"`.
  4. `job_sosa_bribe_2`: `ResolveBribe` (`RequireAcceptedBribe = true`), target `2`, cash `110`, xp `35`, trust `16`, blocks `3`, minTrust `60`, msg `"sms_job_sosa_bribe_2"`.

### 4.5 `StreetJobBoard.cs`
Constantes:
- `public const int MaxActiveJobs = 2;`

Estructura `ActiveStreetJob`:
- `StreetJobDefinition Definition { get; }`
- `int Progress { get; }`
- `int BlocksRemaining { get; }`
- `StreetJobStatus Status { get; }`
- `int AssignedDay { get; }`
- `TimeBlock AssignedBlock { get; }`

Fórmulas de recompensa por confianza (bonus pasivo de progresión social):
- Multiplicador de pago en efectivo:
  - `Unknown` (0–29): `1.00f`
  - `Known` (30–59): `1.10f`
  - `Trusted` (60–89): `1.20f`
  - `InnerCircle` (90–100): `1.35f`
- `finalCash = Mathf.RoundToInt(def.RewardCash * GetTrustRewardMultiplier(trustBefore))`

Métodos públicos:
- Constructor `(IReadOnlyList<StreetJobDefinition> catalog, ContactTrustState trustState, WalletSystem wallet = null, int seed = 20261226)`
- Propiedades: `IReadOnlyList<ActiveStreetJob> ActiveJobs`, `ContactTrustState TrustState`, `int CompletedCount`, `int ExpiredCount`
- `IReadOnlyList<ActiveStreetJob> RotateOnTimeBlock(int dayNumber, TimeBlock block)`:
  1. Decrementa `BlocksRemaining` en las activas; las que llegan a `<= 0` pasan a `Expired`, se quitan de `_activeJobs`, incrementan `ExpiredCount` y emiten `StreetJobUpdatedEvent(..., "Expired")`. *(No duplica procesamiento si ya se procesó el mismo `(dayNumber, block)`.)*
  2. Mientras `_activeJobs.Count < MaxActiveJobs`, elige candidatas del catálogo con `def.MinTrust <= TrustState.GetTrust(def.ContactId)` que no estén activas actualmente (evitando repetir el mismo `ContactId` si hay alternativas disponibles).
  3. Agrega la nueva oferta, publica `StreetJobUpdatedEvent(jobId, contactId, 0, target, "Assigned")` y `PhoneMessageReceivedEvent(displayName, def.MessageKey)`.
- `IReadOnlyList<ActiveStreetJob> ReportProgress(StreetJobObjectiveType type, int amount = 1, string zoneId = null, bool isIllegalZone = false, bool bribeAccepted = false)`:
  1. Si `amount <= 0`, no hace nada.
  2. Evalúa todas las `ActiveJobs` coincidentes en `ObjectiveType`:
     - Si `!string.IsNullOrEmpty(def.TargetZoneId)` y no coincide `zoneId`, se omite.
     - Si `def.RequireIllegalZone && !isIllegalZone`, se omite.
     - Si `def.RequireAcceptedBribe && !bribeAccepted`, se omite.
  3. Incrementa `Progress = Min(TargetCount, Progress + amount)`.
  4. Si `Progress < TargetCount`, emite `StreetJobUpdatedEvent(..., "Progressed")`.
  5. Si `Progress >= TargetCount`, marca `Completed`, calcula `finalCash`, llama `_wallet?.AddMoney(finalCash, TransactionSource.WorkerIncome)`, suma `TrustState.AddTrust(contactId, def.RewardTrust)`, incrementa `CompletedCount`, remueve de `_activeJobs`, emite `StreetJobCompletedEvent` y `PhoneMessageReceivedEvent(displayName, "sms_job_completed")`.
  6. Retorna la lista de trabajos completados en esta llamada (para que `StreetJobsRuntime` otorgue XP en `ProgressionRuntime` si está disponible).

### 4.6 Edge cases (`StreetJobs`)
- `WalletSystem == null`: completa igual y emite `StreetJobCompletedEvent` con `CashReward` calculado (no lanza excepción).
- Mismo `(dayNumber, block)` disparado dos veces: `RotateOnTimeBlock` es idempotente y no decrementa ni rellena dos veces.
- Múltiples trabajos activos con el mismo `ObjectiveType`: un único evento avanza a ambos.
- Catálogo vacío o sin elegibles por `MinTrust`: el tablero queda con `< MaxActiveJobs` sin loop infinito.
- `amount <= 0`: se ignora silenciosamente.
- No hay dependencia directa de `StreetJobsRuntime` hacia `BurnerPhoneUI`: todo fluye vía `PhoneMessageReceivedEvent`.

### 4.7 `StreetJobsRuntime.cs` (`MonoBehaviour`)
Namespace: `Cuidacoches.Gameplay.Jobs`.

**API Pública:**
- `public StreetJobBoard Board { get; }`
- `public ContactTrustState TrustState { get; }`
- `public void Configure(WalletSystem wallet, ContactTrustState sharedTrust = null, IReadOnlyList<StreetJobDefinition> catalog = null, ProgressionRuntime progression = null, int seed = 20261226)`
- `public void TriggerInitialRotation(int dayNumber, TimeBlock block)`
- `public bool DebugForceAssign(string jobId, int dayNumber = 1, TimeBlock block = TimeBlock.Morning)`

**Suscripciones en `OnEnable` / `OnDisable`:**
- `TimeBlockChangedEvent` → `Board.RotateOnTimeBlock(evt.DayNumber, evt.TimeBlock)`
- `ParkingCompletedEvent` → `ReportProgress(ParkCars, 1, evt.ZoneId, isIllegalZone: evt.IsIllegalZone)` (ignora `ParkingGrade.Crashed`)
- `WindshieldCleanedEvent` → `ReportProgress(CleanWindshields, 1)` (ignora si `WasInsulted && TipAmount <= 0`)
- `CarScratchedEvent` → `ReportProgress(ScratchCars, 1)`
- `CarLootedEvent` → `ReportProgress(LootCars, 1)`
- `ItemSoldEvent` → `ReportProgress(SellItems, Mathf.Max(1, evt.Quantity))`
- `BribeResolvedEvent` → `ReportProgress(ResolveBribe, 1, evt.ZoneId, bribeAccepted: evt.Outcome == "Accepted")`
- `ClampRemovedEvent` → `ReportProgress(RemoveClamp, 1, evt.ZoneId)`

Cuando un trabajo se completa y `_progression != null && def.RewardXp > 0`, llama `_progression.AwardXp(def.RewardXp)`. Al recibir nuevos mensajes, puede publicar `PlaySfxEvent(SfxCueId.PhoneBuzz, transform.position, 0.7f)`.

---

## 5. Feature 2 — El Arreglo con la Gorra (`Cuidacoches.Gameplay.Crime`)

### 5.1 `BribeEnums.cs`
```csharp
namespace Cuidacoches.Gameplay.Crime
{
    public enum BribeOutcome
    {
        Accepted,
        RejectedHigherFine,
        NoFunds
    }
}
```

### 5.2 `BribeLedger.cs`
Registro de cuotas de protección pagadas por `zoneId`.

**Constantes:**
- `public const int BaseProtectionCost = 45;`
- `public const float ProtectedHeatMultiplier = 0.45f;` (reduce 55% el heat de faltas menores y el riesgo base de inspector)
- `public const float ProtectedInspectorRiskMultiplier = 0.35f;` (reduce 65% la chance de inspector municipal en doble fila)
- `public const int DefaultProtectionDurationBlocks = 3;`

**Registro interno `ZoneProtectionRecord`:**
- `string ZoneId { get; }`
- `int BlocksRemaining { get; }`
- `int LastPaidAmount { get; }`

**Fórmula de costo de protección:**
- Base: `BaseProtectionCost` (`45`)
- Descuento por confianza con `cabo_sosa`:
  - `Unknown` (0–29): `0%`
  - `Known` (30–59): `10%`
  - `Trusted` (60–89): `20%`
  - `InnerCircle` (90–100): `35%`
- `cost = Mathf.Max(10, Mathf.RoundToInt(BaseProtectionCost * (1f - trustDiscount)))`

**Métodos públicos:**
- `int CalculateProtectionCost(int caboSosaTrust)`
- `bool TryPayProtection(string zoneId, WalletSystem wallet, int caboSosaTrust, int durationBlocks = DefaultProtectionDurationBlocks, int customCost = -1)`
  - Valida `!string.IsNullOrEmpty(zoneId)` y `wallet != null`.
  - Si `wallet.TrySpend(cost, TransactionSource.PoliceFine)` tiene éxito, guarda/renueva el registro con `BlocksRemaining = Mathf.Max(1, durationBlocks)` (si ya existía, toma `Mathf.Max(existing, durationBlocks)` o suma hasta máx. `6` bloques) y retorna `true`.
- `bool IsZoneProtected(string zoneId)`
- `int GetRemainingBlocks(string zoneId)`
- `int GetProtectedZoneCount()`
- `float GetMinorHeatMultiplier(string zoneId)` → `ProtectedHeatMultiplier` si protegida, `1f` si no.
- `float GetInspectorRiskMultiplier(string zoneId)` → `ProtectedInspectorRiskMultiplier` si protegida, `1f` si no.
- `void TickTimeBlock(int dayNumber, TimeBlock block)` (idempotente por `(dayNumber, block)`; decrementa `BlocksRemaining` y elimina expirados).
- `void GrantProtectionDirect(string zoneId, int durationBlocks, int paidAmount = 0)` (útil para tests o cuando una coima callejera deja la cuadra cubierta por 1 bloque).
- `void ClearAll()`.

### 5.3 `BribeNegotiationLogic.cs`
Lógica pura de negociación en encuentros con la policía (`1–2★` únicamente).

**Constantes:**
- `public const int MinNegotiableStars = 1;`
- `public const int MaxNegotiableStars = 2;`
- `public const int BaseBribePerStar = 35;`
- `public const int RecidivismPenaltyPerAttempt = 15;`
- `public const float MaxRecidivismPenaltyMultiplier = 2.0f;`
- `public const float RejectedFineMultiplier = 1.6f;`
- `public const float BaseAcceptChance1Star = 0.72f;`
- `public const float BaseAcceptChance2Stars = 0.45f;`
- `public const float MinAcceptChance = 0.15f;`
- `public const float MaxAcceptChance = 0.95f;`

**Struct `BribeNegotiationRequest`:**
- `string ZoneId`
- `int WantedStars`
- `int RecentBribeCount` (reincidencia en el día/bloque)
- `int CaboSosaTrust` (`0..100`)
- `bool ZoneProtected`
- `int CashOffered` (opcional; si es `<= 0` y no se fuerza ítem, se usa el `RequiredAmount` calculado)
- `int SelectedInventorySlot` (`-1` si no se ofrece ítem)
- `int ItemQuantityToOffer` (default `1`)
- `float Roll01Override` (`-1f` usa RNG interno/inyectado)

**Struct `BribeNegotiationResult`:**
- `BribeOutcome Outcome`
- `int RequiredAmount`
- `int CashPaid`
- `int ItemValuePaid`
- `int ItemsConsumed`
- `int HigherFineAmount` (solo `> 0` en `RejectedHigherFine`)
- `float AcceptanceChance`
- `bool ProtectionGranted`
- `string ZoneId`

**Fórmulas exactas:**
1. **Validación de estrellas**:
   - Si `WantedStars < 1` o `WantedStars > 2` (ej. `0★` o `3★`): no es negociable → retorna `RejectedHigherFine` con `HigherFineAmount = 0` si `WantedStars == 0`, o `HigherFineAmount = Mathf.RoundToInt(BaseBribePerStar * WantedStars * RejectedFineMultiplier)` si `WantedStars >= 3` (`AcceptanceChance = 0f`).
2. **Monto exigido (`CalculateRequiredBribe`)**:
   - `baseAmount = BaseBribePerStar * wantedStars`
   - `recidivism = baseAmount * Mathf.Min(MaxRecidivismPenaltyMultiplier - 1f, recentBribeCount * (RecidivismPenaltyPerAttempt / (float)BaseBribePerStar))`
     *(Ejemplo con 1★: 0 reincidencias = `$35`, 1 = `$50`, 2 = `$65`, tope `2.0x` = `$70`.)*
   - `trustDiscount = Clamp01(caboSosaTrust / 100f * 0.35f)` (hasta -35% en `100` confianza)
   - `zoneFactor = zoneProtected ? 0.75f : 1.0f`
   - `required = Mathf.Max(15, Mathf.RoundToInt((baseAmount + recidivism) * (1f - trustDiscount) * zoneFactor))`
3. **Probabilidad de aceptación (`CalculateAcceptanceChance`)**:
   - `baseChance = wantedStars == 1 ? BaseAcceptChance1Star : BaseAcceptChance2Stars`
   - `trustBonus = (caboSosaTrust / 100f) * 0.25f`
   - `zoneBonus = zoneProtected ? 0.15f : 0f`
   - `recidivismPenalty = Mathf.Min(0.30f, recentBribeCount * 0.08f)`
   - `overpayBonus = Clamp((totalOffered - required) / (float)required * 0.25f, 0f, 0.20f)`
   - `chance = Clamp(baseChance + trustBonus + zoneBonus + overpayBonus - recidivismPenalty, MinAcceptChance, MaxAcceptChance)`
4. **Valoración de ítems de `InventoryBag`**:
   - Para el slot seleccionado (`slot >= 0 && slot < bag.Slots.Count` con `Item != null && Count > 0`):
     - `unitValue = item.SellValue > 0 ? item.SellValue : item.Price`
     - Ítem ilegal (`item.IsIllegal`) recibe `+15%` de interés para el policía corrupto (`Mathf.RoundToInt(unitValue * 1.15f)`).
     - `itemOffer = unitValueAdjusted * Min(itemQuantityToOffer, slot.Count)`
5. **Fondos insuficientes**:
   - Si `cashAvailable + itemOffer < required` → retorna `BribeOutcome.NoFunds` sin descontar plata ni ítems.
6. **Resolución del tiraje (`roll < chance`)**:
   - `Accepted`: consume primero el ítem ofrecido (si aplica) y luego el efectivo faltante vía `wallet.TrySpend(cashToPay, TransactionSource.PoliceFine)`. Si `WantedStars == 1 && !ZoneProtected && totalOffered >= required`, otorga cobertura corta de 1 bloque (`ProtectionGranted = true`).
   - `RejectedHigherFine`: **no** entrega el beneficio; calcula `HigherFineAmount = Mathf.RoundToInt(required * RejectedFineMultiplier)` y descuenta `Min(wallet.Balance, HigherFineAmount)` vía `TransactionSource.PoliceFine` (nunca deja saldo negativo).

### 5.4 `CorruptCopTipoffLogic.cs`
Lógica pura para avisos SMS previos a `event_police_raid`.

**Constantes:**
- `public const string PoliceRaidEventId = "event_police_raid";`
- `public const int MinTrustForTipoff = 30;` (`ContactTrustState.KnownThreshold`)
- `public const string TipoffMessageKey = "sms_cabo_sosa_raid_tipoff";`

**Struct `TipoffDecision`:**
- `bool ShouldSend`
- `string ZoneId`
- `int TrustLevel`
- `bool ViaProtectionLedger`
- `string MessageKey`

**Método `EvaluateRaidTipoff(string eventId, string zoneId, int caboSosaTrust, BribeLedger ledger, int dayNumber, TimeBlock block)`:**
1. Solo aplica si `eventId == "event_police_raid"`.
2. Control anti-spam: máximo 1 aviso por `(dayNumber, block, zoneId)` (o global si `zoneId` es vacío).
3. Condición de envío: `caboSosaTrust >= MinTrustForTipoff || (ledger != null && (ledger.IsZoneProtected(zoneId) || ledger.GetProtectedZoneCount() > 0))`.
4. Si cumple, marca el cooldown, retorna `ShouldSend = true` con `ViaProtectionLedger = (caboSosaTrust < MinTrustForTipoff)` y `MessageKey = TipoffMessageKey`.

### 5.5 Edge cases (`PoliceBribe`)
- `0★` o `3★`: nunca descuentan ítems ni generan `Accepted`.
- `InventoryBag` vacío o slot inválido: cae de forma segura a oferta solo en efectivo.
- Saldo menor que `HigherFineAmount` en `RejectedHigherFine`: cobra solo `wallet.Balance`, sin saldo negativo.
- Coima aceptada con `SelectedInventorySlot` válido cuyo ítem vale `>= required`: `CashPaid = 0`, `ItemsConsumed > 0`.
- Reincidencia acumulada (`_recentAttempts`) se reinicia en `TimeBlockChangedEvent`.
- `PoliceTipoffReceivedEvent` se emite al escuchar `CityEventStartedEvent("event_police_raid", zoneId)` sin tocar `CityEventSystem` ni `PoliceRaidController`.

### 5.6 `PoliceBribeRuntime.cs` (`MonoBehaviour`)
Namespace: `Cuidacoches.Gameplay.Crime`.

**API Pública:**
- `public BribeLedger Ledger { get; }`
- `public BribeNegotiationLogic Negotiation { get; }`
- `public CorruptCopTipoffLogic TipoffLogic { get; }`
- `public int RecentBribeAttempts { get; }`
- `public void Configure(WalletSystem wallet, InventoryBag inventory, ContactTrustState contactTrust = null, CrimeWitnessSystem witnessSystem = null, int rngSeed = 20261226)`
- `public bool TryBuyZoneProtection(string zoneId, int durationBlocks = BribeLedger.DefaultProtectionDurationBlocks)`
- `public BribeNegotiationResult AttemptBribe(string zoneId, int wantedStars, int cashOffered = 0, int inventorySlotIndex = -1, int itemQuantity = 1, float rollOverride = -1f)`
  - Publica `BribeResolvedEvent`.
  - Si `Outcome == Accepted` y `ProtectionGranted`, llama `Ledger.GrantProtectionDirect(zoneId, 1, result.CashPaid)`.
  - Si `Outcome == Accepted` y `_witnessSystem != null`, reduce 1 estrella o limpia si tenía `<= 1` estrella (`RecognitionState.DecayOnBlockOrSleep(wantedStars == 1 ? 1 : 2)`).
  - Si `Outcome == RejectedHigherFine`, incrementa `_recentBribeAttempts`.
- `public bool TryGetZoneProtectionCost(string zoneId, out int cost)`

**Suscripciones en `OnEnable` / `OnDisable`:**
- `TimeBlockChangedEvent` → `Ledger.TickTimeBlock(evt.DayNumber, evt.TimeBlock)`, reinicia `_recentBribeAttempts = 0` y actualiza `_currentDay`/`_currentBlock`.
- `CityEventStartedEvent` → evalúa `TipoffLogic.EvaluateRaidTipoff(...)`; si `ShouldSend == true`, publica `PoliceTipoffReceivedEvent`, `PhoneMessageReceivedEvent("El Cabo Sosa", TipoffMessageKey)` y `PlaySfxEvent(SfxCueId.PhoneBuzz, transform.position, 0.8f)`.

---

## 6. Feature 3 — Doble Fila & Cepo Municipal (`Cuidacoches.Gameplay.Parking`)

### 6.1 `DoubleParkEnums.cs`
```csharp
namespace Cuidacoches.Gameplay.Parking
{
    public enum ClampPhase
    {
        None,
        Warning,
        Clamped,
        Resolved
    }

    public enum ClampResolutionMethod
    {
        SweetTalk,
        ValetReposition,
        SawClamp
    }
}
```

### 6.2 `DoubleParkPolicy.cs`
Lógica pura de incentivo y riesgo al estacionar en `IsIllegalZone == true` (sin modificar `CurbSpaceSolver.cs`).

**Constantes:**
- `public const float BaseIllegalTipMultiplier = 1.5f;`
- `public const float PeakHourTipMultiplier = 1.85f;`
- `public const float MatchDayPeakTipMultiplier = 2.2f;`
- `public const float RainRiskMultiplier = 0.80f;` (lluvia reduce ronda de inspectores)
- `public const float BaseInspectorChance = 0.30f;`
- `public const float MatchDayInspectorChanceBonus = 0.15f;`
- `public const float PoliceRaidInspectorBonus = 0.25f;`
- `public const float WarningWindowSeconds = 10f;`

**Fórmulas exactas:**
1. `float GetTipMultiplier(TimeBlock block, bool isMatchDay, bool isNightRush = false)`:
   - Si `isMatchDay && (block == TimeBlock.Afternoon || isNightRush)` → `2.2f` (`MatchDayPeakTipMultiplier`).
   - Si `block == TimeBlock.Afternoon || isMatchDay` → `1.85f` (`PeakHourTipMultiplier`).
   - Resto (`Morning` / `Night` normal) → `1.5f` (`BaseIllegalTipMultiplier`).
2. `int CalculateBonusTip(int baseTipPaid, TimeBlock block, bool isMatchDay, bool isNightRush = false)`:
   - Si `baseTipPaid <= 0` → `0`.
   - `mult = GetTipMultiplier(block, isMatchDay, isNightRush)`
   - Retorna `Mathf.RoundToInt(baseTipPaid * (mult - 1f))` (solo el **extra** sobre la propina base ya pagada por `ParkingGuideController`, evitando duplicar el pago).
3. `float CalculateInspectorRisk(float ledgerRiskMultiplier, bool isMatchDay, bool isPoliceRaidActive, bool isRaining)`:
   - `raw = BaseInspectorChance + (isMatchDay ? MatchDayInspectorChanceBonus : 0f) + (isPoliceRaidActive ? PoliceRaidInspectorBonus : 0f)`
   - `raw *= Mathf.Clamp(ledgerRiskMultiplier, 0.1f, 2f)`
   - Si `isRaining`, `raw *= RainRiskMultiplier`.
   - Retorna `Mathf.Clamp(raw, 0.05f, 0.95f)`.
4. `bool ShouldTriggerInspector(float risk01, float roll01)` → `roll01 < Mathf.Clamp01(risk01)`.

### 6.3 `MunicipalClampState.cs`
Gestiona los autos en doble fila bajo advertencia o con cepo aplicado.

**Constantes:**
- `public const string ClampIronItemId = "item_clamp_iron";`
- `public const int ClampIronSellValue = 35;`
- `public const int SweetTalkFallbackCost = 20;`
- `public const float SweetTalkBaseChance = 0.50f;`
- `public const int ClampLockpickPins = 2;`
- `public const float ClampLockpickGreenZone = 0.28f;`
- `public const float ClampLockpickSpeed = 0.95f;`

**Clase `ClampRecord`:**
- `string CarId { get; }`
- `string ZoneId { get; }`
- `Vector3 Position { get; }`
- `ClampPhase Phase { get; internal set; }`
- `float RemainingWarningSeconds { get; internal set; }`
- `LockpickMinigameLogic ActiveSawLogic { get; internal set; }` (reutiliza `LockpickMinigameLogic` puro!)
- `ClampResolutionMethod? ResolvedBy { get; internal set; }`

**Estructura `ClampResolutionResult`:**
- `bool Success`
- `ClampResolutionMethod Method`
- `string CarId`
- `string ZoneId`
- `string DroppedItemId` (`"item_clamp_iron"` solo en `SawClamp` exitoso)
- `bool EmittedCrime` (`true` si `SawClamp` y había testigo)
- `bool TriggeredAlarm` (si falló el minijuego de sierra)
- `int CashPaid` (si pagó coima/tasa rápida en `SweetTalk` fallido opcional)

**Métodos públicos:**
- `IReadOnlyList<ClampRecord> Records { get; }`
- `int ActiveWarningCount { get; }`
- `int ActiveClampedCount { get; }`
- `IReadOnlyList<string> PendingDroppedItemIds { get; }` (fallback si no hay `ItemSO` de `item_clamp_iron` asignado)
- `ClampRecord StartWarning(string carId, string zoneId, Vector3 position, float warningWindowSeconds = DoubleParkPolicy.WarningWindowSeconds)`
  - Idempotente por `carId`: si ya existe un registro activo (`Warning` o `Clamped`), lo retorna sin duplicarlo.
- `IReadOnlyList<ClampRecord> Tick(float deltaTime)`:
  - Decrementa `RemainingWarningSeconds` de cada `Warning`.
  - Cuando llega a `<= 0`, transiciona a `ClampPhase.Clamped` y lo incluye en la lista retornada (para que `DoubleParkClampRuntime` emita `VehicleClampedEvent(..., isActiveClamp: true)`).
- `ClampRecord GetRecord(string carId)`
- `ClampResolutionResult TryResolveSweetTalk(string carId, int caboSosaTrust, bool zoneProtected, float roll01Override = -1f, WalletSystem wallet = null)`:
  - Válido en `Warning` o `Clamped`.
  - `chance = Clamp(SweetTalkBaseChance + (caboSosaTrust / 100f) * 0.30f + (zoneProtected ? 0.20f : 0f), 0.15f, 0.95f)`.
  - Si éxito: marca `Resolved`, `ResolvedBy = SweetTalk`, retorna `Success = true`.
  - Si fallo y `wallet != null && wallet.TrySpend(SweetTalkFallbackCost, TransactionSource.PoliceFine)`: marca `Resolved` con `CashPaid = SweetTalkFallbackCost`, `Success = true`.
  - Si fallo sin fondos: permanece en el mismo estado, `Success = false`.
- `ClampResolutionResult TryResolveValetReposition(string carId)`:
  - **Solo válido en `ClampPhase.Warning`** (no se puede mover el auto cuando el cepo ya está puesto).
  - Marca `Resolved`, `ResolvedBy = ValetReposition`, retorna `Success = true`.
- `LockpickMinigameLogic BeginSawClamp(string carId, int pins = ClampLockpickPins, float greenZone = ClampLockpickGreenZone, float speed = ClampLockpickSpeed)`:
  - **Solo válido en `ClampPhase.Clamped`**.
  - Crea/retorna una instancia pura de `LockpickMinigameLogic` (sin tocar `SimpleLockpickMinigame.cs`).
- `ClampResolutionResult ResolveSawClampStrike(string carId, bool hasWitness, InventoryBag inventory = null, ItemSO clampIronAsset = null)`:
  - Ejecuta `ActiveSawLogic.TryStrikePin()`.
  - Si `Completed`: marca `Resolved`, `ResolvedBy = SawClamp`, agrega `clampIronAsset` a `inventory` (o registra `"item_clamp_iron"` en `PendingDroppedItemIds`), retorna `Success = true`, `DroppedItemId = "item_clamp_iron"`, `EmittedCrime = hasWitness`.
  - Si `Failed`: limpia `ActiveSawLogic` (permitiendo reintento posterior o intervención policial) y retorna `Success = false`, `TriggeredAlarm = strike.TriggeredAlarm`.
  - Si sigue en progreso: retorna `Success = false`, `TriggeredAlarm = false`.
- `void ClearResolved()`.

### 6.4 Edge cases (`DoubleParkClamp`)
- `ParkingCompletedEvent` con `IsIllegalZone == false`: se ignora por completo.
- `ParkingCompletedEvent` con `Grade == ParkingGrade.Crashed`: no entrega bonus de propina por doble fila.
- `TryResolveValetReposition` sobre un auto ya en `Clamped`: retorna `Success = false` sin cambiar estado.
- `BeginSawClamp` sobre un auto en `Warning`: retorna `null`.
- Si `SawClamp` se completa con testigo (`hasWitness == true`): el runtime publica `CrimeCommittedEvent(CrimeType.Vandalism, pos, "Player", 10f, CrimeMaskUtility.IsPlayerMasked())` y `ClampRemovedEvent(..., wasWitnessed: true)`.
- Si `SawClamp` se completa con `inventory` lleno o `clampIronAsset == null`: nunca falla silenciosamente; agrega `"item_clamp_iron"` a `PendingDroppedItemIds` para recolección o venta posterior.

### 6.5 `DoubleParkClampRuntime.cs` (`MonoBehaviour`)
Namespace: `Cuidacoches.Gameplay.Parking`.

**API Pública:**
- `public MunicipalClampState ClampState { get; }`
- `public void Configure(WalletSystem wallet, InventoryBag inventory = null, BribeLedger bribeLedger = null, CrimeWitnessSystem witnessSystem = null, ItemSO clampIronItem = null, int rngSeed = 20261226)`
- `public void SetWorldContext(TimeBlock block, bool isMatchDay, bool isPoliceRaidActive, bool isRaining)` (también se actualiza automáticamente por eventos).
- `public int GetLastBonusTip()`
- `public ClampResolutionResult ResolveSweetTalk(string carId, int caboSosaTrust = 0, float rollOverride = -1f)`
- `public ClampResolutionResult ResolveValetReposition(string carId)`
- `public LockpickMinigameLogic BeginSawClamp(string carId)`
- `public ClampResolutionResult StrikeSawClamp(string carId)`
- `public bool TriggerWarningForTesting(string carId, string zoneId, Vector3 position, float warningSeconds = DoubleParkPolicy.WarningWindowSeconds)`

**Suscripciones en `OnEnable` / `OnDisable`:**
- `ParkingCompletedEvent`:
  - Si `!evt.IsIllegalZone`, ignora.
  - Si `evt.Grade != ParkingGrade.Crashed` y `evt.TipAmount > 0`: calcula `bonus = DoubleParkPolicy.CalculateBonusTip(...)` y llama `_wallet?.AddMoney(bonus, TransactionSource.ParkingTip)`.
  - Evalúa riesgo con `DoubleParkPolicy.CalculateInspectorRisk(_bribeLedger?.GetInspectorRiskMultiplier(evt.ZoneId) ?? 1f, _isMatchDay, _isPoliceRaidActive, _isRaining)`.
  - Si `ShouldTriggerInspector(...)`: llama `ClampState.StartWarning(carId, evt.ZoneId, position)` y publica `VehicleClampedEvent(..., isActiveClamp: false)`.
- `TimeBlockChangedEvent` → actualiza `_currentBlock`.
- `WeatherChangedEvent` → actualiza `_isRaining = evt.WeatherType == WeatherType.Rain`.
- `CityEventStartedEvent` / `CityEventEndedEvent` → actualiza `_isMatchDay` (`"event_match_day"`) y `_isPoliceRaidActive` (`"event_police_raid"`).

**`Update()`:**
- Llama `ClampState.Tick(Time.deltaTime)`; por cada auto que recién pasó a `Clamped`, publica `VehicleClampedEvent(rec.CarId, rec.ZoneId, rec.Position, 0f, isActiveClamp: true)` y opcionalmente `PlaySfxEvent(SfxCueId.Scrape, rec.Position, 0.8f)`.
- Si hay algún `ClampRecord` con `ActiveSawLogic != null`, avanza `ActiveSawLogic.Tick(Time.deltaTime)`.

---

## 7. Claves de Localización (`UI_Strings`) — Solo SMS

No es obligatorio tocar `BurnerPhoneUI.cs`; para mostrar textos legibles en español al integrar contenido en la tabla `UI_Strings`:

| Clave | Emisor | Texto sugerido |
|---|---|---|
| `sms_job_negro_loot_1` | El Negro | "Necesito alguien con dedos largos. Sacá algo de un auto y te paso unos pesos." |
| `sms_job_negro_scratch_2` | El Negro | "Dos rayones a autos sin propina. Que se note quién manda en la cuadra." |
| `sms_job_negro_clamp_1` | El Negro | "Si ves un cepo puesto, serruchalo y traeme el fierro." |
| `sms_job_negro_sell_2` | El Negro | "Colocá 2 cosas en el reducidor hoy. Pago extra." |
| `sms_job_beba_park_2` | La Beba | "Acomodame 2 autos limpios este turno, rápido." |
| `sms_job_beba_windshield_2` | La Beba | "Mové el trapo: 2 parabrisas y te sumo un extra." |
| `sms_job_beba_doublepark_1` | La Beba | "Mandá uno en doble fila si te da la nafta. La propina paga doble." |
| `sms_job_beba_sell_3` | La Beba | "Liquidá 3 items y cerramos buena comisión." |
| `sms_cabo_sosa_raid_tipoff` | El Cabo Sosa | "Ojo que se larga razzia en tu zona. Guardá todo lo turbio." |
| `sms_job_sosa_park_clean_3` | El Cabo Sosa | "Mantené la cuadra ordenada: 3 autos bien estacionados." |
| `sms_job_sosa_bribe_1` | El Cabo Sosa | "Si te para la gorra, arreglá sin bardo y te cubro." |
| `sms_job_sosa_clamp_clean_1` | El Cabo Sosa | "Resolvé un cepo sin escándalo y nos entendemos." |
| `sms_job_sosa_bribe_2` | El Cabo Sosa | "Cerrá 2 arreglos prolijos. Hay buen premio." |
| `sms_job_completed` | *(contacto)* | "Bien ahí, trato hecho. Ya tenés la plata encima." |

*(Usar `sms_cabo_sosa_raid_tipoff` como clave canónica en `CorruptCopTipoffLogic.TipoffMessageKey`.)*

---

## 8. Plan Detallado de Tests EditMode

Todos en `Assets/_Project/Tests/EditMode/Track7/` (assembly `Cuidacoches.Tests.EditMode`):

1. **`Assets/_Project/Tests/EditMode/Track7/ContactTrustAndJobBoardTests.cs`**
   - `ContactTrustState_ClampsBetween0And100_AndMapsThresholds30_60_90`
   - `ContactTrustState_DisplayNamesMatchThreeContacts`
   - `StreetJobBoard_LimitsActiveJobsToTwo`
   - `StreetJobBoard_RotateOnTimeBlock_IsIdempotentForSameDayAndBlock`
   - `StreetJobBoard_ExpiresJobsAfterConfiguredBlocks_AndPublishesExpiredEvent`
   - `StreetJobBoard_ProgressesAndCompletesOnMatchingEvents_PaysWalletWithTrustBonus`
   - `StreetJobBoard_FiltersByMinTrustAndIllegalZoneAndAcceptedBribe`
   - `StreetJobBoard_EmitsPhoneMessageReceivedEventWithoutBurnerPhoneUI`
   - `StreetJobBoard_HandlesNullWalletAndEmptyCatalogSafely`

2. **`Assets/_Project/Tests/EditMode/Track7/StreetJobsRuntimeTests.cs`**
   - `Runtime_SubscribesToAllGameplayEvents_AndAdvancesJobs`
   - `Runtime_IgnoresCrashedParkingAndInsultedZeroTipWindshield`
   - `Runtime_BribeResolvedAndClampRemovedEvents_CompleteMatchingJobs`
   - `Runtime_UnsubscribesCleanlyOnDisable`

3. **`Assets/_Project/Tests/EditMode/Track7/BribeLedgerAndNegotiationTests.cs`**
   - `BribeLedger_CalculatesTrustDiscountedCost_AndGrantsProtection`
   - `BribeLedger_ReturnsReducedHeatAndInspectorRiskMultipliersWhenProtected`
   - `BribeLedger_ExpiresProtectionAfterBlocks_AndIsIdempotentPerBlock`
   - `BribeNegotiation_Rejects0StarsAnd3StarsWithoutConsumingItemsOrCash`
   - `BribeNegotiation_AppliesRecidivismPenaltyUpToCap_AndTrustDiscount`
   - `BribeNegotiation_AcceptsCashOnly_GrantsShortProtectionFor1Star`
   - `BribeNegotiation_AcceptsIllegalItemFromInventoryBag_With15PercentBonus`
   - `BribeNegotiation_RejectedHigherFine_DeductsCappedAtWalletBalance`
   - `BribeNegotiation_NoFunds_DoesNotModifyWalletOrInventory`

4. **`Assets/_Project/Tests/EditMode/Track7/CorruptCopTipoffTests.cs`**
   - `Tipoff_SendsSmsBeforePoliceRaid_WhenCaboSosaTrustAtLeast30`
   - `Tipoff_SendsSmsBeforePoliceRaid_WhenZoneIsProtectedInLedger`
   - `Tipoff_DoesNotSend_WhenLowTrustAndNoProtection`
   - `Tipoff_DoesNotSendForOtherEvents_AndRespectsBlockCooldown`
   - `PoliceBribeRuntime_PublishesTipoffAndPhoneMessage_OnPoliceRaidEvent`

5. **`Assets/_Project/Tests/EditMode/Track7/DoubleParkPolicyTests.cs`**
   - `DoubleParkPolicy_TipMultiplier_Returns150Base_185Peak_220MatchDayPeak`
   - `DoubleParkPolicy_CalculateBonusTip_ReturnsOnlyDeltaAboveBaseTip`
   - `DoubleParkPolicy_InspectorRisk_MitigatedByBribeLedger_AndRain`
   - `DoubleParkPolicy_InspectorRisk_IncreasedByMatchDayAndPoliceRaid`

6. **`Assets/_Project/Tests/EditMode/Track7/MunicipalClampStateTests.cs`**
   - `ClampState_StartWarning_IsIdempotentPerCarId`
   - `ClampState_TickTransitionsWarningToClampedAfter10Seconds`
   - `ClampState_SweetTalk_ResolvesWithHighTrustOrFallbackCash`
   - `ClampState_ValetReposition_SucceedsOnlyInWarningPhase`
   - `ClampState_BeginSawClamp_SucceedsOnlyInClampedPhase_AndReusesLockpickLogic`
   - `ClampState_SawClampSuccess_DropsClampIronOrRecordsPendingId`
   - `ClampState_SawClampSuccess_FlagsCrimeOnlyWhenWitnessed`
   - `ClampState_SawClampFailure_TriggersAlarmAndAllowsRetry`

7. **`Assets/_Project/Tests/EditMode/Track7/DoubleParkClampRuntimeTests.cs`**
   - `Runtime_IllegalParking_AwardsBonusTipAndSkipsLegalOrCrashed`
   - `Runtime_Tick_PublishesVehicleClampedEventWhenWarningExpires`
   - `Runtime_SawClampWithWitness_PublishesVandalismCrimeAndClampRemovedEvent`
   - `Runtime_IntegratesBribeLedgerRiskMitigationEndToEnd`

---

## 9. Criterios de Aceptación (Stage 7D)
- Solo `GameEvents.cs` modificado entre archivos existentes; `CoreEnums.cs`, `BurnerPhoneUI.cs`, `CurbSpaceSolver.cs`, `SimpleLockpickMinigame.cs`, `QuickFineJailHandler.cs` y `CityEventSystem.cs` intactos.
- Todos los scripts nuevos compilan bajo los `.asmdef` actuales sin referencias circulares.
- Los 7 archivos de tests EditMode en `Assets/_Project/Tests/EditMode/Track7/` pasan al 100%.
- Las 3 features interactúan exclusivamente a través de `EventBus` y referencias inyectadas por `Configure(...)` (aptas para tests puros sin escena).

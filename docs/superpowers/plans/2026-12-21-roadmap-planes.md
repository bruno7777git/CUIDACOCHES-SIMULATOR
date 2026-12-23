# Cuidacoches Simulator — Roadmap de Planes de Implementación (V1)

> **Specs fuente:** `docs/specs/00-vision-y-arquitectura.md` a `06-arquitectura-unity-y-roadmap-fase2.md`  
> **Criterio de partición:** La especificación de V1 cubre 6 subsistemas mayores independientes; siguiendo la regla de alcance modular, cada Hito tiene su propio plan ejecutable que entrega software compilable, testeado y jugable en Unity antes de pasar al siguiente.

---

## Orden de Planes (V1 — Pilares 1 y 2)

| Hito | Plan | Entregable jugable e independiente | Specs cubiertos | Estado |
|---|---|---|---|---|
| **Hito 1** | [`2026-12-21-hito-1-base-localizacion-y-estacionamiento.md`](./2026-12-21-hito-1-base-localizacion-y-estacionamiento.md) | Base modular (`Core`, `Data`, `Localization ES/EN`), FPS limpio, Cuadra 1 en greybox, Tetris de cordón, prototipo inicial de guía *"dale… ¡PARÁ!"*, personalidades de conductores, propinas y HUD minimalista | `00`, `01` (§1–3, §8), `05` (§4), `06` (§1–3, §5–6) | **Mergeado en `main`** |
| **Hito 2** | [`2026-12-21-hito-2-valet-semaforo-vidrios-y-rayado.md`](./2026-12-21-hito-2-valet-semaforo-vidrios-y-rayado.md) | 2 modos manuales al inicio (**Valet protagonista** + **guía manual *"dale… ¡PARÁ!"***) con **Auto-Park rápido (~3 s) desbloqueable por nivel**, **semáforo real**, limpieza interactiva de vidrios con mouse y rayado de autos | `01` (§1–6), `04` (semáforo) | **Mergeado en `main`** (64/64 tests) |
| **Hito 3** | [`2026-12-21-hito-3-supervivencia-vicios-carpa-y-almacen.md`](./2026-12-21-hito-3-supervivencia-vicios-carpa-y-almacen.md) | Necesidades vitales, **mear y hacer caca en la calle**, colillas/botellas, adicción permanente y escalable desde Día 1, buffs/resaca, carpa (dormir, stash, cartón alternativo), Almacén de Mala Fama y Save JSON | `02`, `06` (§4) | **Mergeado en `main`** (85/85 tests) |
| **Hito 4** | [`2026-12-22-hito-4-ia-calle-policia-cuidacoches-y-combate.md`](./2026-12-22-hito-4-ia-calle-policia-cuidacoches-y-combate.md) | `PerceptionSensor`, `CrimeWitnessSystem` (con `culpritMasked`), **violencia sandbox total**, `PoliceAI` (acoso, `FriskCheck`, refuerzos, arresto V1), `CuidacochesAI` unificado (conquista de Cuadras 2 y 3, robo de carpa, amigos) y combate melee + KO | `03`, `04` (propiedad de cuadras) | **Implementado en `main`** (118/118 tests) |
| **Hito 5** | [`2026-12-22-hito-5-barrio-ciclo-clima-eventos-y-vehiculos.md`](./2026-12-22-hito-5-barrio-ciclo-clima-eventos-y-vehiculos.md) | Barrio V1 completo (Cuadras 2 y 3 con defensores rivales), ciclo Mañana/Tarde/Noche, 5 climas, eventos (Boliche, Partido, Recital, Robo en tienda, Redada), Feria/Contacto y vehículos de pobre (carrito, patineta, bici, motito + bidón de nafta) | `01` (§7), `04` | **Implementado en `feat/hito-5-barrio-ciclo-clima-eventos`** (155/155 tests) |
| **Hito 6** | [`2026-12-22-hito-6-progresion-habilidades-celular-rasgos-y-audio.md`](./2026-12-22-hito-6-progresion-habilidades-celular-rasgos-y-audio.md) | Niveles + XP, árbol de habilidades de 3 ramas, Celular descartable 3D, rasgos de Nueva Partida, pase de arte low-poly "medio boludo" y audio final | `05` | **Implementado en `feat/hito-6-progresion-habilidades-celular-rasgos-y-audio`** (180/180 tests) |

---

## Fase 2 (Diferida — Hooks ya integrados desde Hitos 1–4)
- **Pilar 3:** Imperio multi-barrio, compra/robo de calles adicionales y contratación de cuidacoches NPC (`StreetZone.ownerId`, `assignedWorkerIds`, `IStreetIncomeSimulator`).
- **Cárcel jugable:** reemplazo de `QuickFineJailHandler` por `PrisonSceneJailHandler` vía `IJailFlowHandler`.
- **Apuestas clandestinas:** `TransactionSource.Gambling` + hooks en `CuidacochesAI` amigo y evento *Día de Partido*.
- **Robo de autos y robo a personas con máscara:** `IVehicleLockpickMinigame`, `GearSlot.FaceMask`, `CrimeCommittedEvent.culpritMasked` y `PlayerRecognitionState`.

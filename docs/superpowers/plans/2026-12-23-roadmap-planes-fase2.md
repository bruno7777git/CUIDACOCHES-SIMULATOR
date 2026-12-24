# Cuidacoches Simulator — Roadmap de Planes de Implementación (Fase 2)

> **Specs fuente:** `docs/specs/fase2/00-vision-y-arquitectura-fase2.md` a `06-edificios-3d-arquitectura-y-roadmap-fase2.md`
> **Prerrequisito:** V1 completa en `main` (Hitos 1–6 + Modo Dios + HUD Croto + NPCs 3D + cierre de huecos).
> **Enfoque elegido:** Enfoque 1 — Suite modular estilo V1 + 7 Hitos incrementales en orden "Mundo primero", con **Hito 13 (Modelos 3D de Edificios)** completamente desacoplado e independiente.

---

## Orden de Planes (Fase 2 — Hitos 7 a 13)

| Hito | Plan | Entregable jugable e independiente | Specs cubiertos | Dependencias | Estado |
|---|---|---|---|---|---|
| **Hito 7** | [`2026-12-23-hito-7-arreglos-calle-inventario-y-tiendas.md`](./2026-12-23-hito-7-arreglos-calle-inventario-y-tiendas.md) | Indicadores arriba de autos que buscan estacionar (`P` / `Valet`), movimiento real de NPCs civiles y cuidacoches, carteles luminosos al derecho, Hotbar Croto visible, Equipamiento (arma/máscara/ganzúa), Panel de Inventario/Carpa y UI de Tiendas (compra + venta) + carga completa de Save JSON | `fase2/01`, `fase2/06` (§2) | V1 (`main`) | **Plan listo** |
| **Hito 8** | [`2026-12-23-hito-8-mapa-4-barrios-territorio-y-defensa-autos.md`](./2026-12-23-hito-8-mapa-4-barrios-territorio-y-defensa-autos.md) | Escena abierta continua de **4 Barrios** (Urbano, Estadio, Peligroso, Ricos) caminables a pie, `DistrictActivationManager`, `AmbientParkedCarSpawner`, adquisición mixta de cuadras (líder rival + compra), invasiones/pérdida de cuadras descuidadas y defensa física de autos contra ladrones NPC | `fase2/02`, `fase2/06` (§2) | Hito 7 | **Plan listo** |
| **Hito 9** | [`2026-12-23-hito-9-reclutamiento-empleados-y-supervision.md`](./2026-12-23-hito-9-reclutamiento-empleados-y-supervision.md) | Indigentes reclutables en plazas/calles (aceptan o te mandan a cagar), empleados trabajando físicamente estacionando autos + `IStreetIncomeSimulator` remoto (pausado al dormir/cárcel), vagancia/afano interno, supervisión activa y pestaña Equipo en el Celular | `fase2/03`, `fase2/06` (§2) | Hito 8 | **Plan listo** |
| **Hito 10** | [`2026-12-23-hito-10-robos-mascara-y-reducidor.md`](./2026-12-23-hito-10-robos-mascara-y-reducidor.md) | Ganzúa + `SimpleLockpickMinigame` + saqueo interior (guantera y radio sin encender/manejar), asalto a peatones con arma obligatoria (entrega/pelea/fuga), Máscara + estado "Marcado" con testigos visuales y Kiosco Reducidor en Barrio Peligroso | `fase2/04`, `fase2/06` (§2) | Hito 7 + Hito 8 | **Plan listo** |
| **Hito 11** | [`2026-12-23-hito-11-carcel-jugable-rapida.md`](./2026-12-23-hito-11-carcel-jugable-rapida.md) | Escena compacta `Prison_01.unity` cargada aditivamente (`PrisonSceneJailHandler : IJailFlowHandler`), duración estricta `30–90 s`, 4 salidas (fianza, cumplir/cucheta, fuga con minijuego, botonear) y retorno limpio a Comisaría | `fase2/05` (§1), `fase2/06` (§2) | Hito 10 | **Plan listo** |
| **Hito 12** | [`2026-12-23-hito-12-garito-apuestas-clandestinas.md`](./2026-12-23-hito-12-garito-apuestas-clandestinas.md) | Garito clandestino con **interior 3D caminable directo** en Barrio Peligroso, `BlackjackEngine` + mesa física, `SlotMachineEngine` + máquinas físicas, `IGamblingGame` extensible y mini-redada con puerta trasera de escape | `fase2/05` (§2), `fase2/06` (§2) | Hito 8 | **Plan listo** |
| **Hito 13** *(Independiente)* | [`2026-12-23-hito-13-modelos-3d-edificios-schedule1.md`](./2026-12-23-hito-13-modelos-3d-edificios-schedule1.md) | Kit modular de 24 edificios 3D low-poly estilo *Schedule I* (Blender/FBX bajo `Visuals`, incl. `Bld_GaritoClandestino` hueco caminable y 4 props urbanos) reemplazando greybox sin tocar lógica | `fase2/06` (§1) | **Ninguna** *(ejecutable en cualquier orden)* | **Implementado en `feat/hito-13-edificios-3d`** (227/227 tests) |

---

## Notas de Ejecución
- **Regla de independencia del Hito 13:** el plan de modelos 3D de edificios puede ejecutarse antes, durante o después de los Hitos 7–12; si los barrios 2–4 todavía no existen al ejecutarlo, genera todos los `.fbx` y prefabs listos en `Assets/_Project/Prefabs/Buildings/` y reemplaza los edificios existentes en el Barrio Urbano de inmediato.
- **Idioma de commits:** todos los commits deben redactarse en **español**.
- **Verificación en cada hito:** cada plan exige compilar sin errores y correr la suite EditMode completa vía `unityMCP:run_tests` antes de cerrar el hito.

# 01 — Roadmap Maestro de Fase 3 (Hitos 14 a 20)

> **Prerrequisito:** Fase 2 completa en `main` (Hitos 1–13 + auditorías + celular interactivo + 333 EditMode + PlayMode smoke test + 0 warnings).
> **Guía de estilo obligatoria:** [`00-style-guide-ui-y-arte.md`](./00-style-guide-ui-y-arte.md) — estética **"Croto / Villero Estilizado"** (croto por dirección de arte, prolijo en ejecución).

---

## Orden de Hitos — Fase 3

| Hito | Nombre | Entregable jugable e independiente | Estado |
|---|---|---|---|
| **Hito 14** | **Unificación Visual Croto / Villero de Toda la UI** | Sprites procedurales crotos (`ProceduralUiSprites`: vidrio astillado, cinta aisladora/duct-tape, cartón roto/mojado, pizarra de almacén, fieltro gastado) aplicados a **Celular** (esquina rota + cinta + `H+ 23%`), **Inventario/Carpa**, **Tienda**, **Pausa**, **Garito (Blackjack/Tragaperras)** y **Hotbar/HUD** (incluyendo barra visual de Energía). | **Completado** |
| **Hito 15** | **Menú Principal y Flujo de Inicio (`MainMenu`)** | Pantalla de entrada estilizada en chapa/cartón callejero con **Continuar partida** (si hay save), **Nueva partida** con selector interactivo de **Rasgo Inicial** (*Alcohólico Funcional*, *Ex-Boxeador*, *Sin Carpa*), **Idioma (ES/EN)** y **Salir**. | **Completado** |
| **Hito 16** | **Atmósfera Viva (Luz Continua + Clima Visual)** | Interpolación suave de color/intensidad del sol y cielo por hora real en `TimeOfDaySystem`, faroles nocturnos, y partículas livianas de lluvia/nieve en `WeatherSystem`. | **Completado** |
| **Hito 17** | **NavMesh Real en los 4 Barrios** | Instalar `com.unity.ai.navigation`, bakear NavMesh en `Neighborhood_01.unity` y activar `NavMeshAgent` en los 40+ NPCs para que esquiven edificios y autos estacionados. | Pendiente |
| **Hito 18** | **Audio Callejero y Game Feel (Juice)** | Bocinas de autos, sirena policial en persecución, sonido de monedas/billetes, vibración/beep del celular, ambiente sonoro día/noche y *camera shake* sutil en golpes y choques. | Pendiente |
| **Hito 19** | **Vida Callejera y Mecánicas Emergentes** | Activar **acoso/cacheo policial de 3 s (`FriskCheck`)** con cooldown global, consecuencias reales en **zonas ilegales / doble fila (`DoubleParkLane`)**, y **cuidacoches amigos (`>= 70`)** enviando avisos al celular y asistiendo en peleas. | Pendiente |
| **Hito 20** | **Progresión de La Feria, Mejoras de Carpa y Build Playtest** | Catálogo completo de **La Feria** (chaleco, linterna, trapo/balde, poncho, celular, carpa), **mejoras de carpa** (más stash, candado, colchón), balanceo económico general y build Windows `.exe` probado. | Pendiente |

---

## Reglas de Cierre por Hito
- **0 errores y 0 warnings** en consola de Unity.
- **Suite EditMode + PlayMode 100% en verde** con tests de regresión para cada hito.
- **Commits siempre en español** en `main`.

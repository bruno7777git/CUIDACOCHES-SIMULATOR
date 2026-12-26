# 01 — Roadmap de Fase 4: Barrios, Avenidas y Tránsito/Manejo de Autos

> **Prerrequisito:** Fases 1, 2 y 3 completas y pusheadas en `main` (incluyendo corrección espacial de `Neighborhood_01.unity`, expansión inicial de los 4 barrios y NavMesh rebakeado).
> **Guía de estilo:** [`../fase3/00-style-guide-ui-y-arte.md`](../fase3/00-style-guide-ui-y-arte.md) — estética **"Croto / Villero Estilizado"**.

---

## Objetivo de Fase 4
Transformar el mapa actual en **4 barrios creíbles, conectados y vivos**, con **avenidas y calles bien diseñadas**, y mejorar a fondo **cómo circulan, giran, estacionan y se manejan los autos** (tanto tráfico IA como modo valet y vehículos propios).

---

## Bloques propuestos para iterar en Fase 4

| Hito | Nombre | Foco principal | Estado |
|---|---|---|---|
| **Hito 21** | **Avenidas, Calles y Señalización Vial** | Doble mano real, carriles marcados, sendas peatonales, cordones amarillos/rojos (zonas legales vs. ilegales visibles en el piso), intersecciones limpias, semáforos sincronizados y conexión fluida entre los 4 barrios. | Hecho (base vial Opción A v2 + despeje + NavMesh) |
| **Hito 22** | **Tránsito IA y Estacionamiento Fluido** | Mejorar `CarAIController` y `TrafficSpawner`: giros suaves en curvas y maniobras de estacionamiento, colas ordenadas sin encimarse, frenado realista ante semáforos/peatones/autos y entrada/salida natural de las avenidas. | Pendiente |
| **Hito 23** | **Manejo del Jugador (Valet y Vehículos Propios)** | Pulir la física, cámara, dirección, frenado y sensación de manejo en `ValetDriveController` y `PlayerPoorVehicleController` (sin tirones, buena respuesta de volante y reversa cómoda para estacionar). | Pendiente |
| **Hito 24** | **Identidad Visual y Vida en los 4 Barrios** | Vestir Urbano, Estadio, Peligroso y Ricos con props y arquitectura propia (árboles, postes, faroles nocturnos, tachos, carteles crotos, paradas de bondi, fachadas diferenciadas y accesos claros a todos los locales). | Pendiente |

---

## Notas para arrancar la nueva sesión
- Abrir `Neighborhood_01.unity` y revisar primero en vivo las prioridades del usuario sobre calles/avenidas y comportamiento de autos antes de tocar geometría o física.
- Mantener siempre: **0 errores, 0 warnings, EditMode + PlayMode 100% en verde y commits en español**.

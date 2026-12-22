# 00 — Visión General, Decisiones de Diseño y Arquitectura de Specs

> **Proyecto:** Cuidacoches Simulator  
> **Motor:** Unity 6 (URP 17.7.0, New Input System 6.7.0, 3D)  
> **Plataforma objetivo:** PC (Steam — Windows prioritario)  
> **Estado:** Especificación de diseño v1 (Pilares 1 y 2 completos + hooks para Fase 2)

---

## 1. Intención y el "Por Qué"

**Cuidacoches Simulator** es un simulador callejero en primera persona en 3D que mezcla **trabajo callejero físico y táctil**, **supervivencia urbana cruda** y **comedia negra caótica**.

El jugador encarna a un cuidacoches que empieza sin nada en la calle y tiene que ganarse cada moneda trabajando su cuadra: acomodar autos en espacios imposibles, frenar conductores a ojo entre paragolpes, limpiar vidrios, aguantar insultos, decidir si vengarse rayando un auto, cubrir necesidades básicas (hambre, sed, mear y cagar en la calle, dormir en su carpa), lidiar con adicciones y resacas, defender su cuadra a las piñas contra rivales, juntarse con cuidacoches amigos y esquivar a una policía que lo odia.

El objetivo de diseño es construir un juego **jugable durante muchas horas y altamente rejugable**, tomando como referente de tono, ritmo e interacción física a ***Schedule I***: estética estilizada y "media boluda", humor ácido con un trasfondo sucio y real, interfaz ultra limpia y una progresión adictiva que va de juntar monedas sueltas a dominar la economía de la calle con equipo, habilidades y "vehículos de pobre".

---

## 2. Objetivos, No-Objetivos y Anti-Objetivos

### Objetivos (Goals)
- **Minuto a minuto físico e hilarante:** estacionar autos, hacer valet ocasional, limpiar vidrios, pelear y escaparse de la policía tienen que ser divertidos desde los primeros 5 minutos.
- **Rejugabilidad real:** economía exigente al inicio que escala hacia el *endgame*, progresión por niveles, árbol de habilidades con estilos de juego distintos, climas y eventos variados.
- **Interfaz muy limpia:** pantalla despejada en primera persona; la información entra por feedback diegético, micro-indicadores sobrios y el celular descartable.
- **Arquitectura lista para crecer:** Pilares 1 y 2 construidos sobre módulos data-driven en Unity para poder sumar Fase 2 (imperio multi-barrio, contratar cuidacoches NPC, cárcel jugable y apuestas clandestinas) sin reescribir el código base.

### No-Objetivos en V1 (Explícitamente diferidos a Fase 2)
- **Gestión de imperio multi-barrio y contratación de cuidacoches NPC (Pilar 3):** se dejan los ganchos en el modelo de datos (`StreetZone`, economía, reputación), pero no se implementa en V1.
- **Gameplay profundo dentro de la cárcel:** en V1 el arresto se resuelve con multa, confiscación y paso de tiempo en comisaría (gancho `IJailFlowHandler` listo para Fase 2).
- **Apuestas clandestinas:** diferido a Fase 2 (gancho preparado junto a cuidacoches amigos y eventos de partido de fútbol).
- **Robo de autos (con minijuego para abrir puertas) y robo a personas (con sistema de máscara/identidad ante la policía):** diferidos a Fase 2 (ganchos arquitectónicos preparados en conducción, equipo y `CrimeWitnessSystem`).
- **Multijugador / Co-op:** V1 es 100% single-player.
- **Gráficos fotorealistas AAA:** se descartan por completo; el estilo es low-poly estilizado, expresivo y "medio boludo".

### Anti-Objetivos (Qué haría fracasar el juego aunque funcione técnicamente)
- **Estacionar convertido en un menú o en apretar "atrás/derecha" sin gracia:** debe sentirse físico, espacial y lleno de comedia emergente.
- **Supervivencia convertida en un fastidio constante:** comer, tomar agua, mear/cagar y la abstinencia deben generar situaciones graciosas y decisiones tácticas, no obligar al jugador a abrir menús cada 30 segundos.
- **Policía abusiva o injusta:** la policía odia al jugador y a veces busca pegarle o arrestarlo, pero siempre con reglas legibles, enfriamientos y formas claras de zafar.
- **HUD saturado de barras, textos y flechas gigantes:** rompe la inmersión y contradice la directiva de interfaz muy limpia.
- **Castigo letal frustrante:** quedar nocaut o ser arrestado debe doler (perder plata/drogas o tiempo), pero nunca arruinar una partida entera ni bloquear el progreso.

---

## 3. Enfoques Evaluados y Decisión

Antes de redactar esta suite de especificaciones se evaluaron tres enfoques:

1. **Enfoque 1 — Arquitectura Modular Data-Driven + Suite de 7 Docs Especializados *(ELEGIDO)***
   - *Cómo:* ScriptableObjects + bus de eventos C# + separación estricta entre lógica y arte, enfocado en Pilares 1 y 2 sobre **1 barrio vivo de 2–3 cuadras** con zonas modulares listas para Fase 2.
   - *Trade-off:* Requiere un poco más de diseño de contratos al inicio, pero facilita enormemente la programación asistida módulo por módulo y permite escalar a decenas de horas y a Fase 2 sin refactorizaciones destructivas.
2. **Enfoque 2 — Misma Arquitectura + Spike Descartable de Estacionamiento antes de los Docs**
   - *Trade-off:* Permitía probar el *feel* de estacionar antes de escribir specs, pero pausaba la documentación completa que el autor quería cerrar primero.
3. **Enfoque 3 — Prototipo Monolítico de Una Sola Cuadra + 3 Docs Cortos**
   - *Trade-off:* Más rápido para una demo chica, pero generaría deuda técnica fuerte al agregar múltiples calles, árbol de habilidades, eventos y Fase 2.

**Por qué se eligió Enfoque 1:** alinea exactamente el objetivo de tener varios documentos claros que aceleren la programación en Unity con la ambición de un juego largo, rejugable y expandible.

---

## 4. Restricciones y Decisiones Confirmadas vs. Decisiones del Desarrollador

### Decisiones fijas del autor
- Primera persona en 3D, interfaz muy limpia, tono de sátira caótica con humor negro y algo de crudeza (referente: *Schedule I*).
- Plataforma objetivo: PC / Steam con **localización Español + Inglés** preparada desde el Hito 1 (`Unity Localization` en textos, diálogos y comandos de voz); arte 3D estilizado, sencillo y "medio boludo" (no AAA).
- Estacionamiento enfocado en **ritmo rápido + conducción jugable (decisión post-Hito 1)**: los autos comunes se acomodan en un **trámite rápido y táctico de ~3 s** (elegir el hueco del Tetris de cuadra, decidir riesgos de garaje/cordón amarillo/doble fila y cobrar/encarar al que no paga), mientras que el **Valet jugable en primera persona pasa a ser la mecánica protagonista de autos** (clientes que te tiran las llaves con mucha frecuencia para meterlos vos, con riesgo de choque y robo de cenicero). El verdadero corazón minuto a minuto se reparte entre Valet, semáforo contrarreloj, peleas, policía, vicios y defensa de la carpa.
- Limpieza interactiva de vidrios con el mouse (tanto en autos de tus cuadras como en un **semáforo real** antes de que corte el rojo; pueden no pagar y putearte) y rayado de autos con riesgo de ser atrapado.
- Supervivencia completa: hambre, sed (almacén de mala fama), **mear y hacer caca en la calle** (escondido por ser delito o en medio de la vereda si te pinta), **adicción permanente desde el Día 1 que escala cuanto más consumís** (colillas/botellas/alcohol/drogas con abstinencia como debuff), y vicios con buffs + debuffs temporales (ej. resaca).
- Conflicto y **libertad de violencia sandbox**: podés pelear o atropellar a cualquier NPC (peatones, conductores, almacenero y policías) con escalada policial real; policía que te odia, putea, a veces quiere pegarte (sin abusar) y te arresta por delitos; otros cuidacoches rivales (controlan inicialmente Cuadras 2 y 3, quieren tu cuadra, tu carpa o robarte plata/drogas al dejarte KO) y amigos (para drogarse/tomar juntos).
- Territorio V1: empezás con Cuadra 1 y **tenés que ganarte Cuadra 2 y Cuadra 3 por tu cuenta** derrotando a los rivales que las defienden.
- Mundo y progresión: ciclo Mañana → Tarde → Noche, climas variados (frío, calor, lluvia, nieve), eventos (boliche, partido de fútbol, recitales, robos en tiendas cercanas), compras (comida, armas, vehículos de pobre, drogas, equipo callejero, celular descartable), niveles y árbol de habilidades.
- Foco V1 en Pilares 1 y 2; Pilar 3 (expansión multi-barrio y contratación de cuidacoches NPC), cárcel profunda, apuestas clandestinas, robo de autos (con minijuego de apertura) y robo a personas (con máscara para evitar reconocimiento policial) quedan para Fase 2 con ganchos arquitectónicos previstos.

### Convención para decisiones del desarrollador
En todos los documentos `01` a `06`, cualquier detalle de implementación, fórmula numérica inicial o resolución práctica que no haya sido dictada explícitamente por el autor aparece marcada como **`[Propuesta del desarrollador]`** para que pueda ajustarse libremente al probar el juego.

---

## 5. Índice de Documentos de Especificación

Todos los specs viven en `docs/specs/` y están diseñados para que cada documento corresponda a uno o dos módulos concretos en Unity:

| Doc | Archivo | Qué especifica | Módulos Unity |
|-----|---------|----------------|---------------|
| **00** | `00-vision-y-arquitectura.md` | Visión, tono, objetivos, enfoque elegido e índice maestro | General |
| **01** | `01-core-loop-estacionamiento-y-vehiculos.md` | Tetris de cuadra, estacionamiento rápido (~3 s), **Valet protagonista con llaves**, limpieza de vidrios en cuadra y semáforo, rayado y vehículos de pobre | `Parking`, `Vehicles` |
| **02** | `02-supervivencia-vicios-y-economia.md` | Hambre, sed, mear/cagar en la calle, adicción/abstinencia, buffs/resaca, carpa, almacén y economía | `Survival`, `Economy`, `Camp` |
| **03** | `03-ia-calle-policia-y-combate.md` | IA de conductores, peatones, policía, cuidacoches rivales y amigos, delitos, combate melee y KO | `AI`, `Combat`, `Crime` |
| **04** | `04-mundo-ciclo-clima-y-eventos.md` | Layout del barrio V1, `StreetZone`, ciclo Mañana/Tarde/Noche, climas y eventos dinámicos | `World`, `Weather`, `Events` |
| **05** | `05-progresion-habilidades-y-ui.md` | Niveles, XP, árbol de habilidades (3 ramas), rejugabilidad, HUD ultra limpio, celular descartable, arte y audio | `Progression`, `UI`, `Audio` |
| **06** | `06-arquitectura-unity-y-roadmap-fase2.md` | Carpetas Unity 6, `.asmdef`, bus de eventos, ScriptableObjects, Input System, Save System, orden de construcción y hooks de Fase 2 | `Core`, `Save`, `Roadmap` |

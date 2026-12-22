# 05 — Progresión, Árbol de Habilidades, UI Limpia, Arte y Audio

> **Módulos Unity:** `Assets/_Project/Progression/`, `Assets/_Project/UI/`, `Assets/_Project/Audio/`  
> **Dependencias:** `Core` (EventBus), `Economy`, `Survival`, `Parking`, `Combat`, `Events`

---

## 1. Progresión por Niveles y XP (`ProgressionSystem`)

El jugador sube de nivel realizando actividades reales del oficio callejero, desbloqueando **Puntos de Habilidad**, acceso a mejor equipo/vehículos de pobre y reputación en el barrio.

### Fuentes de XP `[Propuesta del desarrollador]`
- Estacionamiento **Milimétrico**: `+25 XP` (Bueno: `+12 XP`, Malo: `+3 XP`, Choque: `0`).
- **Valet** completado sin chocar: `+40 XP`.
- **Limpieza de vidrios** completada: `+15 XP`.
- **Ganar pelea** contra cuidacoches rival: `+35 XP`.
- **Escapar** de una persecución policial: `+30 XP`.
- **Sobrevivir un evento** (Boliche / Partido / Recital) con alta facturación: `+60 XP`.
- **Rayar un auto** sin ser atrapado: `+10 XP` (fomenta picardía).

### Curva de Nivel
- Fórmula suave al inicio y creciente hacia el endgame: `xpNeeded(level) = 100 * level^1.45` `[Propuesta del desarrollador]`.
- Cada nivel otorga **+1 Punto de Habilidad** (nivel máximo inicial en V1: `20`, extensible fácilmente vía `ProgressionConfigSO`).

---

## 2. Árbol de Habilidades (`SkillTreeSO`) — Motor de Rejugabilidad

El árbol se divide en **3 ramas diferenciadas** (5–6 nodos por rama en V1, con prerrequisitos claros) para que puedas armar **builds distintas en cada partida nueva** y volver a jugarlo con otro estilo:

### Rama A — Laburo y Chamuyo *(Oficio, Carisma y Plata)*
1. **Ojo Clínico:** muestra mejor la zona óptima en *"dale… ¡PARÁ!"* y aumenta margen de estacionamiento **Milimétrico** `+20%` (incluye Valet).
2. **Seña Automática *(Desbloqueo clave — Nivel 3 `[Propuesta del desarrollador]`)*:** desbloquea el **Auto-Park rápido (~3 s)** para autos comunes y Valet rechazados, liberándote para moverte en horas pico sin quedarte guiando.
3. **Trapo Rápido:** limpiás los vidrios un `40%` más rápido y con radio más ancho.
4. **Labia Callejera:** reduce un `30%` la probabilidad de que los conductores se nieguen a pagar o te puteen.
5. **Propinero Nato:** `+25%` a todas las propinas en efectivo (incluye Valet).
6. **Cara de Bueno:** los policías tardan más en sospechar de vos y baja la frecuencia de acoso policial.
7. **Maestro del Tetris (Capstone):** podés meter autos en espacios aún más ajustados y los clientes VIP ofrecen Valet con mucha más frecuencia.

### Rama B — Calle y Piñas *(Fuerza, Territorio y Extorsión)*
1. **Mano Pesada:** `+25%` daño cuerpo a cuerpo con puños y armas improvisadas.
2. **Apriete de Esquina:** cuando un conductor rata se niega a pagar, podés encararlo (`[E] Apretar`) con alta chance de que igual tire unas monedas por miedo.
3. **Llave Cirujana:** rayás autos el doble de rápido y generando mucho menos ruido.
4. **Duro de Voltear:** `+30` Salud máxima y mayor resistencia a golpes de rivales y policía.
5. **Defensor de la Carpa:** tus amigos y tu instinto te avisan mucho antes si un rival ronda tu carpa, y hacés `+30%` daño defendiendo tu cuadra.
6. **Jefe de Vereda (Capstone):** al noquear a un rival, suelta el doble de botín y los rivales débiles huyen solo con ver que te acercás con arma.

### Rama C — Supervivencia y Vicio *(Aguante, Sigilo y Caos)*
1. **Estómago de Plomo:** la comida barata del almacén casi nunca te cae mal y el hambre/sed bajan `20%` más lento.
2. **Vejiga de Acero & Sigilo:** podés aguantar más antes de mear/cagar, y al hacerlo en la calle terminás `40%` más rápido con menor radio de detección.
3. **Hígado Entrenado:** los buffs de alcohol y drogas duran `+35%`, las resacas/bajones duran la mitad y frena un `35%` el aumento permanente de severidad de adicción al consumir.
4. **Cazador de Colillas:** aparecen más colillas/botellas útiles y calman la abstinencia por el doble de tiempo.
5. **Pies Ligeros:** `+15%` velocidad al correr escapando de la policía y menor consumo de estamina.
6. **Rata Escurridiza (Capstone):** al quedar nocaut o ser arrestado perdés la mitad de lo normal, y podés llevar más ítems en los bolsillos.

---

## 3. Rejugabilidad a Largo Plazo

Para empujar al jugador a seguir una partida larga y además arrancar **partidas nuevas**:
- **Builds incompatibles en early/mid game:** no podés maxear las 3 ramas rápido, así que una partida como "Cuidacoches Buena Onda/Valet" se juega muy distinto a una partida como "Extorsionador Borracho de Pelea".
- **Calendario procedimental de climas y eventos:** cada semana in-game mezcla distinto los días de lluvia/nieve/calor con partidos, recitales, noches de boliche y robos en tiendas.
- **Metas / Hitos del Barrio (sin bloquear el sandbox):** objetivos opcionales que guían al jugador sin obligarlo (ej. *"Sobreviví tu primera semana"*, *"Comprá tu primera motito"*, *"Facturá $5.000 en un día de partido"*, *"Hacete amigo de los 3 cuidacoches del barrio"*).
- **Perfiles / Rasgos iniciales desbloqueables `[Propuesta del desarrollador]`:** al terminar ciertos hitos, al iniciar una **Nueva Partida** podés elegir un rasgo divertido (ej. *"Alcohólico Funcional"*, *"Ex-Boxeador"*, *"Sin Carpa — Modo Difícil"*) que altera las reglas de la run.

---

## 4. Interfaz Ultra Limpia (Inspirada en *Schedule I*)

Regla absoluta: **interfaz mínima, moderna, tipografía limpia y pantalla despejada**. Nada de barras gigantes con bordes metálicos ni ventanas que tapen todo.

### HUD en Primera Persona
- **Centro:** punto/retícula mínima de 3–4 px; solo al mirar un objeto/auto interactuable muestra un **prompt ultra breve** (ej. `[E] Llamar auto`, `[Hold F] Rayar`).
- **Esquina superior derecha (minimalista):** Dinero (`$145`), Día y Bloque horario (`Día 3 · Tarde`) + pequeño ícono de clima.
- **Esquina inferior izquierda (micro-iconos adaptativos):** Salud, Estamina y pequeños íconos circulares de **Hambre / Sed / Vejiga / Intestino / Abstinencia** que permanecen discretos/semitransparentes cuando están bien y **solo resaltan con color o pulso suave** cuando bajan de umbral o tenés un buff/resaca activo.
- **Abajo al centro:** **Hotbar limpia de 5–6 slots** (puños, trapo, linterna, arma, consumible rápido).
- **Indicador de micrófono (solo si el Modo Voz está activo):** un pequeño ícono de micrófono que brilla al reconocer comandos de voz (`"dale"`/`"pará"` en Español o `"back"`/`"stop"` en Inglés).
- **Idioma y localización (Steam V1):** toda la UI, prompts, apps del celular, diálogos flotantes de NPCs y comandos de voz soportan **Español** e **Inglés** intercambiables desde el menú de opciones vía `Unity Localization` (`StringTables`).

### El Celular Descartable (Menú Diegético)
Al apretar `Tab` (una vez comprado o entregado en el tutorial inicial `[Propuesta del desarrollador]`), el personaje levanta su **celular barato con pantalla rajada** en primera persona, con apps minimalistas:
1. **Mensajes:** alertas de eventos (partido, boliche, recital), avisos de cuidacoches amigos (policía/carpa) y chismes.
2. **Mapa:** vista simple del barrio (tu posición, tu carpa, almacén, feria, cuadras y dónde hay un evento activo).
3. **Habilidades:** el árbol de 3 ramas limpio para gastar puntos de nivel.
4. **Barrio / Stats:** nivel actual, XP, afinidad con cuidacoches amigos/rivales y dinero guardado en la carpa.

---

## 5. Dirección de Arte ("Modelos Medios Boludos") y Audio

### Estilo Visual (Referente: *Schedule I*)
- **Personajes y autos:** low-poly estilizado, siluetas levemente caricaturescas y caras simples/expresivas "medias boludas" (ojos grandes o cara de ojete, cejas marcadas que cambian entre feliz/enojado/borracho).
- **Paleta y materiales:** asfalto y edificios urbanos algo sucios y desaturados (grises, ocres, concreto) contrastados con acentos chillones que guían al jugador sin necesidad de flechas UI: **chaleco flúor**, **luces de giro**, **neón del boliche**, **balizas azules/rojas de la policía**, **carpa de color vivo**.
- **Pipeline amigable para desarrollo:** toda la lógica corre desacoplada de la malla 3D. Se puede programar y testear el 100% del juego con cápsulas/cajas estilizadas + ProBuilder, y luego reemplazar prefabs por modelos low-poly definitivos (Blender / Asset Store / generados) sin tocar código.

### Dirección de Audio
- **Feedback táctil prioritario:** palmada en el baúl (*THUMP!*), chirrido de freno, choque de paragolpes + alarma, fricción del trapo en el vidrio, tintineo de monedas cayendo, llave rayando chapa, lata abriéndose, chorro al mear, puñetazos cómicos.
- **Voces / Insultos:** en lugar de grabar miles de líneas caras, usar **barks cortos expresivos** (quejidos, puteadas graciosas cortas o voces estilizadas) acompañados de texto breve flotante `[Propuesta del desarrollador]`.
- **Música diegética:** sin banda sonora pesada constante; la música sale de radios en los autos, la cumbia/electrónica retumbando desde la puerta del boliche y la radio vieja del almacén de mala fama.

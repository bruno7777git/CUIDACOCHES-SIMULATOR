# Modo Dios — Diseño (corto)

## Intención
Tener un modo de prueba/juego libre desde el que se pueda activar todo lo que el jugador quiera sin limitaciones: plata, salud, habilidades, ítems, tiempo, clima, eventos y territorio. Se activa desde la pausa (`ESC`).

## Alcance
- **Interruptor maestro `MODO DIOS`** en el panel de pausa. Al activarlo se aplica todo lo pasivo:
  - Plata fija en `$999.999` (se repone si baja).
  - Invulnerable: salud siempre al 100, sin KO ni arresto; policía pacificada.
  - Necesidades congeladas: energía, hambre, sed y estamina al 100; vejiga e intestino en 0; sin abstinencia, resaca ni accidentes.
  - Nivel 20, todos los puntos y los 19 nodos del árbol desbloqueados (incluye Auto-Park).
  - Inventario ampliado con al menos un ejemplar de cada ítem del catálogo.
  - Vehículos de pobre con nafta infinita.
- **Acciones puntuales** debajo del maestro (se pueden usar con o sin el modo dios activo):
  - Cambiar Día/Bloque (Mañana / Tarde / Noche).
  - Elegir cualquiera de los 5 climas.
  - Disparar cualquiera de los 5 eventos de ciudad.
  - Conquistar Cuadra 2 y 3 al instante.
  - Darme todo / Nivel 20 (atajos de un click).
- **Apagar el modo dios** detiene los efectos pasivos (plata infinita, congelamiento, invulnerabilidad, policía); lo ya desbloqueado o entregado permanece.

## UI
- Fuera del modo dios el HUD y el panel de pausa quedan como hoy, salvo un botón chico `Modo Dios` en el panel de pausa como entrada.
- Dentro del modo dios se habilita un panel de trucos visible solo mientras el modo dios está activo (puede ser funcional y rústico, sin cuidar estética).
- Se sigue entrando/saliendo con `ESC`.

## No entra
- Modo dios en el HUD de juego normal (solo panel de pausa).
- Cambios de balance del juego normal.

## Enfoques considerados
1. **Interruptor maestro + acciones sueltas** (elegido): cubre “ser dios” completo y permite probar piezas sueltas.
2. Solo interruptor maestro: no permite disparar clima/evento/hora por separado.
3. Solo botones de trucos: no da el estado pasivo de dios.

## Decisiones del jugador
- La UI se puede ensuciar en modo dios, pero solo en ese modo.
- El modo dios se activa desde `ESC` (`PausePanel`).

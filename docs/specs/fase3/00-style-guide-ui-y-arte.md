# 00 — Style Guide de UI, Dirección Visual "Croto / Villero Estilizado" y Principios de Fase 3

> **Objetivo:** Documentar la identidad visual oficial de **CUIDACOCHES SIMULATOR** para que toda UI, HUD, menú y feature de Fase 3 tenga **personalidad crota/villera callejera auténtica** (cartón roto/mojado, cinta aisladora, vidrio astillado, chapa oxidada, marcador/fibrón) **con acabado prolijo y legible** — nunca UI corporativa "Apple limpia" ni tampoco prototipo desprolijo de Unity.

---

## 1. Principio Rector: "Croto por Dirección de Arte, Prolijo en Ejecución"

La estética del juego es **crota, callejera y villera** (coherente con el humor argento y con *Schedule I*), pero **técnicamente impecable**:

- **NO hacer:** UI corporativa minimalista/lujosa tipo iPhone nuevo, ni cajas grises rectangulares de Unity sin estilo ni texto plano sin jerarquía.
- **SÍ hacer:** materiales callejeros reales llevados a UI estilizada — **cartón roto o mojado, cinta de embalar / cinta aisladora negra, vidrio con esquina rota/astillada, papel de almacén arrugado, chapa oxidada, fieltro manchado, birome/fibrón** — siempre con **alto contraste, tipografía clara, buen padding, sombras suaves y 0 overlaps**.

### Identidad visual por componente

| Pantalla / Elemento | Look Croto / Villero Oficial |
|---|---|
| **Celular descartable (`BurnerPhoneUI`)** | Celu viejo/barato de mano: carcasa oscura gastada con **esquina de pantalla rota/astillada** (grietas sutiles en una esquina sin tapar lectura), **tira de cinta aisladora negra** sujetando un borde, señal trucha (`H+` / `3G`), batería baja, wallpaper callejero nocturno, apps en squircles con personalidad y dock inferior real. |
| **HUD (`MinimalHudCanvas`)** | Estética **HUD Croto**: efectivo sobre **cartón rasgado/mojado**, barras de **Vida / Estamina / Energía** con look de cartón recortado, cinta de embalar y manchas de humedad; anillos de necesidades con colores sucios/callejeros; toasts tipo **ticket de almacén o papelito pegado con cinta**. |
| **Inventario y Carpa (`InventoryPanelUI`)** | Panel tipo **lona de carpa + cartón corrugado** sujetado con tiras de cinta duct-tape gris en las esquinas, filas con contraste limpio, scroll suave y botones de color bien diferenciados. |
| **Tiendas (`ShopPanelUI`)** | **Pizarra de tiza / chapa de almacén de barrio** con precios tipo cartelito de verdulería/kiosco pegados con cinta de papel; en el Kiosco Reducidor, acento más turbio/oscuro con reja. |
| **Garito (`Blackjack` / `Tragaperras`)** | **Fieltro verde gastado** con borde de madera vieja y mancha sutil de birra; tragaperras con carcasa de chapa vieja y luces ámbar/neón barato. |
| **Menú de Pausa y Menú Principal** | **Cartón/chapa callejera** con título tipo aerosol/fibrón grueso, botones que parezcan cintas o cartones recortados pegados, manteniendo lectura instantánea y feedback claro al pasar el mouse. |
| **Cárcel (`PrisonHudOverlay`)** | Estética de **planilla/chapa carcelaria** fría con tipografía sobria y barra de condena clara. |

---

## 2. Paleta de Color Oficial (Callejera / Crota)

| Token | Hex aproximado | Uso |
|---|---|---|
| **Asfalto / Noche** | `#0E1117` (`0.055, 0.067, 0.090`) | Fondos oscuros, carcasa de celu, pizarra |
| **Cartón Seco** | `#8C6A43` (`0.55, 0.42, 0.26`) | Tarjetas/barras de cartón, tags de precio |
| **Cartón Mojado / Sombra** | `#5A4128` (`0.35, 0.25, 0.16`) | Bordes húmedos, manchas, degradé de cartón |
| **Cinta Aisladora / Duct Tape** | `#1B1D22` / `#6E737D` | Tiras diagonales sujetando paneles y esquinas |
| **Chapa / Lona Gastada** | `#1C222D` (`0.11, 0.13, 0.18`) | Paneles principales de Inventario, Pausa, Celu |
| **Ámbar Kiosco / Neón Barato** | `#F2B429` (`0.95, 0.71, 0.16`) | Títulos, selección activa, puntos de habilidad |
| **Billete / Plata** | `#2ECC71` (`0.18, 0.80, 0.44`) | Dinero, compras exitosas, cuadras propias |
| **Azul Birome / Mapa** | `#2E7AD1` (`0.18, 0.48, 0.82`) | Mapa, reasignar, acciones secundarias |
| **Rojo Peligro / Sirena** | `#E0342F` (`0.88, 0.20, 0.18`) | Estrellas, despedir, tirar, alertas, batería crítica |
| **Tiza / Papel Sucio (Texto)** | `#F2EFE6` | Texto principal (blanco ligeramente cálido/sucio, nunca blanco clínico) |
| **Texto Secundario** | `#A9B4C2` | Subtítulos, requisitos de nivel, hints |

---

## 3. Reglas Técnicas de UI (Para que lo Croto se vea "Bueno" y no "Feo")

1. **Siluetas trabajadas (`ProceduralUiSprites` y/o sprites dedicados):**
   - Bordes redondeados anti-aliased (`9-slice`), tiras de cinta en diagonal, overlays sutiles de **vidrio roto en esquina** (baja opacidad ~`0.35–0.55` para nunca molestar la lectura), bordes irregulares/rasgados en elementos de cartón.
   - Sombras suaves (`Shadow`) debajo de paneles, íconos y texto grande.
2. **Legibilidad primero:**
   - El desgaste (grietas, manchas de humedad, cinta) va en **esquinas, bordes y fondos**, jamás tapando números, precios o texto de botones.
   - Todo listado largo usa `ScrollRect` + `RectMask2D`.
   - Cero IDs técnicos crudos en pantalla (`item_water`, `skill_fast_rag`): siempre nombres localizados ES/EN.
3. **Interacción diegética real:**
   - El celular se usa como celular (vertical en mano, Home + Apps + Atrás/Inicio + barra de estado con hora/clima real).
   - Todos los botones tienen estados `highlightedColor` y `pressedColor` perceptibles.
   - Todo panel se actualiza en vivo al cambiar idioma (ES/EN) y cierra limpio con `Esc` respetando locks de movimiento.

---

## 4. Dirección de Arte 3D y Atmósfera (Coherencia con *Schedule I*)

- **Estética 3D:** low-poly estilizado levemente chunky/caricaturesco (misma línea que los 28 edificios de Hito 13 y NPCs 3D), materiales URP limpios y expresivos.
- **Iluminación y Ciclo Día/Noche (Fase 3):** transiciones suaves continuas (Mañana cálida → Tarde dorada → Atardecer naranja → Noche azulada urbana con faroles y carteles de chapa/neón destacando).
- **Clima visual (Fase 3):** lluvia y nieve estilizadas livianas + audio ambiente urbano.

---

## 5. Checklist de Calidad Obligatoria en Fase 3

Antes de cerrar cualquier hito de Fase 3:
1. **0 errores y 0 warnings** en consola de Unity.
2. **Todos los tests EditMode + PlayMode en verde.**
3. **Coherencia con la estética Croto / Villero** sin sacrificar legibilidad ni UX.
4. **Commits siempre en español.**

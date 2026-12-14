# Spec: sistema de affordances + pulido login

**Card**: t_d3d2b520 · **Autor**: UX · **Fecha**: 2026-12-14 · **Estado**: spec para implementación (pau) — NO implementada
**Ref verificado**: `origin/main` (todos los file:line citados se comprobaron contra `origin/main` el 14-dic, no contra checkout local)
**Dispara**: queja directa del owner (13-dic): *"no está claro qué es clickable que no, es un poco aspero de usar"* + auditoría UX `/opt/data/kanban/boards/healthtracker/ux-audit-2026-12-13.md` §1.

---

## 0. Diagnóstico verificado (cambia el encuadre de la auditoría)

La auditoría del 13-dic inventarió ~15 `@onclick` sobre div/card/fila/chip. **Verificado en `origin/main` (14-dic): esos puntos ya son `<button>` reales** con `aria-pressed`/`aria-expanded` (conversión semántica ya mergeada por otra card). Ejemplos confirmados: `Biomarkers.razor:55-60` (toggle), `Workouts.razor:280-296` (add/edit/duplicate/delete como `<a>`/`<button>` con clase), `ExerciseTypeDetails.razor:78` (tabs `<button aria-selected>`), `SessionSummary.razor:34-44`, `RepCounter.razor:11-22`, `ExerciseCreationForm.razor:28-58`.

**El gap que queda es el visual**: la app no tiene un lenguaje de hover/pressed/focus consistente que haga *obvia* la clickabilidad. Evidencia en `app.css` de main:

- 49 reglas `cursor: pointer` sueltas (la auditoría contaba 35; el código creció).
- Hovers existentes solo en 4 componentes: `.hs-et-card:hover` (translateY(-2px) + borde accent 55%), `.hs-exercise-quick-button`, `.gs-plus-zone:active`, `.hs-plan-card:focus-visible`.
- **Sin hover** (verificado por grep de `:hover` sobre `app.css`): `hs-filter-toggle`, botones de período (Biomarkers), `hs-biomarker-list-row`, `hs-health-overview-card`, `hs-insights-view-switch`, `hs-history-tag-filter`, `hs-workout-session-toggle`, `hs-workout-action`, botones del filtro de tags (ExerciseTypeDetails).

No-button clicables que **sí** sobreviven en main (con ARIA correcto, pendiente de affordance visual):

| Elemento | file:line (main) | Rol |
|---|---|---|
| Card biblioteca | `Components/ExerciseTypeGrid.razor:147-152` | `MudCard role="link" tabindex=0` + `@onkeydown` ✓ navega |
| Card de plan | `Components/Billing/PlanCard.razor:4-10` | `div role="radio" aria-checked tabindex=0` + `@onkeydown` ✓ selecciona |
| Backdrop sheet | `Components/Guided/DetailSheet.razor:10` | cierre por click — **NO debe parecer clicable** |

**Conclusión**: la spec no redefine semántica (ya está); define el **sistema visual** que la auditoría pedía y cierra los 4 defectos del login medidos en producción.

---

## 1. Sistema base: dos niveles + utilidad `.hs-tap`

**Regla de decisión (un solo criterio)**: *si el click te lleva a otra vista → Nivel B (card navegable, §2). Si cambia estado en el sitio (toggle, filtro, selección, fila expandible) → Nivel A (control presionable).* Todo lo demás (texto, card informativa, backdrop, chip de estado) → **cero affordance**: sin cursor pointer, sin hover.

Por qué: el owner no distingue "card-clickeable vs card-informativa" porque hoy la app usa el mismo lenguaje visual para los dos casos; separar en dos niveles con señales distintas los hace legibles de un vistazo.

### Tokens nuevos (añadir al bloque `--hs-*` de `app.css`)

```css
/* Affordances — washes de hover/pressed sobre canvas y card */
--hs-wash-hover:   color-mix(in srgb, var(--hs-t1) 6%, transparent);
--hs-wash-pressed: color-mix(in srgb, var(--hs-t1) 10%, transparent);
--hs-wash-card-hover: color-mix(in srgb, var(--hs-accent) 7%, transparent);
--hs-motion-fast: 120ms ease; /* transiciones de affordance; nunca > 200ms */
```

Por qué washes en vez de sombras/elevation: la app es dark-surface plana (`.hs-login-card{box-shadow:none}`); un wash de fondo es la señal más barata y legible en oscuro y no compite con el elevation existente de cards.

### Utilidad Nivel A

```css
/* .hs-tap — aplicar a cualquier control no-button clicable (o como base de
   componentes propios). NO redefine el focus ring: hereda el global
   :focus-visible (app.css:104,117). */
.hs-tap {
  cursor: pointer;
  transition: background-color var(--hs-motion-fast),
              border-color var(--hs-motion-fast),
              color var(--hs-motion-fast);
}
.hs-tap:hover  { background-color: var(--hs-wash-hover); }
.hs-tap:active { background-color: var(--hs-wash-pressed); }

@media (prefers-reduced-motion: reduce) {
  .hs-tap { transition: none; }
}
```

**Anti-patrón (prohibido)**: `@onclick` sobre un elemento sin `role` + `tabindex="0"` + handler de teclado. Los 3 casos de §0 cumplen la regla; cualquier cosa nueva debe cumplir.

---

## 2. Nivel B — cards navegables

Señales **obligatorias y juntas** (ninguna sola es suficiente; el owner las necesita de un vistazo):

1. **Chevron final** `›` siempre visible (no solo en hover): `Icons.Material.Filled.ChevronRight`, 20px, `color: var(--hs-t3)`, `aria-hidden="true"` (decorativo — el `aria-label` de la card ya dice a dónde va).
2. **Hover**: borde → accent 55% + wash de card + `translateY(-2px)` (patrón ya usado en `.hs-et-card`, se generaliza) + chevron `translateX(2px)`.
3. **Focus-visible**: anillo 3px accent (patrón `.hs-et-card:focus-visible`, se generaliza).

```css
/* .hs-card-nav — card navegable. El chevron se renderiza como slot final
   (ver ejemplo Razor abajo); la clase asume que existe. */
.hs-card-nav {
  cursor: pointer;
  transition: background-color var(--hs-motion-fast),
              border-color var(--hs-motion-fast),
              transform var(--hs-motion-fast);
}
.hs-card-nav:hover {
  border-color: color-mix(in srgb, var(--hs-accent) 55%, var(--hs-border));
  background-color: var(--hs-wash-card-hover);
  transform: translateY(-2px);
}
.hs-card-nav:hover .hs-card-nav-chevron { transform: translateX(2px); }
.hs-card-nav .hs-card-nav-chevron {
  color: var(--hs-t3);
  transition: transform var(--hs-motion-fast);
}
.hs-card-nav:focus-visible {
  outline: 3px solid color-mix(in srgb, var(--hs-accent) 48%, transparent);
  outline-offset: 3px;
}
@media (prefers-reduced-motion: reduce) {
  .hs-card-nav { transition: border-color var(--hs-motion-fast), background-color var(--hs-motion-fast); }
  .hs-card-nav:hover { transform: none; }
}

/* Card INFORMATIVA: sin .hs-card-nav, sin chevron, cursor por defecto.
   La ausencia de chevron + de hover es la señal de "no navega". */
```

Aplicación Razor (chevron como slot, decorativo):

```razor
<MudCard Class="hs-card-nav hs-et-card" role="link" tabindex="0"
         aria-label="@($"View {exercise.Name} stats")"
         @onclick="() => OnCardClick(exercise)"
         @onkeydown="args => OnCardKeyDown(args, exercise)">
    <div class="hs-et-card-media">…</div>
    <MudCardContent>…</MudCardContent>
    <MudIcon Icon="@Icons.Material.Filled.ChevronRight" Size="Size.Small"
             Class="hs-card-nav-chevron" aria-hidden="true" />
</MudCard>
```

**Excepción deliberada**: `PlanCard` (`role="radio"`) es Nivel A con estado seleccionado, **no** lleva chevron — selecciona, no navega. Su affordance = hover wash + estado `hs-plan-card-selected` ya existente (refuerzo: borde accent 2px + tick, ver §3 para el criterio de "estado no solo-color").

---

## 3. Chips/tags: clicables vs informativos

**Criterio**: chip con `@onclick`/`href` → interactivo (`.hs-chip-interactive`); chip de estado/badge (`.hs-chip-done`, status chips clínicos) → informativo, sin affordance.

```css
/* Interactivo */
.hs-chip-interactive { cursor: pointer; transition: background-color var(--hs-motion-fast), border-color var(--hs-motion-fast); }
.hs-chip-interactive:hover { background-color: var(--hs-wash-hover); }
.hs-chip-interactive.is-active,
.hs-chip-interactive[aria-pressed="true"],
.hs-chip-interactive[aria-selected="true"] {
  background-color: var(--hs-accent-soft);
  border-color: var(--hs-accent);
  color: var(--hs-t1);
}
/* Informativo: nada. cursor:default explícito si algún ancestro pone pointer. */
```

Por qué el estado seleccionado lleva **tres señales** (fondo accent-soft + borde accent + texto t1) y no solo color: el criterio de DESIGN.md §6 y WCAG 1.4.1 — un único canal de color falla con daltonismo y en washes oscuros.

Aplicar a: `hs-history-tag-filter` (Workouts:94), botones del filtro de tags (ExerciseTypeDetails:89+, hoy sin clase base), `hs-analysis-tag-filter`.

---

## 4. Filas de tabla/lista clicables

- **Fila clicable**: hover wash a lo ancho de la fila (`--hs-wash-hover`) + `cursor:pointer` vía `.hs-tap`. Ejemplo: `hs-biomarker-list-row` (Biomarkers:206) — ya tiene `is-selected`; añadir hover.
- **Fila expandible** (acordeón): chevron en la cabecera que rota 90° al expandir + `aria-expanded` (verificar que exista en `hs-workout-session-toggle`, Workouts:154 / TraineeExercises:53).

```css
.hs-row-tap { cursor: pointer; transition: background-color var(--hs-motion-fast); }
.hs-row-tap:hover { background-color: var(--hs-wash-hover); }
.hs-row-expand-chevron { transition: transform var(--hs-motion-fast); }
[aria-expanded="true"] .hs-row-expand-chevron { transform: rotate(90deg); }
```

- **Fila estática** (datos, sin destino): **sin hover** — el hover en filas no clicables es exactamente la confusión que reportó el owner.

Aplicar a: `hs-biomarker-list-row` (206), `hs-overview-marker-list` (Dashboard:180), `gs-summary-exercise` (SessionSummary), filas de `hs-workout-session-toggle` (solo la cabecera).

---

## 5. Pulido login/register — defectos medidos en producción (14-dic)

Mediciones en vivo (`salmon-island-045222d03.4.azurestaticapps.net`, DOM + Emulation) y `MudBlazor.min.css` 6.21.0 como fuente de verdad. Paleta medida: canvas `#0E1116`, card/field-control `#161B22`→control `#0E1116`, texto `#F2F4F8`, secondary `#A9B1BE`, surface (Mud) `#161B22`.

### 5a. Icono del ojo (mostrar/ocultar password) — affordance, NO contraste

- **Verificado**: el SVG del ojo es `#A9B1BE` (= `--mud-palette-text-secondary`) sobre campo `#0E1116` → **contraste 8.8:1** (hand-calc WCAG; AA ≥4.5 ✓). La afirmación "contraste bajo del ojo" de la auditoría **no se reproduce**; el vision del screenshot leyó gris `~#7d828c` pero el DOM manda.
- **Defecto real**: el contenedor `.mud-input-adornment` computa `cursor: text` (MudBlazor 6.x pone `pointer-events:none` en el contenedor y `app.css` no lo sobrescribe) y **no hay hover ni feedback** — el ojo no se ve clicable.
- **Fix** (scoped al form de auth, ver 5b para la clase):

```css
.hs-auth-form .mud-input-adornment { pointer-events: auto; }
.hs-auth-form .mud-input-adornment button {
  cursor: pointer;
  color: var(--hs-t2);            /* #A9B1BE — pasa AA sobre canvas */
  border-radius: 50%;
  transition: background-color var(--hs-motion-fast), color var(--hs-motion-fast);
}
.hs-auth-form .mud-input-adornment button:hover {
  color: var(--hs-t1);
  background-color: var(--hs-wash-hover);
}
```

- **Limitación conocida (flag para pau)**: MudTextField 6.x no expone `aria-label` en el adornment → el botón queda sin nombre accesible. Mínimo viable: hover/focus/cursor de arriba + QA con lector de pantalla. Si QA confirma "button sin nombre", la alternativa es un campo con adornment custom (evaluar, no bloquea esta spec).
- Hit target medido: 48×48px ✓ (≥44, DESIGN.md §6).

### 5b. Asterisco de requerido "en formato chip" — confirmado, causa raíz medida

- **Verificado**: `.mud-input-label-outlined` pinta `background-color: var(--mud-palette-surface)` = `#161B22`, mientras el campo (`.mud-input-control`) mide `#0E1116`. En `/register` (sin card, canvas `#0E1116`) el label flota como **rectángulo claro sobre la página** — eso es el "chip" que ve el owner. En `/login` también desajustado (chip `#161B22` vs interior de campo `#0E1116`).
- **Fix**: añadir `Class="hs-auth-form"` a los `<MudForm>` de `Login.razor` y `Register.razor` (1 línea cada uno) y:

```css
/* El chip del label debe coincidir con el fondo del campo, no con la surface de Mud */
.hs-auth-form .mud-input-label-outlined { background-color: var(--hs-canvas); }
```

- **Opcional recomendado**: pintar el asterisco en `--hs-err` para que "requerido" sea semántico y no idéntico al texto del label. Contraste `#F1545B` sobre `#0E1116` = **4.9:1** (hand-calc, AA ✓):

```css
.hs-auth-form .mud-input-required > .mud-input-control-input-container > .mud-input-label::after { color: var(--hs-err); }
```

### 5c. Botón Google — wrap a 2 líneas solo en viewports ≤320px

- **Verificado**: a 1280×804 y 390×844 el label mide 25px (1 línea ✓). A **320×568** mide 49px (2 líneas, botón 190px) — `app.css` no tiene `white-space:nowrap` en `.google-button`.
- **Fix**:

```css
.google-button .mud-button-label { white-space: nowrap; }
@media (max-width: 360px) {
  .google-button { font-size: 0.8125rem; padding-inline: 0.75rem; }
  .google-button svg { width: 18px; height: 18px; }
}
```

Cálculo: "Continue with Google" a 13px ≈ 137px + icono 18 + gaps/padding ≈ 187px ≤ 190px disponibles a 320px ✓.

### 5d. Recorte inferior — NO reproducible; hardening estructural

- **Verificado**: `375×667`, `360×640`, `414×736` y `390×844` → `scrollHeight == innerHeight` y `cardBottom` (536–591px) dentro del viewport en todos. **No hay recorte hoy.**
- **Riesgo estructural latente**: `.hs-login-layout-content` es flex con `align-items:center` y `min-height:100dvh`; si el contenido crece (alerta de error, teclado abierto en móvil), el centrado recorta arriba de forma inaccesible.
- **Hardening (1 línea + fallback)**:

```css
.hs-login-layout-content { align-items: safe center; }        /* si hay overflow, alinea arriba */
.hs-login-card { margin-block: auto; }                        /* fallback equivalente */
```

### 5e. Fuera de alcance

El panel de registro beta (merge `f4fd525`) y la copy ES (card 2) no los toca esta spec.

---

## 6. A11y (DESIGN.md §6)

- **Focus**: el ring global `:focus-visible` (app.css:104,117) ya existe y cubre botones/enlaces. `.hs-tap`, `.hs-card-nav`, `.hs-row-tap` **no** deben hacer `outline:none` sin sustituto; los cards Nivel B reciben el anillo 3px del patrón `.hs-et-card:focus-visible`.
- **Targets táctiles ≥44px**: ojo 48×48 ✓; los chips interactivos y filas deben medir ≥44px de alto en móvil (verificar padding al aplicar `.hs-tap`).
- **Contraste** (hand-calc WCAG 2.x, sobre fondos medidos): texto label `#F2F4F8`/`#0E1116` = 17.2:1 ✓; ojo `#A9B1BE`/`#0E1116` = 8.8:1 ✓; asterisco propuesto `#F1545B`/`#0E1116` = 4.9:1 ✓; chevron decorativo `--hs-t3` no requiere ratio (aria-hidden).
- **Teclado**: cards `role="link"`/`role="radio"` conservan `tabindex="0"` + `@onkeydown` (ExerciseTypeGrid y PlanCard ya lo cumplen).
- **SVG decorativos**: todo chevron/icono puramente decorativo lleva `aria-hidden="true"` — auditar TODOS los SVG al aplicar (lección de cards previas: los iconos decorativos se escapan).
- **Movimiento**: transforms de Nivel B desactivados bajo `prefers-reduced-motion`.

---

## 7. Brief de implementación para pau — orden de aplicación

**Fase 1 — Sistema (app.css + DESIGN.md)**
1. Tokens nuevos (§1) en el bloque `--hs-*`; regla `.hs-tap`, `.hs-card-nav`, `.hs-chip-interactive`, `.hs-row-tap` (§1–4).
2. Actualizar DESIGN.md §5 (activación) con los dos niveles + regla de decisión + anti-patrón `@onclick` sin rol.

**Fase 2 — Pulido auth (login/register)**
3. `Class="hs-auth-form"` en `<MudForm>` de `Login.razor` y `Register.razor`.
4. CSS §5a–5d (ojo, chip del label, asterisco opcional, nowrap Google, safe center).

**Fase 3 — Aplicación página a página** (todo sobre `origin/main`; las líneas son las de hoy — re-grep antes de editar si main avanzó)

| # | Elemento | file:line (main) | Acción |
|---|---|---|---|
| 1 | `hs-filter-toggle` | Biomarkers.razor:56 | `.hs-tap` (Nivel A) |
| 2 | Botones de período (sin clase base) | Biomarkers.razor ~104–110 (audit:107) | añadir clase base + `.hs-tap`; estado `is-active` ya existe |
| 3 | `hs-biomarker-list-row` | Biomarkers.razor:206 | `.hs-row-tap` (§4) |
| 4 | Filtros (sin clase base) | BloodTests.razor ~210–217 (audit:213) | igual que #2 |
| 5 | `hs-health-overview-card` ×4 (3 `<a>`, 1 `<button>`:135) | Dashboard.razor:121,135,144,157 | `.hs-card-nav` + chevron (Nivel B) |
| 6 | `hs-overview-marker-list` | Dashboard.razor:180 | `.hs-row-tap` |
| 7 | Botones `hs-insights-view-switch` (sin clase base) | Profile.razor:103 | segmentado Nivel A: `.hs-tap` |
| 8 | `hs-history-tag-filter` | Workouts.razor:94 | `.hs-chip-interactive` (§3) |
| 9 | `hs-workout-session-toggle` | Workouts.razor:154, TraineeExercises.razor:53 | chevron rotatorio + `aria-expanded` + `.hs-row-tap` en cabecera |
| 10 | `hs-workout-action` (add/edit/duplicate/delete) | Workouts.razor:280,285,290,295 | `.hs-tap` (iconos; `is-danger` conserva su color en hover) |
| 11 | `hs-exercise-detail-tab` | ExerciseTypeDetails.razor:78 | Nivel A: `.hs-tap` + estado `is-active` triple-señal |
| 12 | Botones filtro tags (sin clase base) | ExerciseTypeDetails.razor:89+ | `.hs-chip-interactive` |
| 13 | Card biblioteca (`role="link"`) | ExerciseTypeGrid.razor:147–152 | `.hs-card-nav` + chevron; conservar `@onkeydown` |
| 14 | `hs-plan-card` (`role="radio"`) | PlanCard.razor:4–10 | hover wash Nivel A; selected = borde accent 2px + tick (no solo color) |
| 15 | `gs-summary-exercise` | SessionSummary.razor:34–44 | `.hs-row-tap` |
| 16 | Backdrop DetailSheet | DetailSheet.razor:10 | **nada** — confirmar `cursor: default` explícito |

**Fase 4 — Verificación (QA)**
17. Checklist: todo clicable tiene `cursor:pointer` + hover + focus-visible; nada no-clicable tiene pointer/hover; targets ≥44px en 390px; contraste de estados nuevos ≥4.5; `prefers-reduced-motion` respetado; todos los SVG decorativos `aria-hidden`.
18. Login/register: re-medir ojo (hover/focus), chip del label (sin rectángulo en register ni login), Google 1 línea a 320×568, sin recorte a 375×667.

---

## Criterio de aceptación de esta spec

- [x] 7 puntos cubiertos (§1–7) con ejemplos de código (clase + aplicación).
- [x] Brief accionable con file:line verificado contra `origin/main`.
- [x] Cada decisión justificada con el outcome que mejora (línea "Por qué").
- [ ] Implementación (pau) + verificación (QA) — tarjetas siguientes.